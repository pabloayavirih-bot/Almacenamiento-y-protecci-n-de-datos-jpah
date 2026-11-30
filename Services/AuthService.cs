using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FacciStats;

public interface IAuthService
{
    Task<LoginRespuestaDto?> LoginAsync(LoginDto dto);
}

public class AuthService(AppDbContext db, IPasswordHasher<Usuario> hasher,
    ITokenService tokens, ILogger<AuthService> logger) : IAuthService
{
    public async Task<LoginRespuestaDto?> LoginAsync(LoginDto dto)
    {
        var email = dto.Email.Trim().ToLowerInvariant();
        var usuario = await db.Usuarios.FirstOrDefaultAsync(x => x.Email == email);
        if (usuario is null)
        {
            logger.LogWarning("Login fallido: credenciales inválidas");
            return null;
        }
        var resultado = hasher.VerifyHashedPassword(usuario, usuario.PasswordHash, dto.Password);
        if (resultado == PasswordVerificationResult.Failed)
        {
            logger.LogWarning("Login fallido para usuario {UsuarioId}", usuario.Id);
            return null;
        }
        if (resultado == PasswordVerificationResult.SuccessRehashNeeded)
        {
            usuario.PasswordHash = hasher.HashPassword(usuario, dto.Password);
            await db.SaveChangesAsync();
        }
        logger.LogInformation("Login correcto para usuario {UsuarioId}", usuario.Id);
        return tokens.Generar(usuario);
    }
}
