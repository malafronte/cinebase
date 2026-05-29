using DotNetEnv;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Diagnostics.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using System.Threading.RateLimiting;
using FilmAPI.Data;
using FilmAPI.Endpoints;
using FilmAPI.Services;
using Microsoft.Extensions.Configuration;

QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

var envCandidates = new[]
{
    Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".env")),
    Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "backend", ".env")),
    Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), ".env"))
};

var backendEnvPath = envCandidates.FirstOrDefault(File.Exists);
if (!string.IsNullOrWhiteSpace(backendEnvPath))
{
    Env.Load(backendEnvPath);
}

var builder = WebApplication.CreateBuilder(args);
var startupOptions = BackendStartupOptions.Load(builder.Configuration);
var jwtSettings = JwtAuthSettings.LoadFromEnvironment();

builder.Services.AddSingleton(jwtSettings);
builder.Services.AddSingleton(startupOptions);
builder.Services.AddSingleton(new BackendBootstrapState(startupOptions.SkipStartupBootstrap));

builder.Services.AddSingleton(new FrontendRuntimeConfig(
    Environment.GetEnvironmentVariable("STRIPE_PUBLISHABLE_API_KEY")
    ?? Environment.GetEnvironmentVariable("STRIPE_PUBLISHABLE_KEY")
    ?? string.Empty,
    Environment.GetEnvironmentVariable("PRIVACY_POLICY_VERSION") ?? "2026-05-10-draft-01",
    Environment.GetEnvironmentVariable("TERMS_CONDITIONS_VERSION") ?? "2026-05-10-draft-01",
    Environment.GetEnvironmentVariable("COOKIE_POLICY_VERSION") ?? "2026-05-10-draft-01",
    (Environment.GetEnvironmentVariable("LEGAL_DPO_ENABLED") ?? "false")
        .Equals("true", StringComparison.OrdinalIgnoreCase)
));

var dbHost = Environment.GetEnvironmentVariable("DB_HOST") ?? "localhost";
var dbPort = Environment.GetEnvironmentVariable("DB_PORT") ?? "3306";
var dbName = Environment.GetEnvironmentVariable("DB_NAME") ?? "film-api-db";
var dbUser = Environment.GetEnvironmentVariable("DB_USER") ?? "root";
var dbPassword = Environment.GetEnvironmentVariable("DB_PASSWORD") ?? "root";
var dbUseAutoDetect = (Environment.GetEnvironmentVariable("DB_USE_AUTODETECT") ?? "true")
    .Equals("true", StringComparison.OrdinalIgnoreCase);
var dbServerVersion = Environment.GetEnvironmentVariable("DB_SERVER_VERSION") ?? "10.11.0-mariadb";

var connectionString = $"Server={dbHost};Port={dbPort};Database={dbName};User Id={dbUser};Password={dbPassword};";
var serverVersion = dbUseAutoDetect
    ? ServerVersion.AutoDetect(connectionString)
    : ServerVersion.Parse(dbServerVersion);

builder.Services.AddDbContext<FilmDbContext>(dbContextOptions =>
{
    var resolvedServerVersion = dbUseAutoDetect
        ? ServerVersion.AutoDetect(connectionString)
        : serverVersion;

    dbContextOptions.UseMySql(connectionString, resolvedServerVersion);

    if (builder.Environment.IsDevelopment())
    {
        dbContextOptions
            .LogTo(Console.WriteLine, LogLevel.Information)
            .EnableSensitiveDataLogging()
            .EnableDetailedErrors();
    }
});

builder.Services.AddScoped<IRegistaService, RegistaService>();
builder.Services.AddScoped<IFilmService, FilmService>();
builder.Services.AddScoped<ICinemaService, CinemaService>();
builder.Services.AddScoped<IMediaService, MediaService>();
builder.Services.AddScoped<ICategoriaService, CategoriaService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IProfiloService, ProfiloService>();
builder.Services.AddScoped<IUserAdminService, UserAdminService>();
builder.Services.AddScoped<IProgrammazioneService, ProgrammazioneService>();
builder.Services.AddScoped<ISalaService, SalaService>();
builder.Services.AddScoped<IShowService, ShowService>();
builder.Services.AddScoped<ISeatHoldService, SeatHoldService>();
builder.Services.AddScoped<ICheckoutService, CheckoutService>();
builder.Services.AddScoped<ICreditoService, CreditoService>();
builder.Services.AddScoped<IBigliettoService, BigliettoService>();
builder.Services.AddScoped<IPdfService, PdfService>();
builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddScoped<IValidazioneBigliettoService, ValidazioneBigliettoService>();
builder.Services.AddScoped<IStripePaymentGateway, StripePaymentGateway>();
builder.Services.AddScoped<IPagamentoService, PagamentoService>();
builder.Services.AddScoped<IAccountTokenService, AccountTokenService>();
builder.Services.AddScoped<IAccountEmailService, AccountEmailService>();
builder.Services.AddScoped<IUserSecurityAuditService, UserSecurityAuditService>();
builder.Services.AddScoped<IExternalAuthService, ExternalAuthService>();
builder.Services.AddScoped<IAccountDeletionService, AccountDeletionService>();
builder.Services.AddScoped<ICinemaAccessService, CinemaAccessService>();
builder.Services.AddScoped<IShowCancellationService, ShowCancellationService>();
builder.Services.AddScoped<IPlatformSettingsService, PlatformSettingsService>();
builder.Services.AddScoped<IDashboardStatsService, DashboardStatsService>();

var tmdbToken = Environment.GetEnvironmentVariable("TMDB_BEARER_TOKEN");
var tmdbAvailable = !string.IsNullOrWhiteSpace(tmdbToken);
builder.Services.AddSingleton(_ => new TmdbClient(new HttpClient(), tmdbToken ?? string.Empty));
builder.Services.AddScoped<ITmdbImportService, TmdbImportService>();
builder.Services.AddSingleton(new TmdbAvailability(tmdbAvailable));
builder.Services.AddScoped<IExternalAuthProvider, GoogleExternalAuthProvider>();
builder.Services.AddScoped<IExternalAuthProvider, MicrosoftExternalAuthProvider>();
builder.Services.AddHttpClient<GoogleExternalAuthProvider>();
builder.Services.AddHttpClient<MicrosoftExternalAuthProvider>();
builder.Services.AddHostedService<RefreshTokenCleanupService>();
builder.Services.AddHostedService<ExpiredHoldCleanupService>();

builder.Services.AddOpenApi();
builder.Services.AddEndpointsApiExplorer();

var allowedCorsOrigins = FrontendEnvironment.GetAllowedCorsOrigins();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowCineBaseFrontend", policy =>
    {
        policy.WithOrigins(allowedCorsOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials()
              .WithExposedHeaders("Authorization");
    });
});

builder.Services.AddRateLimiter(options =>
{
    var loginRateLimit = int.Parse(Environment.GetEnvironmentVariable("LOGIN_RATE_LIMIT_PERMITS") ?? "10");
    var loginRateWindow = int.Parse(Environment.GetEnvironmentVariable("LOGIN_RATE_LIMIT_WINDOW_SECONDS") ?? "60");
    var forgotPwdRateLimit = int.Parse(Environment.GetEnvironmentVariable("FORGOT_PASSWORD_RATE_LIMIT_PERMITS") ?? "3");
    var forgotPwdRateWindow = int.Parse(Environment.GetEnvironmentVariable("FORGOT_PASSWORD_RATE_LIMIT_WINDOW_SECONDS") ?? "300");

    options.AddPolicy("LoginRateLimit", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "anon",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = loginRateLimit,
                Window = TimeSpan.FromSeconds(loginRateWindow)
            }));

    options.AddPolicy("ForgotPasswordRateLimit", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "anon",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = forgotPwdRateLimit,
                Window = TimeSpan.FromSeconds(forgotPwdRateWindow)
            }));
});

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", policy =>
        policy.RequireAssertion(context =>
            context.User.HasClaim(c => (c.Type == "role" || c.Type == System.Security.Claims.ClaimTypes.Role) && c.Value == "Admin")));
    options.AddPolicy("PowerUserOrAdmin", policy =>
        policy.RequireAssertion(context =>
            context.User.HasClaim(c => (c.Type == "role" || c.Type == System.Security.Claims.ClaimTypes.Role) && (c.Value == "PowerUser" || c.Value == "Admin"))));
    options.AddPolicy("CinemaStaffOrPowerUserOrAdmin", policy =>
        policy.RequireAssertion(context =>
            context.User.HasClaim(c => (c.Type == "role" || c.Type == System.Security.Claims.ClaimTypes.Role) && (c.Value == "CinemaStaff" || c.Value == "PowerUser" || c.Value == "Admin"))));
    options.AddPolicy("GlobalBackoffice", policy =>
        policy.RequireAssertion(context =>
            context.User.HasClaim(c => (c.Type == "role" || c.Type == System.Security.Claims.ClaimTypes.Role) && (c.Value == "PowerUser" || c.Value == "Admin"))));
    options.AddPolicy("Authenticated", policy =>
        policy.RequireAuthenticatedUser());
});

builder.Services.AddOpenApiDocument(config =>
{
    config.DocumentName = "FilmAPI";
    config.Title = "FilmAPI v1";
    config.Version = "v1";
});

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = jwtSettings.Issuer,
        ValidAudience = jwtSettings.Audience,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.Secret)),
        ClockSkew = TimeSpan.Zero,
        RoleClaimType = "role"
    };
    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = context =>
        {
            var identity = context.Principal?.Identity as System.Security.Claims.ClaimsIdentity;
            if (identity != null)
            {
                var roleClaim = identity.FindFirst("role");
                if (roleClaim != null)
                {
                    identity.AddClaim(new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Role, roleClaim.Value));
                }
            }
            return System.Threading.Tasks.Task.CompletedTask;
        }
    };
});

var app = builder.Build();

app.UseCors("AllowCineBaseFrontend");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseStaticFiles();

if (app.Environment.IsDevelopment())
{
    app.UseOpenApi();
    app.UseSwaggerUi(config =>
    {
        config.DocumentTitle = "FilmAPI v1";
        config.Path = "/swagger";
        config.DocumentPath = "/swagger/{documentName}/swagger.json";
        config.DocExpansion = "list";
    });
}

// === FASE 2: canonical API namespace /api ===
var api = app.MapGroup("/api");

api.MapGet("/health/live", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
api.MapGet("/health/ready", async (BackendBootstrapState bootstrapState, FilmDbContext dbContext, CancellationToken cancellationToken) =>
{
    if (!bootstrapState.IsReady)
    {
        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    }

    try
    {
        if (!await dbContext.Database.CanConnectAsync(cancellationToken))
        {
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        return Results.Ok(new { status = "ok" });
    }
    catch
    {
        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    }
}).AllowAnonymous();

api.MapRegistiEndpoints();
api.MapFilmsEndpoints();
api.MapCinemasEndpoints();
api.MapMediaEndpoints();
api.MapCategorieEndpoints();
api.MapAuthEndpoints();
api.MapProfiloEndpoints();
api.MapAdminUtentiEndpoints();
api.MapProgrammazioneEndpoints();
api.MapSaleEndpoints();
api.MapShowsEndpoints();
api.MapCheckoutEndpoints();
api.MapCreditoEndpoints();
api.MapValidazioneBigliettiEndpoints();
api.MapShowCancellationEndpoints();
api.MapAdminSettingsEndpoints();
api.MapDashboardStatsEndpoints();
api.MapTmdbEndpoints();

// Frontend runtime config — under /api namespace
api.MapGet("/config/frontend", (FrontendRuntimeConfig config) => Results.Ok(new
{
    stripePublishableKey = config.StripePublishableKey,
    legal = new
    {
        privacyPolicyVersion = config.PrivacyPolicyVersion,
        termsConditionsVersion = config.TermsConditionsVersion,
        cookiePolicyVersion = config.CookiePolicyVersion,
        dpoEnabled = config.LegalDpoEnabled
    }
})).AllowAnonymous();

// External OIDC callbacks stay reachable at root because providers redirect directly to them.
app.MapExternalAuthCallbackEndpoints();

// Stripe webhook — always at root (external callback, not an API endpoint)
app.MapPagamentoEndpoints();

var bootstrapLogger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("FilmAPI.StartupBootstrap");
var bootstrapState = app.Services.GetRequiredService<BackendBootstrapState>();

await BootstrapDatabaseAsync(app.Services, startupOptions, bootstrapState, bootstrapLogger, CancellationToken.None);

app.Run();

static async Task BootstrapDatabaseAsync(
    IServiceProvider services,
    BackendStartupOptions startupOptions,
    BackendBootstrapState bootstrapState,
    ILogger logger,
    CancellationToken cancellationToken)
{
    if (startupOptions.SkipStartupBootstrap)
    {
        logger.LogInformation("Bootstrap backend saltato da APP_SKIP_STARTUP_BOOTSTRAP.");
        bootstrapState.MarkReady();
        return;
    }

    for (var attempt = 1; attempt <= startupOptions.MaxRetries; attempt++)
    {
        try
        {
            using var scope = services.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<FilmDbContext>();

            if (IsSqliteProvider(dbContext))
            {
                await dbContext.Database.EnsureCreatedAsync(cancellationToken);
            }
            else
            {
                await dbContext.Database.MigrateAsync(cancellationToken);
            }

            var seeder = new DataSeeder(dbContext);
            await seeder.SeedAsync();

            bootstrapState.MarkReady();
            logger.LogInformation("Bootstrap backend completato: migrazioni e seed iniziale eseguiti.");
            return;
        }
        catch (Exception ex) when (attempt < startupOptions.MaxRetries)
        {
            logger.LogWarning(
                ex,
                "Bootstrap backend fallito al tentativo {Attempt}/{MaxRetries}. Nuovo tentativo tra {DelaySeconds} secondi.",
                attempt,
                startupOptions.MaxRetries,
                startupOptions.RetryDelay.TotalSeconds);

            await Task.Delay(startupOptions.RetryDelay, cancellationToken);
        }
    }

    using (var scope = services.CreateScope())
    {
        var dbContext = scope.ServiceProvider.GetRequiredService<FilmDbContext>();

        if (IsSqliteProvider(dbContext))
        {
            await dbContext.Database.EnsureCreatedAsync(cancellationToken);
        }
        else
        {
            await dbContext.Database.MigrateAsync(cancellationToken);
        }

        var seeder = new DataSeeder(dbContext);
        await seeder.SeedAsync();
    }

    bootstrapState.MarkReady();
}

static bool IsSqliteProvider(FilmDbContext dbContext)
{
    return string.Equals(
        dbContext.Database.ProviderName,
        "Microsoft.EntityFrameworkCore.Sqlite",
        StringComparison.OrdinalIgnoreCase);
}

public partial class Program;

public sealed record FrontendRuntimeConfig(
    string StripePublishableKey,
    string PrivacyPolicyVersion,
    string TermsConditionsVersion,
    string CookiePolicyVersion,
    bool LegalDpoEnabled
);

internal sealed class BackendBootstrapState
{
    private int _isReady;

    public BackendBootstrapState(bool initiallyReady)
    {
        if (initiallyReady)
        {
            _isReady = 1;
        }
    }

    public bool IsReady => System.Threading.Volatile.Read(ref _isReady) == 1;

    public void MarkReady()
    {
        System.Threading.Interlocked.Exchange(ref _isReady, 1);
    }
}

internal sealed record BackendStartupOptions(int MaxRetries, TimeSpan RetryDelay, bool SkipStartupBootstrap)
{
    public static BackendStartupOptions Load(IConfiguration configuration)
    {
        return new BackendStartupOptions(
            ParsePositiveInt(configuration["DB_STARTUP_MAX_RETRIES"], 10),
            TimeSpan.FromSeconds(ParsePositiveInt(configuration["DB_STARTUP_RETRY_DELAY_SECONDS"], 3)),
            ParseBoolean(configuration["APP_SKIP_STARTUP_BOOTSTRAP"], defaultValue: false));
    }

    private static int ParsePositiveInt(string? rawValue, int fallback)
    {
        return int.TryParse(rawValue, out var parsed) && parsed > 0
            ? parsed
            : fallback;
    }

    private static bool ParseBoolean(string? rawValue, bool defaultValue)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return defaultValue;
        }

        return rawValue.Trim().Equals("true", StringComparison.OrdinalIgnoreCase);
    }
}
