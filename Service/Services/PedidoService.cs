using Core.Data;
using Domain.Contracts;
using Domain.Contracts.Exceptions;
using Domain.Contracts.Requests;
using Domain.Contracts.Responses;
using Domain.Entities;
using Domain.Enums;
using Domain.Helpers;
using Domain.Repositories;
using Service.Interfaces;

namespace Service.Services
{
    public class PedidoService(
        IPedidoRepository pedidoRepository,
        IUnidadeRepository unidadeRepository,
        IProdutoRepository produtoRepository,
        IUnidadeProdutoRepository unidadeProdutoRepository,
        IEstoqueRepository estoqueRepository,
        IMovimentoEstoqueRepository movimentoEstoqueRepository,
        IPagamentoRepository pagamentoRepository,
        IPaymentGateway paymentGateway,
        IFidelidadeService fidelidadeService,
        IAuditoriaService auditoriaService,
        IUnitOfWork unitOfWork) : IPedidoService
    {
        private static readonly Dictionary<StatusPedidoEnum, StatusPedidoEnum[]> Transicoes = new()
        {
            [StatusPedidoEnum.Criado] = [StatusPedidoEnum.AguardandoPagamento],
            [StatusPedidoEnum.AguardandoPagamento] = [StatusPedidoEnum.Pago, StatusPedidoEnum.PagamentoRecusado, StatusPedidoEnum.Cancelado],
            [StatusPedidoEnum.Pago] = [StatusPedidoEnum.EmPreparo, StatusPedidoEnum.Cancelado],
            [StatusPedidoEnum.EmPreparo] = [StatusPedidoEnum.Pronto],
            [StatusPedidoEnum.Pronto] = [StatusPedidoEnum.Entregue],
        };

        public async Task<PedidoResponse> CriarPedido(CriarPedidoRequest request, long clienteId, string? ip)
        {
            if (string.IsNullOrWhiteSpace(request.CanalPedido))
                throw new BusinessException("CANAL_PEDIDO_INVALIDO", "O canal do pedido é obrigatório.", 422, [new ErroDetalhe("canalPedido", "Campo obrigatório")]);

            if (!EnumExtensions.TryParseApi<CanalPedidoEnum>(request.CanalPedido, out var canalPedido))
                throw new BusinessException("CANAL_PEDIDO_INVALIDO", "O canal informado para o pedido é inválido.", 422, [new ErroDetalhe("canalPedido", "Valores aceitos: APP, TOTEM, BALCÃO, PICKUP e WEB")]);

            var itensInformados = request.Itens?.ToList() ?? [];
            if (itensInformados.Count == 0)
                throw new ValidationException("O pedido precisa ter pelo menos um item.", [new ErroDetalhe("itens", "Lista vazia")]);

            var unidade = await unidadeRepository.GetByIdAsync(request.UnidadeId);
            if (unidade is null) throw new NotFoundException("Unidade não localizada.");

            var itensPedido = new List<LinhaPedido>();
            var itensSemEstoque = new List<ErroDetalhe>();

            for (int i = 0; i < itensInformados.Count; i++)
            {
                var itemPedido = itensInformados[i];

                if (itemPedido.Quantidade <= 0)
                    throw new ValidationException("A quantidade deve ser maior que zero.", [new ErroDetalhe($"itens[{i}].quantidade", "Deve ser maior que zero")]);

                var produtoEncontrado = await produtoRepository.GetByIdAsync(itemPedido.ProdutoId);
                if (produtoEncontrado is null)
                    throw new NotFoundException($"Produto {itemPedido.ProdutoId} não localizado.");

                var itemCardapio = await unidadeProdutoRepository.GetByUnidadeProdutoAsync(request.UnidadeId, itemPedido.ProdutoId);
                if (itemCardapio is null || !itemCardapio.Disponivel || !produtoEncontrado.Ativo)
                    throw new ValidationException($"Produto {produtoEncontrado.Nome} não está disponível nesta unidade no momento.", [new ErroDetalhe($"itens[{i}].produtoId", "Produto indisponível na unidade")]);

                var estoque = await estoqueRepository.GetByUnidadeProdutoAsync(request.UnidadeId, itemPedido.ProdutoId);
                var quantidadeDisponivel = estoque?.QuantidadeAtual ?? 0;
                if (estoque is null || quantidadeDisponivel < itemPedido.Quantidade)
                    itensSemEstoque.Add(new ErroDetalhe($"itens[{i}].quantidade", $"Em estoque: {quantidadeDisponivel}"));

                var precoUnitario = itemCardapio.PrecoCustomizado ?? produtoEncontrado.Preco;
                itensPedido.Add(new LinhaPedido(produtoEncontrado, estoque, itemPedido.Quantidade, precoUnitario));
            }

            if (itensSemEstoque.Count > 0)
                throw new EstoqueInsuficienteException("Não há estoque suficiente para um ou mais itens.", itensSemEstoque);

            await unitOfWork.BeginTransactionAsync();

            var pedido = new Pedido
            {
                ClienteId = clienteId,
                UnidadeId = request.UnidadeId,
                CanalPedido = canalPedido,
                Status = StatusPedidoEnum.AguardandoPagamento,
                Total = itensPedido.Sum(item => item.Subtotal),
                Itens = itensPedido.Select(item => new ItemPedido
                {
                    ProdutoId = item.Produto.Id,
                    Quantidade = item.Quantidade,
                    PrecoUnitario = item.PrecoUnitario,
                    Subtotal = item.Subtotal
                }).ToList()
            };

            await pedidoRepository.AddAsync(pedido);
            await unitOfWork.SaveChangesAsync();

            var resultadoPagamento = await paymentGateway.ProcessarPagamentoAsync(pedido, request.FormaPagamento);

            var registroPagamento = new Pagamento
            {
                PedidoId = pedido.Id,
                Status = resultadoPagamento.Status,
                FormaPagamento = (request.FormaPagamento ?? "MOCK").ToUpperInvariant(),
                GatewayTransactionId = resultadoPagamento.TransactionId,
                PayloadRequest = resultadoPagamento.PayloadRequest,
                PayloadResponse = resultadoPagamento.PayloadResponse
            };
            await pagamentoRepository.AddAsync(registroPagamento);

            if (resultadoPagamento.Aprovado)
            {
                foreach (var linhaPedido in itensPedido)
                {
                    linhaPedido.Estoque!.QuantidadeAtual -= linhaPedido.Quantidade;
                    await estoqueRepository.UpdateAsync(linhaPedido.Estoque);

                    await movimentoEstoqueRepository.AddAsync(new MovimentoEstoque
                    {
                        EstoqueId = linhaPedido.Estoque.Id,
                        TipoMovimento = TipoMovimentoEnum.Saida,
                        Quantidade = linhaPedido.Quantidade,
                        Motivo = $"Baixa pelo pedido #{pedido.Id}",
                        UsuarioId = clienteId
                    });
                }

                pedido.Status = StatusPedidoEnum.Pago;
                await fidelidadeService.AcumularPontosAsync(clienteId, pedido.Id, pedido.Total);
            }
            else
            {
                pedido.Status = StatusPedidoEnum.PagamentoRecusado;
            }

            await pedidoRepository.UpdateAsync(pedido);

            await auditoriaService.RegistrarAsync(
                acao: "CRIAR_PEDIDO",
                entidade: nameof(Pedido),
                entidadeId: pedido.Id,
                usuarioId: clienteId,
                ip: ip,
                depois: new { pedido.Id, status = pedido.Status.ToApiString(), pedido.Total, canal = canalPedido.ToApiString() });

            await unitOfWork.CommitAsync();

            pedido.Pagamento = registroPagamento;
            return new PedidoResponse
            {
                PedidoId = pedido.Id,
                Status = pedido.Status.ToApiString(),
                CanalPedido = pedido.CanalPedido.ToApiString(),
                UnidadeId = pedido.UnidadeId,
                ClienteId = pedido.ClienteId,
                Total = pedido.Total,
                CreatedAt = pedido.CreatedAt,
                Pagamento = new PagamentoResponse
                {
                    Id = registroPagamento.Id,
                    PedidoId = registroPagamento.PedidoId,
                    Status = registroPagamento.Status.ToApiString(),
                    FormaPagamento = registroPagamento.FormaPagamento,
                    TransactionId = registroPagamento.GatewayTransactionId,
                    CreatedAt = registroPagamento.CreatedAt
                },
                Itens = itensPedido.Select(item => new ItemPedidoResponse
                {
                    ProdutoId = item.Produto.Id,
                    Nome = item.Produto.Nome,
                    Quantidade = item.Quantidade,
                    PrecoUnitario = item.PrecoUnitario,
                    Subtotal = item.Subtotal
                }).ToList()
            };
        }

        public async Task<ResultPaginado<PedidoResponse>> ListaPedidos(string? canalPedido, string? status, long requesterId, string requesterRole, int pagina = 1, int tamanhoPagina = 10)
        {
            CanalPedidoEnum? canalFiltro = null;
            if (!string.IsNullOrWhiteSpace(canalPedido))
            {
                if (!EnumExtensions.TryParseApi<CanalPedidoEnum>(canalPedido, out var c))
                    throw new BusinessException("CANAL_PEDIDO_INVALIDO", "O canal informado para o pedido é inválido.", 422);
                canalFiltro = c;
            }

            StatusPedidoEnum? statusFiltro = null;
            if (!string.IsNullOrWhiteSpace(status))
            {
                if (!EnumExtensions.TryParseApi<StatusPedidoEnum>(status, out var s))
                    throw new ValidationException("O status informado é inválido.");
                statusFiltro = s;
            }

            long? clienteFiltro = requesterRole == Roles.Cliente ? requesterId : null;

            var pedidos = await pedidoRepository.ListFiltradoAsync(clienteFiltro, canalFiltro, statusFiltro, pagina, tamanhoPagina);

            if (!pedidos.Items.Any()) throw new EmptyListException("Nenhum pedido foi localizado.");

            return pedidos.Map(p => new PedidoResponse
            {
                PedidoId = p.Id,
                Status = p.Status.ToApiString(),
                CanalPedido = p.CanalPedido.ToApiString(),
                UnidadeId = p.UnidadeId,
                ClienteId = p.ClienteId,
                Total = p.Total,
                CreatedAt = p.CreatedAt,
                Pagamento = p.Pagamento is null ? null : new PagamentoResponse
                {
                    Id = p.Pagamento.Id,
                    PedidoId = p.Pagamento.PedidoId,
                    Status = p.Pagamento.Status.ToApiString(),
                    FormaPagamento = p.Pagamento.FormaPagamento,
                    TransactionId = p.Pagamento.GatewayTransactionId,
                    CreatedAt = p.Pagamento.CreatedAt
                },
                Itens = p.Itens.Select(i => new ItemPedidoResponse
                {
                    ProdutoId = i.ProdutoId,
                    Nome = i.Produto?.Nome ?? string.Empty,
                    Quantidade = i.Quantidade,
                    PrecoUnitario = i.PrecoUnitario,
                    Subtotal = i.Subtotal
                }).ToList()
            });
        }

        public async Task<PedidoResponse> GetPedido(long pedidoId, long requesterId, string requesterRole)
        {
            var pedido = await pedidoRepository.GetCompletoAsync(pedidoId);
            if (pedido is null) throw new NotFoundException("Pedido não localizado.");

            if (requesterRole == Roles.Cliente && pedido.ClienteId != requesterId)
                throw new ForbiddenException("Você não tem permissão para acessar este pedido.");

            return new PedidoResponse
            {
                PedidoId = pedido.Id,
                Status = pedido.Status.ToApiString(),
                CanalPedido = pedido.CanalPedido.ToApiString(),
                UnidadeId = pedido.UnidadeId,
                ClienteId = pedido.ClienteId,
                Total = pedido.Total,
                CreatedAt = pedido.CreatedAt,
                Pagamento = pedido.Pagamento is null ? null : new PagamentoResponse
                {
                    Id = pedido.Pagamento.Id,
                    PedidoId = pedido.Pagamento.PedidoId,
                    Status = pedido.Pagamento.Status.ToApiString(),
                    FormaPagamento = pedido.Pagamento.FormaPagamento,
                    TransactionId = pedido.Pagamento.GatewayTransactionId,
                    CreatedAt = pedido.Pagamento.CreatedAt
                },
                Itens = pedido.Itens.Select(i => new ItemPedidoResponse
                {
                    ProdutoId = i.ProdutoId,
                    Nome = i.Produto?.Nome ?? string.Empty,
                    Quantidade = i.Quantidade,
                    PrecoUnitario = i.PrecoUnitario,
                    Subtotal = i.Subtotal
                }).ToList()
            };
        }

        public async Task<PedidoResponse> AtualizarStatus(long pedidoId, AtualizarStatusPedidoRequest request, long usuarioId, string requesterRole, string? ip)
        {
            if (!EnumExtensions.TryParseApi<StatusPedidoEnum>(request.NovoStatus, out var novoStatusPedido))
                throw new ValidationException("O status informado é inválido.",
                    [new ErroDetalhe("novoStatus", "Valor informado é inválido")]);

            var pedidoEncontrado = await pedidoRepository.GetCompletoAsync(pedidoId);
            if (pedidoEncontrado is null) throw new NotFoundException("Pedido não localizado.");

            if (pedidoEncontrado.Status == novoStatusPedido)
                throw new StatusPedidoInvalidoException($"O pedido já se encontra no status {novoStatusPedido.ToApiString()}.");

            if (!Transicoes.TryGetValue(pedidoEncontrado.Status, out var permitidos) || !permitidos.Contains(novoStatusPedido))
                throw new StatusPedidoInvalidoException(
                    $"A transição de {pedidoEncontrado.Status.ToApiString()} para {novoStatusPedido.ToApiString()} não é permitida.");

            if (requesterRole is not (Roles.Admin or Roles.Gerente))
            {
                var podeAlterar = novoStatusPedido switch
                {
                    StatusPedidoEnum.EmPreparo or StatusPedidoEnum.Pronto => requesterRole == Roles.Cozinha,
                    StatusPedidoEnum.Entregue => requesterRole is Roles.Atendente or Roles.Cozinha,
                    _ => false
                };

                if (!podeAlterar)
                    throw new ForbiddenException($"Seu perfil não tem permissão para alterar o pedido para {novoStatusPedido.ToApiString()}.");
            }

            var statusAnterior = pedidoEncontrado.Status;
            pedidoEncontrado.Status = novoStatusPedido;
            await pedidoRepository.UpdateAsync(pedidoEncontrado);

            await auditoriaService.RegistrarAsync(
                acao: "ALTERAR_STATUS_PEDIDO",
                entidade: nameof(Pedido),
                entidadeId: pedidoEncontrado.Id,
                usuarioId: usuarioId,
                ip: ip,
                antes: new { status = statusAnterior.ToApiString() },
                depois: new { status = novoStatusPedido.ToApiString() });

            await unitOfWork.CommitAsync();

            return new PedidoResponse
            {
                PedidoId = pedidoEncontrado.Id,
                Status = pedidoEncontrado.Status.ToApiString(),
                CanalPedido = pedidoEncontrado.CanalPedido.ToApiString(),
                UnidadeId = pedidoEncontrado.UnidadeId,
                ClienteId = pedidoEncontrado.ClienteId,
                Total = pedidoEncontrado.Total,
                CreatedAt = pedidoEncontrado.CreatedAt,
                Pagamento = pedidoEncontrado.Pagamento is null ? null : new PagamentoResponse
                {
                    Id = pedidoEncontrado.Pagamento.Id,
                    PedidoId = pedidoEncontrado.Pagamento.PedidoId,
                    Status = pedidoEncontrado.Pagamento.Status.ToApiString(),
                    FormaPagamento = pedidoEncontrado.Pagamento.FormaPagamento,
                    TransactionId = pedidoEncontrado.Pagamento.GatewayTransactionId,
                    CreatedAt = pedidoEncontrado.Pagamento.CreatedAt
                },
                Itens = pedidoEncontrado.Itens.Select(i => new ItemPedidoResponse
                {
                    ProdutoId = i.ProdutoId,
                    Nome = i.Produto?.Nome ?? string.Empty,
                    Quantidade = i.Quantidade,
                    PrecoUnitario = i.PrecoUnitario,
                    Subtotal = i.Subtotal
                }).ToList()
            };
        }

        public async Task<PedidoResponse> CancelarPedido(long pedidoId, long usuarioId, string requesterRole, string? ip)
        {
            var pedidoEncontrado = await pedidoRepository.GetCompletoAsync(pedidoId);
            if (pedidoEncontrado is null) throw new NotFoundException("Pedido não localizado.");

            if (pedidoEncontrado.Status == StatusPedidoEnum.Cancelado)
                throw new StatusPedidoInvalidoException($"O pedido já se encontra no status {StatusPedidoEnum.Cancelado.ToApiString()}.");

            if (!Transicoes.TryGetValue(pedidoEncontrado.Status, out var permitidos) || !permitidos.Contains(StatusPedidoEnum.Cancelado))
                throw new StatusPedidoInvalidoException(
                    $"A transição de {pedidoEncontrado.Status.ToApiString()} para {StatusPedidoEnum.Cancelado.ToApiString()} não é permitida.");

            await unitOfWork.BeginTransactionAsync();

            var pedidoJaPago = pedidoEncontrado.Status == StatusPedidoEnum.Pago;

            if (pedidoJaPago)
            {
                foreach (var itemPedido in pedidoEncontrado.Itens)
                {
                    var estoque = await estoqueRepository.GetByUnidadeProdutoAsync(pedidoEncontrado.UnidadeId, itemPedido.ProdutoId);
                    if (estoque is null) continue;

                    estoque.QuantidadeAtual += itemPedido.Quantidade;
                    await estoqueRepository.UpdateAsync(estoque);

                    await movimentoEstoqueRepository.AddAsync(new MovimentoEstoque
                    {
                        EstoqueId = estoque.Id,
                        TipoMovimento = TipoMovimentoEnum.Entrada,
                        Quantidade = itemPedido.Quantidade,
                        Motivo = $"Estorno do cancelamento do pedido #{pedidoEncontrado.Id}",
                        UsuarioId = usuarioId
                    });
                }
            }

            var statusAnterior = pedidoEncontrado.Status;
            pedidoEncontrado.Status = StatusPedidoEnum.Cancelado;
            await pedidoRepository.UpdateAsync(pedidoEncontrado);

            await auditoriaService.RegistrarAsync(
                acao: "CANCELAR_PEDIDO",
                entidade: nameof(Pedido),
                entidadeId: pedidoEncontrado.Id,
                usuarioId: usuarioId,
                ip: ip,
                antes: new { status = statusAnterior.ToApiString() },
                depois: new { status = StatusPedidoEnum.Cancelado.ToApiString() });

            await unitOfWork.CommitAsync();

            return new PedidoResponse
            {
                PedidoId = pedidoEncontrado.Id,
                Status = pedidoEncontrado.Status.ToApiString(),
                CanalPedido = pedidoEncontrado.CanalPedido.ToApiString(),
                UnidadeId = pedidoEncontrado.UnidadeId,
                ClienteId = pedidoEncontrado.ClienteId,
                Total = pedidoEncontrado.Total,
                CreatedAt = pedidoEncontrado.CreatedAt,
                Pagamento = pedidoEncontrado.Pagamento is null ? null : new PagamentoResponse
                {
                    Id = pedidoEncontrado.Pagamento.Id,
                    PedidoId = pedidoEncontrado.Pagamento.PedidoId,
                    Status = pedidoEncontrado.Pagamento.Status.ToApiString(),
                    FormaPagamento = pedidoEncontrado.Pagamento.FormaPagamento,
                    TransactionId = pedidoEncontrado.Pagamento.GatewayTransactionId,
                    CreatedAt = pedidoEncontrado.Pagamento.CreatedAt
                },
                Itens = pedidoEncontrado.Itens.Select(i => new ItemPedidoResponse
                {
                    ProdutoId = i.ProdutoId,
                    Nome = i.Produto?.Nome ?? string.Empty,
                    Quantidade = i.Quantidade,
                    PrecoUnitario = i.PrecoUnitario,
                    Subtotal = i.Subtotal
                }).ToList()
            };
        }

        private sealed record LinhaPedido(Produto Produto, Estoque? Estoque, int Quantidade, decimal PrecoUnitario)
        {
            public decimal Subtotal => PrecoUnitario * Quantidade;
        }
    }
}
