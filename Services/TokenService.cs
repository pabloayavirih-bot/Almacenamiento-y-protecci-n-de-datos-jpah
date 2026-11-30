using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace FacciStats;

public interface ITokenService
{
    LoginRespuestaDto Generar(Usuario usuario);
}

public class TokenService(IConfiguration configuracion) : ITokenService
{
    public LoginRespuestaDto Generar(Usuario usuario)
    {
        var expira = DateTime.UtcNow.AddMinutes(configuracion.GetValue<int>("Jwt:MinutosExpiracion", 30));
        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity([
                new Claim("sub", usuario.Id.ToString()),
                new Claim("email", usuario.Email),
                new Claim("name", usuario.Nombre),
                new Claim("role", usuario.Rol)
            ]),
            Expires = expira,
            Issuer = configuracion["Jwt:Emisor"],
            Audience = configuracion["Jwt:Audiencia"],
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(configuracion["Jwt:Clave"]!)),
                SecurityAlgorithms.HmacSha256)
        };
        return new(new JsonWebTokenHandler().CreateToken(descriptor), expira, usuario.Nombre, usuario.Rol);
    }
}
