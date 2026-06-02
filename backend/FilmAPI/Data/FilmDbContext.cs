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
    public DbSet<User> Users { get; set; }
    public DbSet<RefreshToken> RefreshTokens { get; set; }
    public DbSet<Categoria> Categorie { get; set; }
    public DbSet<FilmCategoria> FilmCategorie { get; set; }
    public DbSet<Sala> Sale { get; set; }
    public DbSet<SalaPosto> SalaPosti { get; set; }
    public DbSet<Show> Shows { get; set; }
    public DbSet<ShowSeatPrice> ShowSeatPrices { get; set; }
    public DbSet<ShowPostoStato> ShowPostiStato { get; set; }
    public DbSet<Ordine> Ordini { get; set; }
    public DbSet<Biglietto> Biglietti { get; set; }
    public DbSet<MovimentoCredito> MovimentiCredito { get; set; }
    public DbSet<UserExternalLogin> UserExternalLogins { get; set; }
    public DbSet<AccountActionToken> AccountActionTokens { get; set; }
    public DbSet<ExternalAuthState> ExternalAuthStates { get; set; }
    public DbSet<ExternalAuthExchangeCode> ExternalAuthExchangeCodes { get; set; }
    public DbSet<UserSecurityAuditLog> UserSecurityAuditLogs { get; set; }
    public DbSet<UserCinemaAssignment> UserCinemaAssignments { get; set; }
    public DbSet<ShowCancellation> ShowCancellations { get; set; }
    public DbSet<OrdineRefund> OrdineRefunds { get; set; }
    public DbSet<ManualRefundReview> ManualRefundReviews { get; set; }
    public DbSet<PlatformSettings> PlatformSettings { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Film>(entity =>
        {
            entity.HasOne(f => f.Regista)
                  .WithMany(r => r.Films)
                  .HasForeignKey(f => f.RegistaId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(f => f.TmdbId)
                  .IsUnique()
                  .HasFilter("[TmdbId] IS NOT NULL");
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
            entity.HasIndex(e => e.NormalizedEmail).IsUnique();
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

        modelBuilder.Entity<Categoria>(entity =>
        {
            entity.HasIndex(e => e.Nome).IsUnique();
        });

        modelBuilder.Entity<Sala>(entity =>
        {
            entity.HasIndex(e => new { e.CinemaId, e.NumeroProgressivo })
                  .IsUnique();

            entity.HasOne(s => s.Cinema)
                  .WithMany(c => c.Sale)
                  .HasForeignKey(s => s.CinemaId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SalaPosto>(entity =>
        {
            entity.HasIndex(e => new { e.SalaId, e.Settore, e.Fila, e.Numero })
                  .IsUnique();

            entity.HasOne(sp => sp.Sala)
                  .WithMany(s => s.Posti)
                  .HasForeignKey(sp => sp.SalaId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Show>(entity =>
        {
            entity.Property(s => s.IsPublished)
                  .HasDefaultValue(true);

            entity.HasIndex(e => new { e.CinemaId, e.SalaId, e.StartAtUtc })
                  .IsUnique();

            entity.HasOne(s => s.Cinema)
                  .WithMany()
                  .HasForeignKey(s => s.CinemaId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(s => s.Sala)
                  .WithMany(sa => sa.Shows)
                  .HasForeignKey(s => s.SalaId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(s => s.Film)
                  .WithMany(f => f.Shows)
                  .HasForeignKey(s => s.FilmId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ShowSeatPrice>(entity =>
        {
            entity.HasIndex(e => new { e.ShowId, e.SeatCategory })
                  .IsUnique();

            entity.HasOne(sp => sp.Show)
                  .WithMany(s => s.SeatPrices)
                  .HasForeignKey(sp => sp.ShowId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ShowPostoStato>(entity =>
        {
            entity.HasIndex(e => new { e.ShowId, e.SalaPostoId })
                  .IsUnique();
            entity.HasIndex(e => e.HoldToken);
            entity.HasIndex(e => e.ScadeAtUtc);

            entity.HasOne(sps => sps.Show)
                  .WithMany(s => s.PostiStato)
                  .HasForeignKey(sps => sps.ShowId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(sps => sps.SalaPosto)
                  .WithMany()
                  .HasForeignKey(sps => sps.SalaPostoId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(sps => sps.User)
                  .WithMany()
                  .HasForeignKey(sps => sps.UserId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(sps => sps.Ordine)
                  .WithMany()
                  .HasForeignKey(sps => sps.OrdineId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Ordine>(entity =>
        {
            entity.HasIndex(e => e.CodiceOrdine)
                  .IsUnique();
            entity.HasIndex(e => e.IdempotencyKey)
                  .IsUnique();

            entity.HasOne(o => o.User)
                  .WithMany(u => u.Ordini)
                  .HasForeignKey(o => o.UserId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(o => o.Show)
                  .WithMany(s => s.Ordini)
                  .HasForeignKey(o => o.ShowId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(o => o.Cinema)
                  .WithMany()
                  .HasForeignKey(o => o.CinemaId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(o => o.Sala)
                  .WithMany()
                  .HasForeignKey(o => o.SalaId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(o => o.Film)
                  .WithMany()
                  .HasForeignKey(o => o.FilmId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Biglietto>(entity =>
        {
            entity.HasIndex(e => new { e.ShowId, e.SalaPostoId })
                  .IsUnique();
            entity.HasIndex(e => e.CodiceBiglietto)
                  .IsUnique();

            entity.HasOne(b => b.Ordine)
                  .WithMany(o => o.Biglietti)
                  .HasForeignKey(b => b.OrdineId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(b => b.Show)
                  .WithMany(s => s.Biglietti)
                  .HasForeignKey(b => b.ShowId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(b => b.SalaPosto)
                  .WithMany()
                  .HasForeignKey(b => b.SalaPostoId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(b => b.User)
                  .WithMany(u => u.Biglietti)
                  .HasForeignKey(b => b.UserId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(b => b.ValidatoDaUser)
                  .WithMany()
                  .HasForeignKey(b => b.ValidatoDaUserId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(b => b.ValidatoCinema)
                  .WithMany()
                  .HasForeignKey(b => b.ValidatoCinemaId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<MovimentoCredito>(entity =>
        {
            entity.HasOne(mc => mc.User)
                  .WithMany()
                  .HasForeignKey(mc => mc.UserId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(mc => mc.OperatoreUser)
                  .WithMany()
                  .HasForeignKey(mc => mc.OperatoreUserId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(mc => mc.Cinema)
                  .WithMany()
                  .HasForeignKey(mc => mc.CinemaId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(mc => mc.Ordine)
                  .WithMany()
                  .HasForeignKey(mc => mc.OrdineId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<UserExternalLogin>(entity =>
        {
            entity.HasIndex(e => new { e.Provider, e.ProviderUserId }).IsUnique();
            entity.HasIndex(e => new { e.UserId, e.Provider });
            entity.HasIndex(e => e.EmailAtLogin);

            entity.HasOne(el => el.User)
                  .WithMany(u => u.ExternalLogins)
                  .HasForeignKey(el => el.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AccountActionToken>(entity =>
        {
            entity.HasIndex(e => e.TokenHash).IsUnique();
            entity.HasIndex(e => new { e.UserId, e.Purpose, e.ExpiresAtUtc });

            entity.HasOne(t => t.User)
                  .WithMany(u => u.AccountActionTokens)
                  .HasForeignKey(t => t.UserId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(t => t.CreatedByUser)
                  .WithMany()
                  .HasForeignKey(t => t.CreatedByUserId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExternalAuthState>(entity =>
        {
            entity.HasIndex(e => e.StateHash).IsUnique();
        });

        modelBuilder.Entity<ExternalAuthExchangeCode>(entity =>
        {
            entity.HasIndex(e => e.CodeHash).IsUnique();

            entity.HasOne(ec => ec.User)
                  .WithMany()
                  .HasForeignKey(ec => ec.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<UserSecurityAuditLog>(entity =>
        {
            entity.HasIndex(e => new { e.UserId, e.CreatedAtUtc });
            entity.HasIndex(e => new { e.ActorUserId, e.CreatedAtUtc });
            entity.HasIndex(e => new { e.EventType, e.CreatedAtUtc });

            entity.HasOne(al => al.User)
                  .WithMany(u => u.SecurityAuditLogs)
                  .HasForeignKey(al => al.UserId)
                  .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(al => al.ActorUser)
                  .WithMany()
                  .HasForeignKey(al => al.ActorUserId)
                  .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasOne(u => u.CinemaPreferito)
                  .WithMany()
                  .HasForeignKey(u => u.CinemaPreferitoId)
                  .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<UserCinemaAssignment>(entity =>
        {
            entity.HasIndex(e => new { e.UserId, e.CinemaId }).IsUnique();
            entity.HasIndex(e => new { e.UserId, e.IsActive });
            entity.HasIndex(e => new { e.CinemaId, e.IsActive });
            entity.HasIndex(e => e.CreatedByUserId);
            entity.HasIndex(e => e.UpdatedByUserId);
            entity.HasIndex(e => e.RevokedByUserId);

            entity.HasOne(a => a.User)
                  .WithMany(u => u.CinemaAssignments)
                  .HasForeignKey(a => a.UserId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(a => a.Cinema)
                  .WithMany()
                  .HasForeignKey(a => a.CinemaId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(a => a.CreatedByUser)
                  .WithMany()
                  .HasForeignKey(a => a.CreatedByUserId)
                  .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(a => a.UpdatedByUser)
                  .WithMany()
                  .HasForeignKey(a => a.UpdatedByUserId)
                  .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(a => a.RevokedByUser)
                  .WithMany()
                  .HasForeignKey(a => a.RevokedByUserId)
                  .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<ShowCancellation>(entity =>
        {
            entity.HasIndex(sc => sc.ShowId).IsUnique();

            entity.HasOne(sc => sc.Show)
                  .WithMany()
                  .HasForeignKey(sc => sc.ShowId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(sc => sc.CancelledByUser)
                  .WithMany()
                  .HasForeignKey(sc => sc.CancelledByUserId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(sc => sc.CancelledAtUtc);
            entity.HasIndex(sc => sc.CancelledByUserId);
        });

        modelBuilder.Entity<OrdineRefund>(entity =>
        {
            entity.HasIndex(o_r => o_r.OrdineId).IsUnique();

            entity.HasOne(o_r => o_r.ShowCancellation)
                  .WithMany(sc => sc.Refunds)
                  .HasForeignKey(o_r => o_r.ShowCancellationId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(o_r => o_r.Ordine)
                  .WithMany()
                  .HasForeignKey(o_r => o_r.OrdineId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(o_r => o_r.User)
                  .WithMany()
                  .HasForeignKey(o_r => o_r.UserId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(o_r => o_r.CreatedByUser)
                  .WithMany()
                  .HasForeignKey(o_r => o_r.CreatedByUserId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(o_r => o_r.CreditRefundMovement)
                  .WithMany()
                  .HasForeignKey(o_r => o_r.CreditRefundMovementId)
                  .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(o_r => new { o_r.ShowCancellationId, o_r.Status });
            entity.HasIndex(o_r => new { o_r.UserId, o_r.CreatedAtUtc });
            entity.HasIndex(o_r => o_r.StripeRefundId);
        });

        modelBuilder.Entity<ManualRefundReview>(entity =>
        {
            entity.HasIndex(mr => new { mr.ShowCancellationId, mr.OrdineId }).IsUnique();

            entity.HasOne(mr => mr.ShowCancellation)
                  .WithMany(sc => sc.ManualReviews)
                  .HasForeignKey(mr => mr.ShowCancellationId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(mr => mr.Ordine)
                  .WithMany()
                  .HasForeignKey(mr => mr.OrdineId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(mr => mr.User)
                  .WithMany()
                  .HasForeignKey(mr => mr.UserId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(mr => mr.CreatedByUser)
                  .WithMany()
                  .HasForeignKey(mr => mr.CreatedByUserId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(mr => mr.ReviewedByUser)
                  .WithMany()
                  .HasForeignKey(mr => mr.ReviewedByUserId)
                  .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(mr => mr.ReviewedByOperator)
                  .WithMany()
                  .HasForeignKey(mr => mr.ReviewedByOperatorId)
                  .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(mr => new { mr.Status, mr.CreatedAtUtc });
            entity.HasIndex(mr => new { mr.ReasonCode, mr.CreatedAtUtc });
        });
    }
}
