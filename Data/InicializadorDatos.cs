using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FacciStats;

public static class InicializadorDatos
{
    public static async Task PrepararAsync(IServiceProvider servicios, IConfiguration configuracion)
    {
        using var scope = servicios.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync();
        if (await db.Usuarios.AnyAsync(x => x.Rol == "Administrador")) return;

        var email = configuracion["Admin:Email"];
        var password = configuracion["Admin:Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password)) return;
        if (password.Length < 12) throw new InvalidOperationException("Admin:Password debe tener al menos 12 caracteres.");
        email = email.Trim().ToLowerInvariant();
        if (await db.Usuarios.AnyAsync(x => x.Email == email))
            throw new InvalidOperationException("El correo inicial de administrador ya pertenece a otro usuario. Usa un correo nuevo.");
        var usuario = new Usuario { Nombre = "Administrador", Email = email, Rol = "Administrador" };
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<Usuario>>();
        usuario.PasswordHash = hasher.HashPassword(usuario, password);
        db.Usuarios.Add(usuario);
        await db.SaveChangesAsync();
    }
}
