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
    [Route("api")]
    public class EstoqueController(IEstoqueService estoqueService) : ControllerBase
    {
        [HttpGet("unidades/{unidadeId}/estoque")]
        [Authorize(Roles = $"{Roles.Admin},{Roles.Gerente},{Roles.Atendente}")]
        [SwaggerOperation(Summary = "Consulta o estoque de uma unidade")]
        [ProducesResponseType(typeof(ResultPaginado<EstoqueResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(typeof(ErroResponse), StatusCodes.Status404NotFound)]
        public async Task<ActionResult> GetEstoque(long unidadeId, [FromQuery] int pagina = 1, [FromQuery] int tamanhoPagina = 10)
        {
            var response = await estoqueService.GetEstoquePorUnidade(unidadeId, pagina, tamanhoPagina);
            return Ok(response);
        }

        [HttpPost("estoque/movimentos")]
        [Authorize(Roles = $"{Roles.Admin},{Roles.Gerente}")]
        [SwaggerOperation(Summary = "Registra um movimento no estoque (ADMIN ou GERENTE)")]
        [ProducesResponseType(typeof(MovimentoEstoqueResponse), StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(ErroResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ErroResponse), StatusCodes.Status409Conflict)]
        [ProducesResponseType(typeof(ErroResponse), StatusCodes.Status422UnprocessableEntity)]
        public async Task<ActionResult> CriarMovimento([FromBody] EstoqueMovimentoRequest request)
        {
            var userId = User.GetUserId();
            var ipAddress = HttpContext.GetIp();
            var response = await estoqueService.CriarMovimento(request, userId, ipAddress);
            return StatusCode(StatusCodes.Status201Created, response);
        }

        [HttpGet("estoque/movimentos")]
        [Authorize(Roles = $"{Roles.Admin},{Roles.Gerente},{Roles.Atendente}")]
        [SwaggerOperation(Summary = "Lista movimentos de estoque com filtros por unidade e produto")]
        [ProducesResponseType(typeof(ResultPaginado<MovimentoEstoqueResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<ActionResult> ListaMovimentos(
            [FromQuery] long? unidadeId,
            [FromQuery] long? produtoId,
            [FromQuery] int pagina = 1,
            [FromQuery] int tamanhoPagina = 10)
        {
            var response = await estoqueService.ListaMovimentos(unidadeId, produtoId, pagina, tamanhoPagina);
            return Ok(response);
        }
    }
}
