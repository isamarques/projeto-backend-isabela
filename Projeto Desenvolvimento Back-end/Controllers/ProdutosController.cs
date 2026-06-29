using Domain.Contracts;
using Domain.Contracts.Requests;
using Domain.Contracts.Responses;
using Domain.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Service.Interfaces;
using Swashbuckle.AspNetCore.Annotations;

namespace Projeto_Desenvolvimento_Back_end.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ProdutosController(IProdutosService produtosService) : ControllerBase
    {
        [HttpGet]
        [SwaggerOperation(Summary = "Lista os produtos disponíveis")]
        [ProducesResponseType(typeof(ResultPaginado<ProdutoResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<ActionResult> ListaProdutos(int pagina = 1, int tamanhoPagina = 10)
        {
            var response = await produtosService.ListaProdutos(pagina, tamanhoPagina);
            return Ok(response);
        }

        [HttpGet("{produtoId}")]
        [SwaggerOperation(Summary = "Retorna um produto pelo identificador")]
        [ProducesResponseType(typeof(ProdutoResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ErroResponse), StatusCodes.Status404NotFound)]
        public async Task<ActionResult> GetProduto(long produtoId)
        {
            var response = await produtosService.GetProduto(produtoId);
            return Ok(response);
        }

        [HttpPost]
        [Authorize(Roles = $"{Roles.Admin},{Roles.Gerente}")]
        [SwaggerOperation(Summary = "Cadastra um novo produto (ADMIN ou GERENTE)")]
        [ProducesResponseType(typeof(ProdutoResponse), StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(ErroResponse), StatusCodes.Status422UnprocessableEntity)]
        public async Task<ActionResult> CadastraProduto([FromBody] ProdutoRequest request)
        {
            var response = await produtosService.CadastraProduto(request);
            return CreatedAtAction(nameof(GetProduto), new { produtoId = response.Id }, response);
        }

        [HttpPut("{produtoId}")]
        [Authorize(Roles = $"{Roles.Admin},{Roles.Gerente}")]
        [SwaggerOperation(Summary = "Atualiza um produto existente (ADMIN ou GERENTE)")]
        [ProducesResponseType(typeof(ProdutoResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ErroResponse), StatusCodes.Status404NotFound)]
        public async Task<ActionResult> AtualizaProduto(long produtoId, [FromBody] ProdutoRequest request)
        {
            var response = await produtosService.AtualizaProduto(produtoId, request);
            return Ok(response);
        }

        [HttpDelete("{produtoId}")]
        [Authorize(Roles = $"{Roles.Admin},{Roles.Gerente}")]
        [SwaggerOperation(Summary = "Inativa um produto (ADMIN ou GERENTE)")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(typeof(ErroResponse), StatusCodes.Status404NotFound)]
        public async Task<ActionResult> RemoveProduto(long produtoId)
        {
            await produtosService.RemoveProduto(produtoId);
            return NoContent();
        }
    }
}
