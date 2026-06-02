using Stripe;
using Stripe.Checkout;

namespace FilmAPI.Services;

public class StripeCreatePaymentIntentRequest
{
    public int OrderId { get; set; }
    public string OrderCode { get; set; } = string.Empty;
    public int UserId { get; set; }
    public int ShowId { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "eur";
}

public class StripeLineItemData
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal UnitAmount { get; set; }
    public int Quantity { get; set; } = 1;
}

public class StripeCreateCheckoutSessionRequest
{
    public int OrderId { get; set; }
    public string OrderCode { get; set; } = string.Empty;
    public int UserId { get; set; }
    public int ShowId { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "eur";
    public string SuccessUrl { get; set; } = string.Empty;
    public string CancelUrl { get; set; } = string.Empty;
    public string? CustomerEmail { get; set; }
    public List<StripeLineItemData>? LineItems { get; set; }
}

public class StripeCreateRefundRequest
{
    public int OrderId { get; set; }
    public string OrderCode { get; set; } = string.Empty;
    public int UserId { get; set; }
    public int ShowId { get; set; }
    public int ShowCancellationId { get; set; }
    public string PaymentIntentId { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "eur";
}

public class StripeRefundSnapshot
{
    public string Id { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public long Amount { get; set; }
    public string Currency { get; set; } = "eur";
    public string? FailureReason { get; set; }
}

public class StripePaymentIntentSnapshot
{
    public string Id { get; set; } = string.Empty;
    public string? ClientSecret { get; set; }
    public string Status { get; set; } = string.Empty;
    public long Amount { get; set; }
    public string Currency { get; set; } = "eur";
    public Dictionary<string, string> Metadata { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public class StripeCheckoutSessionSnapshot
{
    public string Id { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public long AmountTotal { get; set; }
    public string Currency { get; set; } = "eur";
    public string? PaymentIntentId { get; set; }
    public string? CustomerEmail { get; set; }
    public DateTime ExpiresAt { get; set; }
    public Dictionary<string, string> Metadata { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public class StripeWebhookEvent
{
    public string EventId { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public StripePaymentIntentSnapshot PaymentIntent { get; set; } = new();
    public StripeCheckoutSessionSnapshot? CheckoutSession { get; set; }
}

public interface IStripePaymentGateway
{
    bool IsConfigured { get; }
    Task<StripePaymentIntentSnapshot> CreatePaymentIntentAsync(StripeCreatePaymentIntentRequest request, string? idempotencyKey, CancellationToken cancellationToken = default);
    Task<StripePaymentIntentSnapshot> GetPaymentIntentAsync(string paymentIntentId, CancellationToken cancellationToken = default);
    Task<StripeCheckoutSessionSnapshot> CreateCheckoutSessionAsync(StripeCreateCheckoutSessionRequest request, string? idempotencyKey, CancellationToken cancellationToken = default);
    Task<StripeCheckoutSessionSnapshot> GetCheckoutSessionAsync(string sessionId, CancellationToken cancellationToken = default);
    StripeWebhookEvent ParseWebhookEvent(string payload, string? signatureHeader);
    Task<StripeRefundSnapshot> CreateRefundAsync(StripeCreateRefundRequest request, string? idempotencyKey, CancellationToken cancellationToken = default);
    Task<StripeRefundSnapshot> GetRefundAsync(string refundId, CancellationToken cancellationToken = default);
    Task<StripeCheckoutSessionSnapshot> ExpireCheckoutSessionAsync(string sessionId, CancellationToken cancellationToken = default);
}

public class StripePaymentGateway : IStripePaymentGateway
{
    private readonly StripeClient? _stripeClient;
    private readonly string _webhookSecret;
    private readonly string? _apiKey;

    public bool IsConfigured => HasConfiguredValue(_apiKey);

    public StripePaymentGateway()
    {
        _apiKey = Environment.GetEnvironmentVariable("STRIPE_SECRET_API_KEY")
            ?? Environment.GetEnvironmentVariable("STRIPE_API_KEY");

        _webhookSecret = Environment.GetEnvironmentVariable("STRIPE_WEBHOOK_SECRET") ?? string.Empty;
        if (IsConfigured)
        {
            _stripeClient = new StripeClient(_apiKey!);
        }
    }

    public async Task<StripePaymentIntentSnapshot> CreatePaymentIntentAsync(StripeCreatePaymentIntentRequest request, string? idempotencyKey, CancellationToken cancellationToken = default)
    {
        EnsureApiKeyConfigured();

        var options = new PaymentIntentCreateOptions
        {
            Amount = ToStripeAmount(request.Amount),
            Currency = request.Currency,
            PaymentMethodTypes = new List<string> { "card" },
            Description = $"Ordine CineBase {request.OrderCode}",
            Metadata = new Dictionary<string, string>
            {
                ["orderId"] = request.OrderId.ToString(),
                ["orderCode"] = request.OrderCode,
                ["userId"] = request.UserId.ToString(),
                ["showId"] = request.ShowId.ToString()
            }
        };

        var service = new PaymentIntentService(_stripeClient);
        var paymentIntent = await service.CreateAsync(
            options,
            new RequestOptions { IdempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey },
            cancellationToken);

        return MapSnapshot(paymentIntent);
    }

    public async Task<StripePaymentIntentSnapshot> GetPaymentIntentAsync(string paymentIntentId, CancellationToken cancellationToken = default)
    {
        EnsureApiKeyConfigured();

        var service = new PaymentIntentService(_stripeClient);
        var paymentIntent = await service.GetAsync(paymentIntentId, null, null, cancellationToken);
        return MapSnapshot(paymentIntent);
    }

    public StripeWebhookEvent ParseWebhookEvent(string payload, string? signatureHeader)
    {
        EnsureApiKeyConfigured();

        if (string.IsNullOrWhiteSpace(_webhookSecret))
            throw new InvalidOperationException("Configurazione Stripe mancante: STRIPE_WEBHOOK_SECRET.");

        if (string.IsNullOrWhiteSpace(signatureHeader))
            throw new InvalidOperationException("Header Stripe-Signature mancante.");

        var stripeEvent = EventUtility.ConstructEvent(
            payload,
            signatureHeader,
            _webhookSecret,
            throwOnApiVersionMismatch: false);

        var result = new StripeWebhookEvent
        {
            EventId = stripeEvent.Id,
            EventType = stripeEvent.Type
        };

        if (stripeEvent.Data.Object is PaymentIntent paymentIntent)
        {
            result.PaymentIntent = MapSnapshot(paymentIntent);
        }
        else if (stripeEvent.Data.Object is Session checkoutSession)
        {
            result.CheckoutSession = MapCheckoutSnapshot(checkoutSession);
            if (!string.IsNullOrEmpty(checkoutSession.PaymentIntentId))
            {
                result.PaymentIntent = new StripePaymentIntentSnapshot { Id = checkoutSession.PaymentIntentId };
            }
        }

        return result;
    }

    private static StripePaymentIntentSnapshot MapSnapshot(PaymentIntent paymentIntent)
    {
        var metadata = paymentIntent.Metadata ?? new Dictionary<string, string>();

        return new StripePaymentIntentSnapshot
        {
            Id = paymentIntent.Id,
            ClientSecret = paymentIntent.ClientSecret,
            Status = paymentIntent.Status,
            Amount = paymentIntent.Amount,
            Currency = paymentIntent.Currency,
            Metadata = new Dictionary<string, string>(metadata, StringComparer.OrdinalIgnoreCase)
        };
    }

    public async Task<StripeCheckoutSessionSnapshot> CreateCheckoutSessionAsync(StripeCreateCheckoutSessionRequest request, string? idempotencyKey, CancellationToken cancellationToken = default)
    {
        EnsureApiKeyConfigured();

        var options = new SessionCreateOptions
        {
            Mode = "payment",
            SuccessUrl = request.SuccessUrl,
            CancelUrl = request.CancelUrl,
            LineItems = BuildLineItems(request),
            Metadata = new Dictionary<string, string>
            {
                ["orderId"] = request.OrderId.ToString(),
                ["orderCode"] = request.OrderCode,
                ["userId"] = request.UserId.ToString(),
                ["showId"] = request.ShowId.ToString()
            },
            PaymentIntentData = new SessionPaymentIntentDataOptions
            {
                Metadata = new Dictionary<string, string>
                {
                    ["orderId"] = request.OrderId.ToString(),
                    ["orderCode"] = request.OrderCode,
                    ["userId"] = request.UserId.ToString(),
                    ["showId"] = request.ShowId.ToString()
                }
            },
            CustomerEmail = string.IsNullOrWhiteSpace(request.CustomerEmail) ? null : request.CustomerEmail
        };

        var service = new SessionService(_stripeClient);
        var session = await service.CreateAsync(
            options,
            new RequestOptions { IdempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey },
            cancellationToken);

        return MapCheckoutSnapshot(session);
    }

    public async Task<StripeCheckoutSessionSnapshot> GetCheckoutSessionAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        EnsureApiKeyConfigured();

        var service = new SessionService(_stripeClient);
        var session = await service.GetAsync(sessionId, null, null, cancellationToken);
        return MapCheckoutSnapshot(session);
    }

    public async Task<StripeRefundSnapshot> CreateRefundAsync(StripeCreateRefundRequest request, string? idempotencyKey, CancellationToken cancellationToken = default)
    {
        EnsureApiKeyConfigured();

        var options = new RefundCreateOptions
        {
            PaymentIntent = request.PaymentIntentId,
            Amount = ToStripeAmount(request.Amount),
            Reason = "requested_by_customer",
            Metadata = new Dictionary<string, string>
            {
                ["orderId"] = request.OrderId.ToString(),
                ["orderCode"] = request.OrderCode,
                ["userId"] = request.UserId.ToString(),
                ["showId"] = request.ShowId.ToString(),
                ["showCancellationId"] = request.ShowCancellationId.ToString(),
                ["source"] = "show_cancellation"
            }
        };

        var service = new RefundService(_stripeClient);
        var refund = await service.CreateAsync(
            options,
            new RequestOptions { IdempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey },
            cancellationToken);

        return new StripeRefundSnapshot
        {
            Id = refund.Id,
            Status = refund.Status,
            Amount = refund.Amount,
            Currency = refund.Currency,
            FailureReason = refund.FailureReason
        };
    }

    public async Task<StripeRefundSnapshot> GetRefundAsync(string refundId, CancellationToken cancellationToken = default)
    {
        EnsureApiKeyConfigured();

        var service = new RefundService(_stripeClient);
        var refund = await service.GetAsync(refundId, null, null, cancellationToken);

        return new StripeRefundSnapshot
        {
            Id = refund.Id,
            Status = refund.Status,
            Amount = refund.Amount,
            Currency = refund.Currency,
            FailureReason = refund.FailureReason
        };
    }

    public async Task<StripeCheckoutSessionSnapshot> ExpireCheckoutSessionAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        EnsureApiKeyConfigured();

        var service = new SessionService(_stripeClient);
        var session = await service.ExpireAsync(sessionId, null, null, cancellationToken);
        return MapCheckoutSnapshot(session);
    }

    private static bool HasConfiguredValue(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var trimmed = value.Trim();
        return !trimmed.StartsWith("<", StringComparison.Ordinal) || !trimmed.EndsWith(">", StringComparison.Ordinal);
    }

    private void EnsureApiKeyConfigured()
    {
        if (!IsConfigured || _stripeClient is null)
        {
            throw new InvalidOperationException("Stripe non configurato nella baseline corrente. Impostare STRIPE_SECRET_API_KEY oppure STRIPE_API_KEY per abilitare i pagamenti con carta e i rimborsi Stripe.");
        }
    }

    private static List<SessionLineItemOptions> BuildLineItems(StripeCreateCheckoutSessionRequest request)
    {
        var items = request.LineItems;
        if (items is not null && items.Count > 0)
        {
            return items.Select(i => new SessionLineItemOptions
            {
                PriceData = new SessionLineItemPriceDataOptions
                {
                    UnitAmount = ToStripeAmount(i.UnitAmount),
                    Currency = request.Currency,
                    ProductData = new SessionLineItemPriceDataProductDataOptions
                    {
                        Name = i.Name,
                        Description = i.Description
                    }
                },
                Quantity = i.Quantity
            }).ToList();
        }

        return new List<SessionLineItemOptions>
        {
            new()
            {
                PriceData = new SessionLineItemPriceDataOptions
                {
                    UnitAmount = ToStripeAmount(request.Amount),
                    Currency = request.Currency,
                    ProductData = new SessionLineItemPriceDataProductDataOptions
                    {
                        Name = $"Ordine CineBase {request.OrderCode}"
                    }
                },
                Quantity = 1
            }
        };
    }

    private static StripeCheckoutSessionSnapshot MapCheckoutSnapshot(Session session)
    {
        var metadata = session.Metadata ?? new Dictionary<string, string>();

        return new StripeCheckoutSessionSnapshot
        {
            Id = session.Id,
            Url = session.Url ?? string.Empty,
            Status = session.Status ?? string.Empty,
            AmountTotal = session.AmountTotal ?? 0,
            Currency = session.Currency ?? "eur",
            PaymentIntentId = session.PaymentIntentId,
            CustomerEmail = session.CustomerEmail,
            ExpiresAt = session.ExpiresAt,
            Metadata = new Dictionary<string, string>(metadata, StringComparer.OrdinalIgnoreCase)
        };
    }

    private static long ToStripeAmount(decimal amount)
    {
        return checked((long)decimal.Round(amount * 100m, 0, MidpointRounding.AwayFromZero));
    }
}
