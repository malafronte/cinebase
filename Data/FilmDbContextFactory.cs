using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using FilmAPI.Data;
using DotNetEnv;

namespace FilmAPI.Data;

public class FilmDbContextFactory : IDesignTimeDbContextFactory<FilmDbContext>
{
    public FilmDbContext CreateDbContext(string[] args)
    {
        Env.Load();
        
        var dbHost = Environment.GetEnvironmentVariable("DB_HOST") ?? "localhost";
        var dbPort = Environment.GetEnvironmentVariable("DB_PORT") ?? "3306";
        var dbName = Environment.GetEnvironmentVariable("DB_NAME") ?? "film-api-db";
        var dbUser = Environment.GetEnvironmentVariable("DB_USER") ?? "root";
        var dbPassword = Environment.GetEnvironmentVariable("DB_PASSWORD") ?? "root";

        var connectionString = $"Server={dbHost};Port={dbPort};Database={dbName};User Id={dbUser};Password={dbPassword};";
        
        var optionsBuilder = new DbContextOptionsBuilder<FilmDbContext>();
        optionsBuilder.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString));

        return new FilmDbContext(optionsBuilder.Options);
    }
}
