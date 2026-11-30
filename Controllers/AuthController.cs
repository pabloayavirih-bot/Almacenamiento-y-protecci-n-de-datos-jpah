using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace FacciStats;

[ApiController]
[Route("api/v1/auth")]
public class AuthController(IAuthService auth) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Login(LoginDto dto)
    {
        var respuesta = await auth.LoginAsync(dto);
        return respuesta is null
            ? Unauthorized(new { mensaje = "Correo o contraseña incorrectos." })
            : Ok(respuesta);
    }

    [HttpGet("yo")]
    [Authorize]
    public IActionResult Yo() => Ok(new
    {
        id = User.FindFirstValue("sub"),
        email = User.FindFirstValue("email"),
        nombre = User.FindFirstValue("name"),
        rol = User.FindFirstValue("role")
    });
}
