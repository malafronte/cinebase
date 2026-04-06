using Microsoft.EntityFrameworkCore;
using FilmAPI.Data;
using FilmAPI.Model;

namespace FilmAPI.Data;

public class DataSeeder
{
    private readonly FilmDbContext _context;

    public DataSeeder(FilmDbContext context)
    {
        _context = context;
    }

    public async Task SeedAsync()
    {
        await SeedAdminAsync();
        await SeedCategorieAsync();
    }

    private async Task SeedAdminAsync()
    {
        if (_context.Users.Any())
            return;

        var adminEmail = Environment.GetEnvironmentVariable("ADMIN_SEED_EMAIL") ?? "admin@cinebase.it";
        var adminPassword = Environment.GetEnvironmentVariable("ADMIN_SEED_PASSWORD") ?? "Admin123!";

        var admin = new User
        {
            Email = adminEmail,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(adminPassword),
            Nome = "Admin",
            Cognome = "CineBase",
            Ruolo = UserRole.Admin,
            DataRegistrazione = DateTime.UtcNow
        };

        _context.Users.Add(admin);
        await _context.SaveChangesAsync();
    }

    private async Task SeedCategorieAsync()
    {
        if (_context.Categorie.Any())
            return;

        var categorie = new[]
        {
            "Drammatico", "Commedia", "Avventura", "Fantasy", "Horror", "Azione",
            "Fantascienza", "Thriller", "Animazione", "Documentario", "Romantico", "Storico"
        };

        foreach (var nome in categorie)
        {
            _context.Categorie.Add(new Categoria { Nome = nome });
        }

        await _context.SaveChangesAsync();
    }
}