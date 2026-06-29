using Domain.Contracts;
using Domain.Contracts.Requests;
using Domain.Contracts.Responses;
using Domain.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Projeto_Desenvolvimento_Back_end.Configurations;
using Service.Interfaces;
using Swashbuckle.AspNetCore.Annotations;

namespace Projeto_Desenvolvimento_Back_end.Controllers
{
    [ApiController]
    [Authorize]
    [Route("api/[controller]")]
    public class PedidosController(IPedidoService pedidoService) : ControllerBase
    {
        [HttpPost]
        [SwaggerOperation(Summary = "Cria um pedido e processa o pagamento simulado")]
        [ProducesResponseType(typeof(PedidoResponse), StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(ErroResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ErroResponse), StatusCodes.Status409Conflict)]
        [ProducesResponseType(typeof(ErroResponse), StatusCodes.Status422UnprocessableEntity)]
        public async Task<ActionResult> CriarPedido([FromBody] CriarPedidoRequest request)
        {
            var response = await pedidoService.CriarPedido(request, User.GetUserId(), HttpContext.GetIp());
            return CreatedAtAction(nameof(GetPedido), new { pedidoId = response.PedidoId }, response);
        }

        [HttpGet]
        [SwaggerOperation(Summary = "Lista pedidos com filtros por canal e status")]
        [ProducesResponseType(typeof(ResultPaginado<PedidoResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<ActionResult> ListaPedidos(
            [FromQuery] string? canalPedido,
            [FromQuery] string? status,
            [FromQuery] int pagina = 1,
            [FromQuery] int tamanhoPagina = 10)
        {
            var userId = User.GetUserId();
            var userRole = User.GetUserRole();
            var response = await pedidoService.ListaPedidos(canalPedido, status, userId, userRole, pagina, tamanhoPagina);
            return Ok(response);
        }

        [HttpGet("{pedidoId}")]
        [SwaggerOperation(Summary = "Retorna um pedido pelo identificador")]
        [ProducesResponseType(typeof(PedidoResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ErroResponse), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(ErroResponse), StatusCodes.Status404NotFound)]
        public async Task<ActionResult> GetPedido(long pedidoId)
        {
            var userId = User.GetUserId();
            var userRole = User.GetUserRole();
            var response = await pedidoService.GetPedido(pedidoId, userId, userRole);
            return Ok(response);
        }

        [HttpPatch("{pedidoId}/status")]
        [Authorize(Roles = $"{Roles.Admin},{Roles.Gerente},{Roles.Cozinha},{Roles.Atendente}")]
        [SwaggerOperation(Summary = "Atualiza o status do pedido conforme as transições permitidas")]
        [ProducesResponseType(typeof(PedidoResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ErroResponse), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(ErroResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ErroResponse), StatusCodes.Status409Conflict)]
        public async Task<ActionResult> AtualizarStatus(long pedidoId, [FromBody] AtualizarStatusPedidoRequest request)
        {
            var userId = User.GetUserId();
            var userRole = User.GetUserRole();
            var response = await pedidoService.AtualizarStatus(pedidoId, request, userId, userRole, HttpContext.GetIp());
            return Ok(response);
        }

        [HttpPost("{pedidoId}/cancelar")]
        [Authorize(Roles = $"{Roles.Admin},{Roles.Gerente},{Roles.Atendente}")]
        [SwaggerOperation(Summary = "Cancela um pedido existente (ADMIN, GERENTE ou ATENDENTE)")]
        [ProducesResponseType(typeof(PedidoResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ErroResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ErroResponse), StatusCodes.Status409Conflict)]
        public async Task<ActionResult> Cancelar(long pedidoId)
        {
            var userId = User.GetUserId();
            var userRole = User.GetUserRole();
            var response = await pedidoService.CancelarPedido(pedidoId, userId, userRole, HttpContext.GetIp());
            return Ok(response);
        }
    }
}
