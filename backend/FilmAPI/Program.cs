using DotNetEnv;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Diagnostics.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.IdentityModel.Tokens;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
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

var builder = WebApplication.CreateBuilder(args);
var startupOptions = BackendStartupOptions.Load(builder.Configuration);
var jwtSettings = JwtAuthSettings.LoadFromEnvironment();
const string DefaultCoverPath = "/media/defaults/cover-default.jpg";
var defaultCoverSvg = DefaultCoverSvgBuilder.Build();

builder.Services.AddSingleton(jwtSettings);
builder.Services.AddSingleton(startupOptions);
builder.Services.AddSingleton(new BackendBootstrapState(startupOptions.SkipStartupBootstrap));

var stripePublishableKey = Environment.GetEnvironmentVariable("STRIPE_PUBLISHABLE_API_KEY")
    ?? Environment.GetEnvironmentVariable("STRIPE_PUBLISHABLE_KEY")
    ?? string.Empty;
var stripeSecretKey = Environment.GetEnvironmentVariable("STRIPE_SECRET_API_KEY")
    ?? Environment.GetEnvironmentVariable("STRIPE_API_KEY")
    ?? string.Empty;
var stripeCheckoutEnabled = DatabaseBootstrap.HasConfiguredValue(stripePublishableKey) && DatabaseBootstrap.HasConfiguredValue(stripeSecretKey);

builder.Services.AddSingleton(new FrontendRuntimeConfig(
    stripePublishableKey,
    stripeCheckoutEnabled,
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
builder.Services.AddScoped<ICatalogLifecycleService, CatalogLifecycleService>();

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
builder.Services.AddHostedService<CatalogLifecycleHostedService>();

builder.Services.AddOpenApi();
builder.Services.AddEndpointsApiExplorer();
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new UtcDateTimeJsonConverter());
    options.SerializerOptions.Converters.Add(new NullableUtcDateTimeJsonConverter());
});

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

    static string ResolveClientIp(HttpContext context)
    {
        var forwardedFor = context.Request.Headers["X-Forwarded-For"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(forwardedFor))
        {
            var firstIp = forwardedFor.Split(',')[0].Trim();
            if (!string.IsNullOrWhiteSpace(firstIp))
                return firstIp;
        }

        return context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }

    static string HashEmail(string email)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(email));
        return Convert.ToHexStringLower(bytes);
    }

    options.AddPolicy("LoginRateLimit", context =>
    {
        var ip = ResolveClientIp(context);
        var email = context.Items["RateLimitEmail"] as string;

        string partitionKey;
        int permitLimit;

        if (email is not null)
        {
            partitionKey = $"{ip}|{HashEmail(email)}";
            permitLimit = loginRateLimit;
        }
        else
        {
            partitionKey = $"{ip}|__anon__";
            permitLimit = Math.Min(loginRateLimit, 5);
        }

        return RateLimitPartition.GetSlidingWindowLimiter(partitionKey, _ =>
            new SlidingWindowRateLimiterOptions
            {
                PermitLimit = permitLimit,
                Window = TimeSpan.FromSeconds(loginRateWindow),
                SegmentsPerWindow = 4,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0
            });
    });

    options.AddPolicy("ForgotPasswordRateLimit", context =>
    {
        var ip = ResolveClientIp(context);
        var email = context.Items["RateLimitEmail"] as string;

        string partitionKey;
        int permitLimit;

        if (email is not null)
        {
            partitionKey = $"{ip}|{HashEmail(email)}";
            permitLimit = forgotPwdRateLimit;
        }
        else
        {
            partitionKey = $"{ip}|__anon__";
            permitLimit = Math.Min(forgotPwdRateLimit, 1);
        }

        return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ =>
            new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitLimit,
                Window = TimeSpan.FromSeconds(forgotPwdRateWindow),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0
            });
    });

    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.OnRejected = async (context, cancellationToken) =>
    {
        var retryAfterSeconds = 15;

        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            retryAfterSeconds = (int)Math.Ceiling(retryAfter.TotalSeconds);
        }

        context.HttpContext.Response.Headers.RetryAfter = retryAfterSeconds.ToString();
        context.HttpContext.Response.ContentType = "application/json";

        await context.HttpContext.Response.WriteAsync(
            $"{{\"message\":\"Troppi tentativi. Riprova tra {retryAfterSeconds} secondi.\"}}",
            cancellationToken);
    };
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

app.Use(async (context, next) =>
{
    if (HttpMethods.IsPost(context.Request.Method) &&
        context.Request.HasJsonContentType())
    {
        var path = context.Request.Path.Value;
        if (path is "/api/auth/login" or "/api/auth/forgot-password" or "/api/auth/email-verification/resend")
        {
            context.Request.EnableBuffering();

            using var reader = new StreamReader(context.Request.Body, Encoding.UTF8, leaveOpen: true);
            var body = await reader.ReadToEndAsync();
            context.Request.Body.Position = 0;

            try
            {
                using var doc = JsonDocument.Parse(body);
                if (doc.RootElement.TryGetProperty("email", out var emailProp))
                {
                    var email = emailProp.GetString();
                    if (!string.IsNullOrWhiteSpace(email))
                    {
                        context.Items["RateLimitEmail"] = email.Trim().ToUpperInvariant();
                    }
                }
            }
            catch
            {
            }
        }
    }

    await next();
});

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseStaticFiles();

app.MapMethods(DefaultCoverPath, ["GET", "HEAD"], async context =>
{
    context.Response.ContentType = "image/svg+xml; charset=utf-8";
    context.Response.ContentLength = Encoding.UTF8.GetByteCount(defaultCoverSvg);

    if (HttpMethods.IsHead(context.Request.Method))
    {
        return;
    }

    await context.Response.WriteAsync(defaultCoverSvg);
}).AllowAnonymous();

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
    stripeCheckoutEnabled = config.StripeCheckoutEnabled,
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

await DatabaseBootstrap.BootstrapAsync(app.Services, startupOptions, bootstrapState, bootstrapLogger, CancellationToken.None);

using (var scope = app.Services.CreateScope())
{
    var lifecycleService = scope.ServiceProvider.GetRequiredService<ICatalogLifecycleService>();
    await lifecycleService.PromoteReleasedFilmsAsync();
    await lifecycleService.PublishScheduledShowsAsync();
}

app.Run();
