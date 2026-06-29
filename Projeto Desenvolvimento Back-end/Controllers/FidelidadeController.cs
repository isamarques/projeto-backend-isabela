using Domain.Contracts;
using Domain.Contracts.Requests;
using Domain.Contracts.Responses;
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
    public class FidelidadeController(IFidelidadeService fidelidadeService) : ControllerBase
    {
        [HttpGet("saldo")]
        [SwaggerOperation(Summary = "Consulta o saldo de pontos do cliente logado")]
        [ProducesResponseType(typeof(FidelidadeSaldoResponse), StatusCodes.Status200OK)]
        public async Task<ActionResult> GetSaldo()
        {
            var userId = User.GetUserId();
            var response = await fidelidadeService.GetSaldo(userId);
            return Ok(response);
        }

        [HttpGet("historico")]
        [SwaggerOperation(Summary = "Consulta o histórico de pontos do cliente logado")]
        [ProducesResponseType(typeof(ResultPaginado<FidelidadeHistoricoResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<ActionResult> GetHistorico([FromQuery] int pagina = 1, [FromQuery] int tamanhoPagina = 10)
        {
            var userId = User.GetUserId();
            var response = await fidelidadeService.GetHistorico(userId, pagina, tamanhoPagina);
            return Ok(response);
        }

        [HttpPost("resgatar")]
        [SwaggerOperation(Summary = "Realiza o resgate de pontos de fidelidade")]
        [ProducesResponseType(typeof(FidelidadeSaldoResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ErroResponse), StatusCodes.Status422UnprocessableEntity)]
        public async Task<ActionResult> Resgatar([FromBody] ResgatarPontosRequest request)
        {
            var userId = User.GetUserId();
            var response = await fidelidadeService.Resgatar(userId, request);
            return Ok(response);
        }

        [HttpPut("consentimento")]
        [SwaggerOperation(Summary = "Registra o consentimento de marketing conforme a LGPD")]
        [ProducesResponseType(typeof(FidelidadeSaldoResponse), StatusCodes.Status200OK)]
        public async Task<ActionResult> AtualizarConsentimento([FromBody] ConsentimentoRequest request)
        {
            var userId = User.GetUserId();
            var response = await fidelidadeService.AtualizarConsentimento(userId, request);
            return Ok(response);
        }
    }
}
