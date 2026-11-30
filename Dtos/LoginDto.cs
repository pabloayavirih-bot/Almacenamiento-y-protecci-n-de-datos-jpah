using System.ComponentModel.DataAnnotations;

namespace FacciStats;

public record LoginDto(
    [Required, EmailAddress, StringLength(150)] string Email,
    [Required, StringLength(200)] string Password);

public record LoginRespuestaDto(string Token, DateTime Expira, string Nombre, string Rol);
