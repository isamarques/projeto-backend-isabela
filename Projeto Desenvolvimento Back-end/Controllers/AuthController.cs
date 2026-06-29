using Domain.Contracts;
using Domain.Contracts.Requests;
using Domain.Contracts.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Service.Interfaces;
using Swashbuckle.AspNetCore.Annotations;
using System.Security.Claims;

namespace Projeto_Desenvolvimento_Back_end.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController(IAuthService authService, ILogger<AuthController> logger) : ControllerBase
    {

        [HttpPost("register")]
        [AllowAnonymous]
        [SwaggerOperation(Summary = "Cadastra um novo usuário")]
        [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(ErroResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ErroResponse), StatusCodes.Status409Conflict)]
        public async Task<ActionResult> Register([FromBody] RegisterRequest request)
        {
            logger.LogInformation("Tentativa de registro para email: {Email}", request.Email);
            var response = await authService.RegisterAsync(request);
            return CreatedAtAction(nameof(GetMe), response);
        }

        [HttpPost("login")]
        [AllowAnonymous]
        [SwaggerOperation(Summary = "Autentica um usuário e retorna o token de acesso")]
        [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ErroResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ErroResponse), StatusCodes.Status401Unauthorized)]
        public async Task<ActionResult> Login([FromBody] LoginRequest request)
        {
            logger.LogInformation("Tentativa de login para email: {Email}", request.Email);
            var response = await authService.LoginAsync(request);
            return Ok(response);
        }

        [HttpGet("me")]
        [Authorize]
        [SwaggerOperation(Summary = "Retorna os dados do usuário autenticado")]
        [ProducesResponseType(typeof(UsuarioResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ErroResponse), StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(typeof(ErroResponse), StatusCodes.Status404NotFound)]
        public async Task<ActionResult> GetMe()
        {
            var claimUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!long.TryParse(claimUserId, out var userId))
            {
                logger.LogWarning("Falha ao extrair ID do usuário do token");
                return Unauthorized(new ErroResponse("NAO_AUTORIZADO", "Token inválido."));
            }

            var response = await authService.GetMeAsync(userId);
            return Ok(response);
        }
    }
}
