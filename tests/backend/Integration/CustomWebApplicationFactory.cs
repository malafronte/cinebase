using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Net;
using FilmAPI.Data;
using FilmAPI.DTO;
using FilmAPI.Model;
using FilmAPI.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FilmAPI.Tests.Integration;

public class CustomWebApplicationFactory : WebApplicationFactory<FilmDbContext>, IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly FakeStripePaymentGateway _stripeGateway = new();
    private readonly FakeEmailService _emailService = new();
    private readonly FakeAccountEmailService _accountEmailService = new();
    private readonly FakeExternalAuthProvider _googleExternalAuth = new(ExternalLoginProvider.Google);
    private readonly FakeExternalAuthProvider _microsoftExternalAuth = new(ExternalLoginProvider.Microsoft);

    public CustomWebApplicationFactory()
    {
        Environment.SetEnvironmentVariable("APP_SKIP_STARTUP_BOOTSTRAP", "true");
        Environment.SetEnvironmentVariable("DB_USE_AUTODETECT", "false");
        Environment.SetEnvironmentVariable("DB_SERVER_VERSION", "10.11.0-mariadb");
        Environment.SetEnvironmentVariable("AUTH_EXTERNAL_STATE_TTL_MINUTES", "10");
        Environment.SetEnvironmentVariable("AUTH_EXTERNAL_EXCHANGE_TTL_MINUTES", "2");
        Environment.SetEnvironmentVariable("JWT_SECRET", "UnitTestJwtSecretKey_For_CineBase_2026_Minimum32Bytes!");
        Environment.SetEnvironmentVariable("JWT_ISSUER", "CineBaseAPI.Tests");
        Environment.SetEnvironmentVariable("JWT_AUDIENCE", "CineBaseWeb.Tests");
        Environment.SetEnvironmentVariable("FRONTEND_PUBLIC_BASE_URL", "http://localhost:5001");
        Environment.SetEnvironmentVariable("CORS_ALLOWED_ORIGINS", "http://localhost:5001,http://127.0.0.1:5001");
        Environment.SetEnvironmentVariable("GOOGLE_OAUTH_CLIENT_ID", "fake-google-client-id");
        Environment.SetEnvironmentVariable("GOOGLE_OAUTH_CLIENT_SECRET", "fake-google-client-secret");
        Environment.SetEnvironmentVariable("MICROSOFT_OAUTH_CLIENT_ID", "fake-ms-client-id");
        Environment.SetEnvironmentVariable("MICROSOFT_OAUTH_CLIENT_SECRET", "fake-ms-client-secret");
        Environment.SetEnvironmentVariable("TMDB_BEARER_TOKEN", "fake-tmdb-test-token");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseWebRoot("wwwroot");

        builder.ConfigureAppConfiguration((context, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["LOGIN_RATE_LIMIT_PERMITS"] = "10000",
                ["LOGIN_RATE_LIMIT_WINDOW_SECONDS"] = "1",
                ["FORGOT_PASSWORD_RATE_LIMIT_PERMITS"] = "10000",
                ["FORGOT_PASSWORD_RATE_LIMIT_WINDOW_SECONDS"] = "1",
            });
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IDbContextOptionsConfiguration<FilmDbContext>>();
            services.RemoveAll<DbContextOptions<FilmDbContext>>();
            services.RemoveAll<FilmDbContext>();
            services.RemoveAll<IStripePaymentGateway>();
            services.RemoveAll<IEmailService>();
            services.RemoveAll<IAccountEmailService>();

            services.RemoveAll<IExternalAuthProvider>();
            services.RemoveAll<GoogleExternalAuthProvider>();
            services.RemoveAll<MicrosoftExternalAuthProvider>();
            services.RemoveAll<ITmdbImportService>();

            services.AddDbContext<FilmDbContext>(options =>
            options.UseSqlite(_connection));
            services.AddSingleton<IStripePaymentGateway>(_stripeGateway);
            services.AddSingleton<IEmailService>(_emailService);
            services.AddSingleton<IAccountEmailService>(_accountEmailService);
            services.AddSingleton<IExternalAuthProvider>(_googleExternalAuth);
            services.AddSingleton<IExternalAuthProvider>(_microsoftExternalAuth);
            services.AddScoped<ITmdbImportService>(sp => new FakeTmdbImportService(sp));

            services.RemoveAll<IConfigureOptions<AuthenticationOptions>>();

            services.AddAuthentication("Test")
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>("Test", options => { });

            using var scope = services.BuildServiceProvider().CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<FilmDbContext>();
            db.Database.EnsureCreated();
        });
    }

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
    }

    public new async Task DisposeAsync()
    {
        await _connection.DisposeAsync();
    }

    public async Task ResetDatabaseAsync(Func<FilmDbContext, Task>? seed = null)
    {
        _stripeGateway.Reset();
        _emailService.Reset();
        _accountEmailService.Reset();
        _googleExternalAuth.Reset();
        _microsoftExternalAuth.Reset();

        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmDbContext>();
        await db.Database.EnsureDeletedAsync();
        await db.Database.EnsureCreatedAsync();

        if (seed is not null)
        {
            await seed(db);
            await db.SaveChangesAsync();
        }
    }

    public HttpClient CreateAdminClient(int userId = 1)
    {
        var client = CreateCanonicalApiClient();
        client.DefaultRequestHeaders.Add("X-Test-Role", "Admin");
        client.DefaultRequestHeaders.Add("X-Test-UserId", userId.ToString());
        return client;
    }

    public HttpClient CreatePowerUserClient(int userId = 1)
    {
        var client = CreateCanonicalApiClient();
        client.DefaultRequestHeaders.Add("X-Test-Role", "PowerUser");
        client.DefaultRequestHeaders.Add("X-Test-UserId", userId.ToString());
        return client;
    }

    public HttpClient CreateCinemaStaffClient(int userId = 1)
    {
        var client = CreateCanonicalApiClient();
        client.DefaultRequestHeaders.Add("X-Test-Role", "CinemaStaff");
        client.DefaultRequestHeaders.Add("X-Test-UserId", userId.ToString());
        return client;
    }

    public HttpClient CreateUserClient(int userId = 1)
    {
        var client = CreateCanonicalApiClient();
        client.DefaultRequestHeaders.Add("X-Test-Role", "User");
        client.DefaultRequestHeaders.Add("X-Test-UserId", userId.ToString());
        return client;
    }

    public HttpClient CreateAnonymousClient()
    {
        return CreateCanonicalApiClient();
    }

    public HttpClient CreateAuthenticatedClient(string role, int userId = 1, string email = "test@test.com", string nome = "Test")
    {
        var client = CreateCanonicalApiClient();
        client.DefaultRequestHeaders.Add("X-Test-Role", role);
        client.DefaultRequestHeaders.Add("X-Test-UserId", userId.ToString());
        client.DefaultRequestHeaders.Add("X-Test-Email", email);
        client.DefaultRequestHeaders.Add("X-Test-Nome", nome);
        return client;
    }

    private HttpClient CreateCanonicalApiClient()
    {
        return CreateDefaultClient(new CanonicalApiPathPrefixHandler(), new CookieContainerHandler());
    }

    public FakeStripePaymentGateway StripeGateway => _stripeGateway;
    public FakeEmailService EmailService => _emailService;
    public FakeAccountEmailService AccountEmailService => _accountEmailService;
    public FakeExternalAuthProvider GoogleExternalAuth => _googleExternalAuth;
    public FakeExternalAuthProvider MicrosoftExternalAuth => _microsoftExternalAuth;
}

public class TestAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public TestAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : base(options, logger, encoder)
    {
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.ContainsKey("X-Test-Role"))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var role = Request.Headers["X-Test-Role"].ToString();
        var userId = Request.Headers["X-Test-UserId"].FirstOrDefault() ?? "1";
        var email = Request.Headers["X-Test-Email"].FirstOrDefault() ?? "test@test.com";
        var nome = Request.Headers["X-Test-Nome"].FirstOrDefault() ?? "Test";

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId),
            new Claim(ClaimTypes.Email, email),
            new Claim(ClaimTypes.Role, role),
            new Claim("sub", userId),
            new Claim("nome", nome)
        };
        var identity = new ClaimsIdentity(claims, "Test");
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, "Test");

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}

internal sealed class CanonicalApiPathPrefixHandler : DelegatingHandler
{
    private static readonly string[] CanonicalApiRoots =
    [
        "/auth",
        "/films",
        "/cinemas",
        "/shows",
        "/checkout",
        "/profilo",
        "/registi",
        "/categorie",
        "/sale",
        "/programmazione",
        "/my-cinemas",
        "/admin",
        "/staff",
        "/credito",
        "/show-cancellations",
        "/media/covers",
        "/config/frontend",
        "/tmdb"
    ];

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.RequestUri is not null && ShouldPrefix(request.RequestUri.AbsolutePath))
        {
            var builder = new UriBuilder(request.RequestUri)
            {
                Path = "/api" + request.RequestUri.AbsolutePath
            };

            request.RequestUri = builder.Uri;
        }

        return base.SendAsync(request, cancellationToken);
    }

    private static bool ShouldPrefix(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        if (path.StartsWith("/api", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (string.Equals(path, "/payments/stripe/webhook", StringComparison.OrdinalIgnoreCase)
            || string.Equals(path, "/auth/external/google/callback", StringComparison.OrdinalIgnoreCase)
            || string.Equals(path, "/auth/external/microsoft/callback", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        foreach (var root in CanonicalApiRoots)
        {
            if (string.Equals(path, root, StringComparison.OrdinalIgnoreCase)
                || path.StartsWith(root + "/", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}

internal sealed class CookieContainerHandler : DelegatingHandler
{
    private readonly CookieContainer _cookies = new();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.RequestUri is not null)
        {
            var cookieHeader = _cookies.GetCookieHeader(request.RequestUri);
            if (!string.IsNullOrWhiteSpace(cookieHeader))
            {
                request.Headers.Remove("Cookie");
                request.Headers.TryAddWithoutValidation("Cookie", cookieHeader);
            }
        }

        var response = await base.SendAsync(request, cancellationToken);

        if (request.RequestUri is not null && response.Headers.TryGetValues("Set-Cookie", out var setCookieValues))
        {
            foreach (var setCookie in setCookieValues)
            {
                _cookies.SetCookies(request.RequestUri, setCookie);
            }
        }

        return response;
    }
}

public sealed class FakeStripePaymentGateway : IStripePaymentGateway
{
    private readonly object _lock = new();
    private readonly Dictionary<string, StripePaymentIntentSnapshot> _paymentIntents = new(StringComparer.Ordinal);
    private readonly Dictionary<string, StripeCheckoutSessionSnapshot> _checkoutSessions = new(StringComparer.Ordinal);
    private int _sequence;
    private const string ExpectedSignature = "test-stripe-signature";

    public bool IsConfigured => true;

    public Task<StripePaymentIntentSnapshot> CreatePaymentIntentAsync(StripeCreatePaymentIntentRequest request, string? idempotencyKey, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            var id = $"pi_test_{++_sequence:D6}";
            var snapshot = new StripePaymentIntentSnapshot
            {
                Id = id,
                ClientSecret = $"{id}_secret_test",
                Status = "requires_confirmation",
                Amount = checked((long)decimal.Round(request.Amount * 100m, 0, MidpointRounding.AwayFromZero)),
                Currency = request.Currency,
                Metadata = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["orderId"] = request.OrderId.ToString(),
                    ["orderCode"] = request.OrderCode,
                    ["userId"] = request.UserId.ToString(),
                    ["showId"] = request.ShowId.ToString()
                }
            };

            _paymentIntents[id] = Clone(snapshot);
            return Task.FromResult(Clone(snapshot));
        }
    }

    public Task<StripePaymentIntentSnapshot> GetPaymentIntentAsync(string paymentIntentId, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            if (!_paymentIntents.TryGetValue(paymentIntentId, out var snapshot))
                throw new InvalidOperationException("PaymentIntent non trovato nel fake gateway.");

            return Task.FromResult(Clone(snapshot));
        }
    }

    public IReadOnlyList<StripeLineItemData> LastLineItems { get; private set; } = [];

    public Task<StripeCheckoutSessionSnapshot> CreateCheckoutSessionAsync(StripeCreateCheckoutSessionRequest request, string? idempotencyKey, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            LastLineItems = request.LineItems?.ToArray() ?? [];
            var id = $"cs_test_{++_sequence:D6}";
            var snapshot = new StripeCheckoutSessionSnapshot
            {
                Id = id,
                Url = $"https://checkout.stripe.com/test/{id}",
                Status = "open",
                AmountTotal = checked((long)decimal.Round(request.Amount * 100m, 0, MidpointRounding.AwayFromZero)),
                Currency = request.Currency,
                PaymentIntentId = null,
                CustomerEmail = request.CustomerEmail,
                ExpiresAt = DateTime.UtcNow.AddHours(1),
                Metadata = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["orderId"] = request.OrderId.ToString(),
                    ["orderCode"] = request.OrderCode,
                    ["userId"] = request.UserId.ToString(),
                    ["showId"] = request.ShowId.ToString()
                }
            };

            _checkoutSessions[id] = CloneCheckout(snapshot);
            return Task.FromResult(CloneCheckout(snapshot));
        }
    }

    public Task<StripeCheckoutSessionSnapshot> GetCheckoutSessionAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            if (!_checkoutSessions.TryGetValue(sessionId, out var snapshot))
                throw new InvalidOperationException("CheckoutSession non trovata nel fake gateway.");

            return Task.FromResult(CloneCheckout(snapshot));
        }
    }

    public StripeWebhookEvent ParseWebhookEvent(string payload, string? signatureHeader)
    {
        if (!string.Equals(signatureHeader, ExpectedSignature, StringComparison.Ordinal))
            throw new InvalidOperationException("Firma Stripe non valida.");

        var result = JsonSerializer.Deserialize<StripeWebhookEvent>(payload, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        if (result is null || string.IsNullOrWhiteSpace(result.EventType))
            throw new InvalidOperationException("Payload webhook non valido.");

        if (result.PaymentIntent is null && result.CheckoutSession is null)
            throw new InvalidOperationException("Payload webhook non valido.");

        return result;
    }

    public void SetPaymentIntentStatus(string paymentIntentId, string status)
    {
        lock (_lock)
        {
            if (!_paymentIntents.TryGetValue(paymentIntentId, out var snapshot))
                throw new InvalidOperationException("PaymentIntent non trovato nel fake gateway.");

            snapshot.Status = status;
        }
    }

    public void SetCheckoutSessionStatus(string sessionId, string status, string? paymentIntentId = null)
    {
        lock (_lock)
        {
            if (!_checkoutSessions.TryGetValue(sessionId, out var snapshot))
                throw new InvalidOperationException("CheckoutSession non trovata nel fake gateway.");

            snapshot.Status = status;
            if (paymentIntentId != null)
                snapshot.PaymentIntentId = paymentIntentId;
        }
    }

    public Task<StripeRefundSnapshot> CreateRefundAsync(StripeCreateRefundRequest request, string? idempotencyKey, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            if (string.IsNullOrWhiteSpace(request.PaymentIntentId))
                throw new InvalidOperationException("PaymentIntentId obbligatorio per il refund Stripe fake.");

            var id = $"re_test_{++_sequence:D6}";
            var snapshot = new StripeRefundSnapshot
            {
                Id = id,
                Status = "succeeded",
                Amount = checked((long)decimal.Round(request.Amount * 100m, 0, MidpointRounding.AwayFromZero)),
                Currency = request.Currency
            };

            _refunds[id] = snapshot;
            _refundRequests.Add(new StripeRefundRecord
            {
                RefundId = id,
                IdempotencyKey = idempotencyKey,
                OrderId = request.OrderId,
                OrderCode = request.OrderCode,
                UserId = request.UserId,
                ShowId = request.ShowId,
                ShowCancellationId = request.ShowCancellationId,
                PaymentIntentId = request.PaymentIntentId,
                Amount = request.Amount,
                Currency = request.Currency
            });
            return Task.FromResult(snapshot);
        }
    }

    public Task<StripeRefundSnapshot> GetRefundAsync(string refundId, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            if (!_refunds.TryGetValue(refundId, out var snapshot))
                throw new InvalidOperationException("Refund non trovato nel fake gateway.");

            return Task.FromResult(snapshot);
        }
    }

    public Task<StripeCheckoutSessionSnapshot> ExpireCheckoutSessionAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            if (!_checkoutSessions.TryGetValue(sessionId, out var snapshot))
                throw new InvalidOperationException("CheckoutSession non trovata nel fake gateway.");

            snapshot.Status = "expired";
            return Task.FromResult(CloneCheckout(snapshot));
        }
    }

    private readonly Dictionary<string, StripeRefundSnapshot> _refunds = new(StringComparer.Ordinal);
    private readonly List<StripeRefundRecord> _refundRequests = new();

    public (string Payload, string Signature) CreateWebhook(string eventId, string eventType, string paymentIntentId)
    {
        lock (_lock)
        {
            if (!_paymentIntents.TryGetValue(paymentIntentId, out var snapshot))
                throw new InvalidOperationException("PaymentIntent non trovato nel fake gateway.");

            var webhook = new StripeWebhookEvent
            {
                EventId = eventId,
                EventType = eventType,
                PaymentIntent = Clone(snapshot)
            };

            var payload = JsonSerializer.Serialize(webhook);
            return (payload, ExpectedSignature);
        }
    }

    public (string Payload, string Signature) CreateCheckoutWebhook(string eventId, string eventType, string sessionId)
    {
        lock (_lock)
        {
            if (!_checkoutSessions.TryGetValue(sessionId, out var snapshot))
                throw new InvalidOperationException("CheckoutSession non trovata nel fake gateway.");

            var webhook = new StripeWebhookEvent
            {
                EventId = eventId,
                EventType = eventType,
                CheckoutSession = CloneCheckout(snapshot)
            };

            var payload = JsonSerializer.Serialize(webhook);
            return (payload, ExpectedSignature);
        }
    }

    public void Reset()
    {
        lock (_lock)
        {
            _paymentIntents.Clear();
            _checkoutSessions.Clear();
            LastLineItems = [];
            _refunds.Clear();
            _refundRequests.Clear();
            _sequence = 0;
        }
    }

    public IReadOnlyList<StripeCheckoutSessionSnapshot> GetCheckoutSessions()
    {
        lock (_lock)
        {
            return _checkoutSessions.Values.Select(CloneCheckout).ToList();
        }
    }

    public IReadOnlyList<StripeRefundRecord> GetRefundRequests()
    {
        lock (_lock)
        {
            return _refundRequests.ToList();
        }
    }

    private static StripePaymentIntentSnapshot Clone(StripePaymentIntentSnapshot snapshot)
    {
        return new StripePaymentIntentSnapshot
        {
            Id = snapshot.Id,
            ClientSecret = snapshot.ClientSecret,
            Status = snapshot.Status,
            Amount = snapshot.Amount,
            Currency = snapshot.Currency,
            Metadata = new Dictionary<string, string>(snapshot.Metadata, StringComparer.OrdinalIgnoreCase)
        };
    }

    private static StripeCheckoutSessionSnapshot CloneCheckout(StripeCheckoutSessionSnapshot snapshot)
    {
        return new StripeCheckoutSessionSnapshot
        {
            Id = snapshot.Id,
            Url = snapshot.Url,
            Status = snapshot.Status,
            AmountTotal = snapshot.AmountTotal,
            Currency = snapshot.Currency,
            PaymentIntentId = snapshot.PaymentIntentId,
            CustomerEmail = snapshot.CustomerEmail,
            ExpiresAt = snapshot.ExpiresAt,
            Metadata = new Dictionary<string, string>(snapshot.Metadata, StringComparer.OrdinalIgnoreCase)
        };
    }
}

public sealed class StripeRefundRecord
{
    public string RefundId { get; set; } = string.Empty;
    public string? IdempotencyKey { get; set; }
    public int OrderId { get; set; }
    public string OrderCode { get; set; } = string.Empty;
    public int UserId { get; set; }
    public int ShowId { get; set; }
    public int ShowCancellationId { get; set; }
    public string PaymentIntentId { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "eur";
}

public sealed class FakeEmailService : IEmailService
{
    private readonly object _lock = new();
    private readonly List<SentEmailRecord> _sentEmails = new();

    public bool ForceFailure { get; set; }
    public string FailureMessage { get; set; } = "SMTP fake failure";

    public IReadOnlyList<SentEmailRecord> SentEmails
    {
        get
        {
            lock (_lock)
            {
                return _sentEmails.ToList();
            }
        }
    }

    public Task<EmailSendResult> SendOrderTicketsAsync(OrdineTicketDocumentDTO orderDocument, byte[] pdfBytes, string fileName, CancellationToken cancellationToken = default)
    {
        if (ForceFailure)
        {
            return Task.FromResult(new EmailSendResult
            {
                Success = false,
                ErrorMessage = FailureMessage
            });
        }

        lock (_lock)
        {
            _sentEmails.Add(new SentEmailRecord
            {
                OrderId = orderDocument.OrdineId,
                RecipientEmail = orderDocument.RecipientEmail,
                FileName = fileName,
                PdfBytes = pdfBytes,
                TicketCodes = orderDocument.Tickets.Select(t => t.CodiceBiglietto).ToList()
            });
        }

        return Task.FromResult(new EmailSendResult
        {
            Success = true,
            SentAtUtc = DateTime.UtcNow
        });
    }

    public Task<EmailSendResult> SendShowCancellationAsync(ShowCancellationEmailDTO emailDto, CancellationToken cancellationToken = default)
    {
        if (ForceFailure)
        {
            return Task.FromResult(new EmailSendResult
            {
                Success = false,
                ErrorMessage = FailureMessage
            });
        }

        lock (_lock)
        {
            _sentEmails.Add(new SentEmailRecord
            {
                RecipientEmail = emailDto.RecipientEmail,
                TicketCodes = emailDto.TicketCodes
            });
        }

        return Task.FromResult(new EmailSendResult
        {
            Success = true,
            SentAtUtc = DateTime.UtcNow
        });
    }

    public void Reset()
    {
        lock (_lock)
        {
            _sentEmails.Clear();
            ForceFailure = false;
            FailureMessage = "SMTP fake failure";
        }
    }
}

public sealed class SentEmailRecord
{
    public int OrderId { get; set; }
    public string RecipientEmail { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public byte[] PdfBytes { get; set; } = Array.Empty<byte>();
    public List<string> TicketCodes { get; set; } = new();
}

public sealed class AccountEmailRecord
{
    public string RecipientEmail { get; set; } = string.Empty;
    public string RecipientName { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string? ActionUrl { get; set; }
    public string Tipo { get; set; } = string.Empty;
}

public sealed class FakeAccountEmailService : IAccountEmailService
{
    private readonly object _lock = new();
    private readonly List<AccountEmailRecord> _sentEmails = new();

    public bool ForceFailure { get; set; }
    public string FailureMessage { get; set; } = "SMTP fake failure";

    public IReadOnlyList<AccountEmailRecord> SentEmails
    {
        get
        {
            lock (_lock)
            {
                return _sentEmails.ToList();
            }
        }
    }

    public Task<EmailSendResult> SendEmailVerificationAsync(string toEmail, string toName, string verificationUrl, CancellationToken cancellationToken = default)
    {
        return SendFakeAsync(toEmail, toName, "CineBase - Verifica la tua email", verificationUrl, "EmailVerification");
    }

    public Task<EmailSendResult> SendPasswordResetAsync(string toEmail, string toName, string resetUrl, CancellationToken cancellationToken = default)
    {
        return SendFakeAsync(toEmail, toName, "CineBase - Recupero password", resetUrl, "PasswordReset");
    }

    public Task<EmailSendResult> SendSetPasswordAsync(string toEmail, string toName, string setupUrl, CancellationToken cancellationToken = default)
    {
        return SendFakeAsync(toEmail, toName, "CineBase - Imposta la tua password", setupUrl, "SetPassword");
    }

    public Task<EmailSendResult> SendAdminInviteAsync(string toEmail, string toName, string inviteUrl, string ruolo, CancellationToken cancellationToken = default)
    {
        return SendFakeAsync(toEmail, toName, $"CineBase - Invito account {ruolo}", inviteUrl, "AdminInvite");
    }

    public Task<EmailSendResult> SendPasswordChangedAsync(string toEmail, string toName, CancellationToken cancellationToken = default)
    {
        return SendFakeAsync(toEmail, toName, "CineBase - Password modificata", null, "PasswordChanged");
    }

    public Task<EmailSendResult> SendAccountDeletionConfirmationAsync(string toEmail, string toName, string confirmationUrl, CancellationToken cancellationToken = default)
    {
        return SendFakeAsync(toEmail, toName, "CineBase - Conferma cancellazione account", confirmationUrl, "AccountDeletionConfirmation");
    }

    private Task<EmailSendResult> SendFakeAsync(string toEmail, string toName, string subject, string? actionUrl, string tipo)
    {
        if (ForceFailure)
        {
            return Task.FromResult(new EmailSendResult { Success = false, ErrorMessage = FailureMessage });
        }

        lock (_lock)
        {
            _sentEmails.Add(new AccountEmailRecord
            {
                RecipientEmail = toEmail,
                RecipientName = toName,
                Subject = subject,
                ActionUrl = actionUrl,
                Tipo = tipo
            });
        }

        return Task.FromResult(new EmailSendResult { Success = true, SentAtUtc = DateTime.UtcNow });
    }

    public void Reset()
    {
        lock (_lock)
        {
            _sentEmails.Clear();
            ForceFailure = false;
            FailureMessage = "SMTP fake failure";
        }
    }
}

public sealed class FakeExternalAuthProvider : IExternalAuthProvider
{
    private readonly ExternalLoginProvider _provider;

    public ExternalLoginProvider Provider => _provider;
    public bool IsConfigured { get; set; } = true;

    public string? LastRedirectPath { get; private set; }
    public string? LastState { get; private set; }
    public string? LastCodeChallenge { get; private set; }
    public string? LastNonce { get; private set; }
    public string? LastCode { get; private set; }
    public string? LastCodeVerifier { get; private set; }
    public string? LastExpectedNonce { get; private set; }

    public ExternalUserInfo? UserInfoToReturn { get; set; }
    public bool ThrowOnExchange { get; set; }
    public string ThrowMessage { get; set; } = "Provider error";
    public int ExchangeCallCount { get; private set; }

    public FakeExternalAuthProvider(ExternalLoginProvider provider)
    {
        _provider = provider;
    }

    public string BuildAuthorizationUrl(string state, string codeChallenge, string nonce)
    {
        if (!IsConfigured)
            throw new InvalidOperationException($"Provider {_provider} non configurato.");

        LastState = state;
        LastCodeChallenge = codeChallenge;
        LastNonce = nonce;
        return $"https://fake-provider.test/auth?state={state}&code_challenge={codeChallenge}&nonce={nonce}";
    }

    public Task<ExternalUserInfo> ExchangeCodeAsync(string code, string codeVerifier, string expectedNonce)
    {
        if (!IsConfigured)
            throw new InvalidOperationException($"Provider {_provider} non configurato.");

        ExchangeCallCount++;
        LastCode = code;
        LastCodeVerifier = codeVerifier;
        LastExpectedNonce = expectedNonce;

        if (ThrowOnExchange)
            throw new InvalidOperationException(ThrowMessage);

        if (UserInfoToReturn is null)
            throw new InvalidOperationException("Nessun ExternalUserInfo configurato nel fake provider.");

        return Task.FromResult(UserInfoToReturn);
    }

    public void Reset()
    {
        LastRedirectPath = null;
        LastState = null;
        LastCodeChallenge = null;
        LastNonce = null;
        LastCode = null;
        LastCodeVerifier = null;
        LastExpectedNonce = null;
        UserInfoToReturn = null;
        IsConfigured = true;
        ThrowOnExchange = false;
        ThrowMessage = "Provider error";
        ExchangeCallCount = 0;
    }
}

public sealed class FakeTmdbImportService : ITmdbImportService
{
    private static readonly List<TmdbSearchResultDTO> FakeSearchResults =
    [
        new TmdbSearchResultDTO(550, "Fight Club", 1999, "https://image.tmdb.org/t/p/w185/pB8BM7pdSp6B6Ih7QZ4DrQ3PmJK.jpg", "Un uomo disilluso incontra Tyler Durden e fonda un club di combattimento segreto."),
        new TmdbSearchResultDTO(680, "Pulp Fiction", 1994, "https://image.tmdb.org/t/p/w185/d5iIlFn5s0ImszYzBPb8JPIfbXD.jpg", "Le vite di due gangster, un pugile e altri personaggi si intrecciano in quattro storie di violenza e redenzione."),
        new TmdbSearchResultDTO(155, "Il Cavaliere Oscuro", 2008, "https://image.tmdb.org/t/p/w185/qJ2tW6WMUDux911BytZP6L2sLYD.jpg", "Batman affronta il Joker, un genio criminale che getta Gotham nel caos più totale.")
    ];

    private static readonly Dictionary<int, (string Titolo, string TitoloOriginale, int Anno, string Regista, string Trama, string Cast, List<string> Generi, string PosterUrl, int Durata, (string Nome, string Cognome, string Nazionalita) RegistaInfo)> FakeMovies = new()
    {
        [550] = ("Fight Club",
                 "Fight Club",
                 1999,
                 "David Fincher",
                 "Un impiegato insonne e un venditore di sapone carismatico fondano un club di combattimento clandestino che diventa molto più di quanto previsto.",
                 "Brad Pitt, Edward Norton, Helena Bonham Carter, Meat Loaf, Jared Leto",
                 ["Drammatico", "Thriller"],
                 "https://image.tmdb.org/t/p/w500/pB8BM7pdSp6B6Ih7QZ4DrQ3PmJK.jpg",
                 139,
                 ("David", "Fincher", "US")),
        [680] = ("Pulp Fiction",
                 "Pulp Fiction",
                 1994,
                 "Quentin Tarantino",
                 "Le vite di due gangster, un pugile e altri personaggi si intrecciano in quattro storie di violenza e redenzione.",
                 "John Travolta, Samuel L. Jackson, Uma Thurman, Bruce Willis, Tim Roth",
                 ["Drammatico", "Thriller", "Commedia"],
                 "https://image.tmdb.org/t/p/w500/d5iIlFn5s0ImszYzBPb8JPIfbXD.jpg",
                 154,
                 ("Quentin", "Tarantino", "US"))
    };

    private readonly IServiceProvider _serviceProvider;

    public FakeTmdbImportService(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    public Task<IReadOnlyList<TmdbSearchResultDTO>> SearchAsync(string query, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(query) || query.Trim().Length < 2)
            throw new ArgumentException("La ricerca richiede almeno 2 caratteri.");

        return Task.FromResult<IReadOnlyList<TmdbSearchResultDTO>>(FakeSearchResults);
    }

    public Task<TmdbMoviePreviewDTO> GetPreviewAsync(int tmdbId, CancellationToken ct)
    {
        if (!FakeMovies.TryGetValue(tmdbId, out var data))
            throw new ArgumentException($"Film TMDB #{tmdbId} non trovato.");

        return Task.FromResult(new TmdbMoviePreviewDTO(
            tmdbId,
            data.Titolo,
            !string.Equals(data.TitoloOriginale, data.Titolo, StringComparison.OrdinalIgnoreCase) ? data.TitoloOriginale : null,
            data.Anno,
            data.Regista,
            data.Trama,
            data.Cast,
            data.Generi,
            data.PosterUrl,
            data.Durata
        ));
    }

    public async Task<FilmDTO> ImportAsync(int tmdbId, CancellationToken ct)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FilmDbContext>();

        var existing = await db.Films.FirstOrDefaultAsync(f => f.TmdbId == tmdbId, ct);
        if (existing is not null)
            throw new InvalidOperationException($"Film già presente nel database (\"{existing.Titolo}\", ID {existing.Id}).");

        if (!FakeMovies.TryGetValue(tmdbId, out var data))
            throw new ArgumentException($"Film TMDB #{tmdbId} non trovato.");

        var regista = await db.Registi.FirstOrDefaultAsync(
            r => r.Nome == data.RegistaInfo.Nome && r.Cognome == data.RegistaInfo.Cognome, ct);

        if (regista is null)
        {
            regista = new Regista
            {
                Nome = data.RegistaInfo.Nome,
                Cognome = data.RegistaInfo.Cognome,
                Nazionalita = data.RegistaInfo.Nazionalita
            };
            db.Registi.Add(regista);
            await db.SaveChangesAsync(ct);
        }

        var film = new Film
        {
            Titolo = data.Titolo,
            DataProduzione = new DateTime(data.Anno, 10, 1, 0, 0, 0, DateTimeKind.Utc),
            DataRilascio = new DateOnly(data.Anno, 10, 15),
            Durata = data.Durata,
            DescrizioneLunga = data.Trama,
            CastText = data.Cast,
            CopertinaPath = data.PosterUrl,
            RegistaId = regista.Id,
            TmdbId = tmdbId,
            Stato = FilmStatus.InCartellone
        };
        db.Films.Add(film);
        await db.SaveChangesAsync(ct);

        var categoryNames = new HashSet<string>(data.Generi, StringComparer.OrdinalIgnoreCase);
        var categories = await db.Categorie
            .Where(c => categoryNames.Contains(c.Nome))
            .ToListAsync(ct);

        foreach (var cat in categories)
        {
            db.Set<FilmCategoria>().Add(new FilmCategoria
            {
                FilmId = film.Id,
                CategoriaId = cat.Id
            });
        }

        if (categories.Count > 0)
            await db.SaveChangesAsync(ct);

        return new FilmDTO
        {
            Id = film.Id,
            Titolo = film.Titolo,
            DataProduzione = film.DataProduzione,
            RegistaId = film.RegistaId,
            RegistaNome = regista.Nome,
            RegistaCognome = regista.Cognome,
            Durata = film.Durata,
            CopertinaPath = film.CopertinaPath,
            FilmatoPath = film.FilmatoPath,
            DescrizioneLunga = film.DescrizioneLunga,
            CastText = film.CastText,
            DataRilascio = film.DataRilascio,
            Stato = film.Stato.ToString(),
            TmdbId = film.TmdbId,
            Categorie = categories.Select(c => new CategoriaDTO { Id = c.Id, Nome = c.Nome }).ToList()
        };
    }
}
