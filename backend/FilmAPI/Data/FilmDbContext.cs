using Microsoft.EntityFrameworkCore;
using FilmAPI.Model;

namespace FilmAPI.Data;

public class FilmDbContext : DbContext
{
    public FilmDbContext(DbContextOptions<FilmDbContext> options) : base(options)
    {
    }

    public DbSet<Regista> Registi { get; set; }
    public DbSet<Film> Films { get; set; }
    public DbSet<Cinema> Cinemas { get; set; }
    public DbSet<Proiezione> Proiezioni { get; set; }
    public DbSet<User> Users { get; set; }
    public DbSet<RefreshToken> RefreshTokens { get; set; }
    public DbSet<Prenotazione> Prenotazioni { get; set; }
    public DbSet<Categoria> Categorie { get; set; }
    public DbSet<FilmCategoria> FilmCategorie { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Proiezione>(entity =>
        {
            entity.HasIndex(e => new { e.CinemaId, e.FilmId, e.Data, e.Ora })
                  .IsUnique();
        });

        modelBuilder.Entity<Film>(entity =>
        {
            entity.HasOne(f => f.Regista)
                  .WithMany(r => r.Films)
                  .HasForeignKey(f => f.RegistaId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Proiezione>(entity =>
        {
            entity.HasOne(p => p.Cinema)
                  .WithMany(c => c.Proiezioni)
                  .HasForeignKey(p => p.CinemaId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(p => p.Film)
                  .WithMany(f => f.Proiezioni)
                  .HasForeignKey(p => p.FilmId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<FilmCategoria>(entity =>
        {
            entity.HasKey(fc => new { fc.FilmId, fc.CategoriaId });

            entity.HasOne(fc => fc.Film)
                  .WithMany(f => f.FilmCategorie)
                  .HasForeignKey(fc => fc.FilmId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(fc => fc.Categoria)
                  .WithMany(c => c.FilmCategorie)
                  .HasForeignKey(fc => fc.CategoriaId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasIndex(e => e.Email).IsUnique();
        });

        modelBuilder.Entity<RefreshToken>(entity =>
        {
            entity.HasIndex(e => e.Token).IsUnique();
            entity.HasIndex(e => e.UserId);
            entity.HasIndex(e => new { e.UserId, e.DeviceId });

            entity.HasOne(rt => rt.User)
                  .WithMany(u => u.RefreshTokens)
                  .HasForeignKey(rt => rt.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Prenotazione>(entity =>
        {
            entity.HasOne(p => p.User)
                  .WithMany(u => u.Prenotazioni)
                  .HasForeignKey(p => p.UserId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(p => p.Proiezione)
                  .WithMany()
                  .HasForeignKey(p => p.ProiezioneId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Categoria>(entity =>
        {
            entity.HasIndex(e => e.Nome).IsUnique();
        });
    }
}
