using System.Text.Json;
using Domain.Entities;
using Domain.Enums;
using Service.Interfaces;

namespace Service.Gateways
{
    public class MockPaymentGateway : IPaymentGateway
    {
        public Task<PaymentResult> ProcessarPagamentoAsync(Pedido pedido, string formaPagamento)
        {
            formaPagamento = (formaPagamento ?? string.Empty).Trim().ToUpperInvariant();

            var requisicaoJson = JsonSerializer.Serialize(new
            {
                pedidoId = pedido.Id,
                total = pedido.Total,
                formaPagamento
            });

            var transacaoIdMock = $"mock-{Guid.NewGuid():N}".Substring(0, 13);
            var pagamentoAprovado = formaPagamento == "MOCK" && pedido.Total > 0;
            var statusPagamento = pagamentoAprovado ? StatusPagamentoEnum.Aprovado : StatusPagamentoEnum.Recusado;

            string mensagemRetorno = pagamentoAprovado
                ? "Pagamento aprovado pelo ambiente simulado."
                : pedido.Total <= 0
                    ? "Pagamento recusado: total inválido."
                    : "Pagamento recusado pelo ambiente simulado.";

            var respostaJson = JsonSerializer.Serialize(new
            {
                status = statusPagamento.ToString(),
                transactionId = transacaoIdMock,
                message = mensagemRetorno
            });

            var resultado = new PaymentResult
            {
                Aprovado = pagamentoAprovado,
                Status = statusPagamento,
                TransactionId = transacaoIdMock,
                Message = mensagemRetorno,
                PayloadRequest = requisicaoJson,
                PayloadResponse = respostaJson
            };

            return Task.FromResult(resultado);
        }
    }
}
