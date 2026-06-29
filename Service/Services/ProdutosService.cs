using Core.Data;
using Domain.Contracts.Exceptions;
using Domain.Contracts.Requests;
using Domain.Contracts.Responses;
using Domain.Entities;
using Domain.Repositories;
using Service.Interfaces;

namespace Service.Services
{
    public class ProdutosService(IProdutoRepository produtoRepository, IUnitOfWork unitOfWork) : IProdutosService
    {
        public async Task<ResultPaginado<ProdutoResponse>> ListaProdutos(int pagina = 1, int tamanhoPagina = 10)
        {
            var produtos = await produtoRepository.ListPaginatedAsync(pagina, tamanhoPagina);

            if (!produtos.Items.Any()) throw new EmptyListException("Nenhum produto foi localizado.");

            return produtos;
        }

        public async Task<ProdutoResponse> GetProduto(long produtoId)
        {
            var produtoEncontrado = await produtoRepository.GetByIdAsync(produtoId);

            if (produtoEncontrado is null) throw new NotFoundException("Produto não localizado.");

            var resposta = new ProdutoResponse
            {
                Id = produtoEncontrado.Id,
                Nome = produtoEncontrado.Nome,
                Descricao = produtoEncontrado.Descricao,
                Preco = produtoEncontrado.Preco,
                Categoria = produtoEncontrado.Categoria,
                Ativo = produtoEncontrado.Ativo,
                Sazonal = produtoEncontrado.Sazonal
            };

            return resposta;
        }

        public async Task<ProdutoResponse> CadastraProduto(ProdutoRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Nome))
                throw new ValidationException("O nome do produto é obrigatório.",
                    [new("nome", "Preenchimento obrigatório")]);

            if (request.Preco < 0)
                throw new ValidationException("O preço não pode ser menor que zero.",
                    [new("preco", "Informe um valor maior ou igual a zero")]);

            var novoProduto = new Produto
            {
                Nome = request.Nome,
                Descricao = request.Descricao,
                Preco = request.Preco,
                Categoria = request.Categoria,
                Ativo = request.Ativo,
                Sazonal = request.Sazonal
            };

            await produtoRepository.AddAsync(novoProduto);
            await unitOfWork.CommitAsync();

            var resposta = new ProdutoResponse
            {
                Id = novoProduto.Id,
                Nome = novoProduto.Nome,
                Descricao = novoProduto.Descricao,
                Preco = novoProduto.Preco,
                Categoria = novoProduto.Categoria,
                Ativo = novoProduto.Ativo,
                Sazonal = novoProduto.Sazonal
            };

            return resposta;
        }

        public async Task<ProdutoResponse> AtualizaProduto(long produtoId, ProdutoRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Nome))
                throw new ValidationException("O nome do produto é obrigatório.",
                    [new("nome", "Preenchimento obrigatório")]);

            if (request.Preco < 0)
                throw new ValidationException("O preço não pode ser menor que zero.",
                    [new("preco", "Informe um valor maior ou igual a zero")]);

            var produtoEncontrado = await produtoRepository.GetByIdAsync(produtoId);

            if (produtoEncontrado is null) throw new NotFoundException("Produto não localizado.");

            produtoEncontrado.Nome = request.Nome;
            produtoEncontrado.Descricao = request.Descricao;
            produtoEncontrado.Preco = request.Preco;
            produtoEncontrado.Categoria = request.Categoria;
            produtoEncontrado.Ativo = request.Ativo;
            produtoEncontrado.Sazonal = request.Sazonal;

            await produtoRepository.UpdateAsync(produtoEncontrado);
            await unitOfWork.CommitAsync();

            var resposta = new ProdutoResponse
            {
                Id = produtoEncontrado.Id,
                Nome = produtoEncontrado.Nome,
                Descricao = produtoEncontrado.Descricao,
                Preco = produtoEncontrado.Preco,
                Categoria = produtoEncontrado.Categoria,
                Ativo = produtoEncontrado.Ativo,
                Sazonal = produtoEncontrado.Sazonal
            };

            return resposta;
        }

        public async Task RemoveProduto(long produtoId)
        {
            var produtoEncontrado = await produtoRepository.GetByIdAsync(produtoId);

            if (produtoEncontrado is null) throw new NotFoundException("Produto não localizado.");

            produtoEncontrado.Ativo = false;
            await produtoRepository.UpdateAsync(produtoEncontrado);
            await unitOfWork.CommitAsync();
        }
    }
}
