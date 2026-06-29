using Core.Data;
using Domain.Contracts.Exceptions;
using Domain.Contracts.Requests;
using Domain.Contracts.Responses;
using Domain.Entities;
using Domain.Repositories;
using Service.Interfaces;

namespace Service.Services
{
    public class CardapioService(IUnidadeRepository unidadeRepository, IProdutoRepository produtoRepository, IUnidadeProdutoRepository unidadeProdutoRepository, IUnitOfWork unitOfWork) : ICardapioService
    {
        public async Task<ResultPaginado<CardapioItemResponse>> GetCardapio(long unidadeId, int pagina = 1, int tamanhoPagina = 10)
        {
            var unidade = await unidadeRepository.GetByIdAsync(unidadeId);
            if (unidade is null) throw new NotFoundException("Unidade não localizada.");

            var cardapio = await unidadeProdutoRepository.GetCardapioAsync(unidadeId, pagina, tamanhoPagina);

            if (!cardapio.Items.Any()) throw new EmptyListException("Nenhum item de cardápio foi localizado.");

            return cardapio;
        }

        public async Task<CardapioItemResponse> AdicionaProduto(long unidadeId, CardapioProdutoRequest request)
        {
            var unidadeEncontrada = await unidadeRepository.GetByIdAsync(unidadeId);
            if (unidadeEncontrada is null) throw new NotFoundException("Unidade não localizada.");

            var produtoEncontrado = await produtoRepository.GetByIdAsync(request.ProdutoId);
            if (produtoEncontrado is null) throw new NotFoundException("Produto não localizado.");

            var itemCardapioExistente = await unidadeProdutoRepository.GetByUnidadeProdutoAsync(unidadeId, request.ProdutoId);
            if (itemCardapioExistente is not null)
                throw new ValidationException("Produto já está no cardápio desta unidade.");

            var novoItemCardapio = new UnidadeProduto
            {
                UnidadeId = unidadeId,
                ProdutoId = request.ProdutoId,
                Disponivel = request.Disponivel,
                PrecoCustomizado = request.PrecoCustomizado
            };

            await unidadeProdutoRepository.AddAsync(novoItemCardapio);
            await unitOfWork.CommitAsync();

            var resposta = new CardapioItemResponse
            {
                ProdutoId = produtoEncontrado.Id,
                Nome = produtoEncontrado.Nome,
                Descricao = produtoEncontrado.Descricao,
                Categoria = produtoEncontrado.Categoria,
                Preco = novoItemCardapio.PrecoCustomizado ?? produtoEncontrado.Preco,
                Disponivel = novoItemCardapio.Disponivel,
                Sazonal = produtoEncontrado.Sazonal
            };

            return resposta;
        }

        public async Task<CardapioItemResponse> AtualizaProduto(long unidadeId, long produtoId, CardapioProdutoRequest request)
        {
            var unidadeEncontrada = await unidadeRepository.GetByIdAsync(unidadeId);
            if (unidadeEncontrada is null) throw new NotFoundException("Unidade não localizada.");

            var produtoEncontrado = await produtoRepository.GetByIdAsync(produtoId);
            if (produtoEncontrado is null) throw new NotFoundException("Produto não localizado.");

            var itemCardapioAtual = await unidadeProdutoRepository.GetByUnidadeProdutoAsync(unidadeId, produtoId);
            if (itemCardapioAtual is null)
                throw new NotFoundException("Produto não faz parte do cardápio desta unidade.");

            itemCardapioAtual.Disponivel = request.Disponivel;
            itemCardapioAtual.PrecoCustomizado = request.PrecoCustomizado;

            await unidadeProdutoRepository.UpdateAsync(itemCardapioAtual);
            await unitOfWork.CommitAsync();

            var resposta = new CardapioItemResponse
            {
                ProdutoId = produtoEncontrado.Id,
                Nome = produtoEncontrado.Nome,
                Descricao = produtoEncontrado.Descricao,
                Categoria = produtoEncontrado.Categoria,
                Preco = itemCardapioAtual.PrecoCustomizado ?? produtoEncontrado.Preco,
                Disponivel = itemCardapioAtual.Disponivel,
                Sazonal = produtoEncontrado.Sazonal
            };

            return resposta;
        }
    }
}
