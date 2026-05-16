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
else
{
    Env.Load();
}

var builder = WebApplication.CreateBuilder(args);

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

builder.Services.AddDbContext<FilmDbContext>(
    dbContextOptions => dbContextOptions
        .UseMySql(connectionString, serverVersion)
        .LogTo(Console.WriteLine, LogLevel.Information)
        .EnableSensitiveDataLogging()
        .EnableDetailedErrors()
);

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
builder.Services.AddScoped<IExternalAuthProvider, GoogleExternalAuthProvider>();
builder.Services.AddScoped<IExternalAuthProvider, MicrosoftExternalAuthProvider>();
builder.Services.AddHttpClient<GoogleExternalAuthProvider>();
builder.Services.AddHttpClient<MicrosoftExternalAuthProvider>();
builder.Services.AddHostedService<RefreshTokenCleanupService>();
builder.Services.AddHostedService<ExpiredHoldCleanupService>();

builder.Services.AddOpenApi();
builder.Services.AddEndpointsApiExplorer();

var allowedFrontendOrigins = GetAllowedFrontendOrigins();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowCineBaseFrontend", policy =>
    {
        policy.WithOrigins(allowedFrontendOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod()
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

var jwtSecret = Environment.GetEnvironmentVariable("JWT_SECRET") ?? "SuperSecretKeyForCineBaseJWTAuth2026!";
var jwtIssuer = Environment.GetEnvironmentVariable("JWT_ISSUER") ?? "CineBaseAPI";
var jwtAudience = Environment.GetEnvironmentVariable("JWT_AUDIENCE") ?? "CineBaseWeb";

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
        ValidIssuer = jwtIssuer,
        ValidAudience = jwtAudience,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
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

// === Legacy root aliases (deprecated, will be removed in a later iteration) ===
app.MapRegistiEndpoints();
app.MapFilmsEndpoints();
app.MapCinemasEndpoints();
app.MapMediaEndpoints();
app.MapCategorieEndpoints();
app.MapAuthEndpoints();
app.MapProfiloEndpoints();
app.MapAdminUtentiEndpoints();
app.MapProgrammazioneEndpoints();
app.MapSaleEndpoints();
app.MapShowsEndpoints();
app.MapCheckoutEndpoints();
app.MapCreditoEndpoints();
app.MapValidazioneBigliettiEndpoints();
app.MapShowCancellationEndpoints();

// Legacy /config/frontend at root (deprecated)
app.MapGet("/config/frontend", (FrontendRuntimeConfig config) => Results.Ok(new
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

// Stripe webhook — always at root (external callback, not an API endpoint)
app.MapPagamentoEndpoints();

using (var scope = app.Services.CreateScope())
{
    var seeder = new DataSeeder(scope.ServiceProvider.GetRequiredService<FilmDbContext>());
    await seeder.SeedAsync();
}

app.Run();

static string[] GetAllowedFrontendOrigins()
{
    var origins = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "http://localhost:5001",
        "http://127.0.0.1:5001"
    };

    AddOriginFromUrl(Environment.GetEnvironmentVariable("FRONTEND_BASE_URL"), origins);
    AddOriginsFromList(Environment.GetEnvironmentVariable("FRONTEND_ALLOWED_ORIGINS"), origins);

    return origins.ToArray();
}

static void AddOriginsFromList(string? rawOrigins, HashSet<string> origins)
{
    if (string.IsNullOrWhiteSpace(rawOrigins))
    {
        return;
    }

    foreach (var item in rawOrigins.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
    {
        AddOriginFromUrl(item, origins);
    }
}

static void AddOriginFromUrl(string? rawUrl, HashSet<string> origins)
{
    if (string.IsNullOrWhiteSpace(rawUrl))
    {
        return;
    }

    if (!Uri.TryCreate(rawUrl, UriKind.Absolute, out var uri))
    {
        return;
    }

    if (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
        && !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
    {
        return;
    }

    origins.Add(uri.GetLeftPart(UriPartial.Authority));
}

public partial class Program;

public sealed record FrontendRuntimeConfig(
    string StripePublishableKey,
    string PrivacyPolicyVersion,
    string TermsConditionsVersion,
    string CookiePolicyVersion,
    bool LegalDpoEnabled
);
