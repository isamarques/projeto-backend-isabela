using Core.Data;
using Domain.Contracts.Exceptions;
using Domain.Contracts.Requests;
using Domain.Contracts.Responses;
using Domain.Entities;
using Domain.Repositories;
using Service.Interfaces;

namespace Service.Services
{
    public class AuthService(IUsuarioRepository usuarioRepository, IJwtTokenService tokenService, IUnitOfWork unitOfWork) : IAuthService
    {
        public async Task<AuthResponse> RegisterAsync(RegisterRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Senha) || string.IsNullOrWhiteSpace(request.Nome))
            {
                throw new ArgumentException("Nome, e-mail e senha são obrigatórios.");
            }

            var emailJaExiste = await usuarioRepository.EmailExistsAsync(request.Email);
            if (emailJaExiste)
            {
                throw new BusinessException("EMAIL_DUPLICADO", "E-mail já cadastrado.", 409);
            }

            var hashSenha = BCrypt.Net.BCrypt.HashPassword(request.Senha);

            var novoUsuario = new Usuario
            {
                Nome = request.Nome,
                Email = request.Email,
                SenhaHash = hashSenha,
                Role = request.Role,
                Ativo = true
            };

            await usuarioRepository.AddAsync(novoUsuario);
            await unitOfWork.CommitAsync();

            var resposta = new AuthResponse
            {
                Id = novoUsuario.Id,
                Nome = novoUsuario.Nome,
                Email = novoUsuario.Email,
                Role = novoUsuario.Role,
                Token = tokenService.GenerateToken(novoUsuario),
                ExpiresAt = tokenService.GetTokenExpiryTime()
            };

            return resposta;
        }

        public async Task<AuthResponse> LoginAsync(LoginRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Senha))
            {
                throw new ArgumentException("E-mail e senha são obrigatórios.");
            }

            var usuarioAutenticado = await usuarioRepository.GetByEmailAsync(request.Email);
            if (usuarioAutenticado == null || !usuarioAutenticado.Ativo)
            {
                throw new UnauthorizedAccessException("E-mail ou senha incorretos.");
            }

            var senhaValida = BCrypt.Net.BCrypt.Verify(request.Senha, usuarioAutenticado.SenhaHash);
            if (!senhaValida)
            {
                throw new UnauthorizedAccessException("E-mail ou senha incorretos.");
            }

            var resposta = new AuthResponse
            {
                Id = usuarioAutenticado.Id,
                Nome = usuarioAutenticado.Nome,
                Email = usuarioAutenticado.Email,
                Role = usuarioAutenticado.Role,
                Token = tokenService.GenerateToken(usuarioAutenticado),
                ExpiresAt = tokenService.GetTokenExpiryTime()
            };

            return resposta;
        }

        public async Task<UsuarioResponse> GetMeAsync(long usuarioId)
        {
            var usuarioEncontrado = await usuarioRepository.GetByIdAsync(usuarioId);
            if (usuarioEncontrado == null)
            {
                throw new NotFoundException("Usuário não localizado.");
            }

            var resposta = new UsuarioResponse
            {
                Id = usuarioEncontrado.Id,
                Nome = usuarioEncontrado.Nome,
                Email = usuarioEncontrado.Email,
                Role = usuarioEncontrado.Role,
                Ativo = usuarioEncontrado.Ativo
            };

            return resposta;
        }
    }
}
