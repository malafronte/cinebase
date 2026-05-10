using FilmAPI.Data;
using FilmAPI.DTO;
using FilmAPI.Model;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace FilmAPI.Services;

public class ShowCancellationService : IShowCancellationService
{
    private readonly FilmDbContext _db;
    private readonly IStripePaymentGateway _stripe;
    private readonly ICreditoService _credito;
    private readonly IEmailService _email;
    private readonly IUserSecurityAuditService _audit;

    public ShowCancellationService(
        FilmDbContext db,
        IStripePaymentGateway stripe,
        ICreditoService credito,
        IEmailService email,
        IUserSecurityAuditService audit)
    {
        _db = db;
        _stripe = stripe;
        _credito = credito;
        _email = email;
        _audit = audit;
    }

    public async Task<ShowCancellationPreviewDTO> PreviewCancellationAsync(int showId, int actorUserId, UserRole actorRole)
    {
        var show = await _db.Shows
            .Include(s => s.Film)
            .Include(s => s.Cinema)
            .Include(s => s.Sala)
            .Include(s => s.Ordini)
                .ThenInclude(o => o.Biglietti)
            .Include(s => s.Ordini)
                .ThenInclude(o => o.User)
            .FirstOrDefaultAsync(s => s.Id == showId);

        if (show is null)
            throw new KeyNotFoundException($"Show {showId} non trovato.");

        var now = DateTime.UtcNow;
        var preview = new ShowCancellationPreviewDTO
        {
            ShowId = show.Id,
            FilmTitolo = show.Film?.Titolo,
            CinemaNome = show.Cinema?.Nome,
            SalaNome = show.Sala?.Nome,
            StartAtUtc = show.StartAtUtc,
            ShowState = show.State.ToString(),
            CanCancel = true
        };

        if (show.State == ShowState.Cancelled)
        {
            preview.CanCancel = false;
            preview.BlockingReasons.Add("Lo spettacolo \u00e8 gi\u00e0 stato cancellato.");
            return preview;
        }

        var showStarted = show.StartAtUtc <= now;

        foreach (var ordine in show.Ordini)
        {
            var item = new ShowCancellationPreviewItemDTO
            {
                OrdineId = ordine.Id,
                CodiceOrdine = ordine.CodiceOrdine,
                UserId = ordine.UserId,
                UserEmail = ordine.User?.Email,
                UserNome = ordine.User != null ? $"{ordine.User.Nome} {ordine.User.Cognome}" : null,
                NumeroBiglietti = ordine.NumeroBiglietti,
                StatoOrdine = ordine.Stato.ToString(),
                ImportoCarta = ordine.ImportoCarta,
                ImportoCredito = ordine.ImportoCredito,
                TotaleLordo = ordine.TotaleLordo,
                PaymentIntentId = ordine.StripePaymentIntentId,
                HasPaymentIntent = !string.IsNullOrEmpty(ordine.StripePaymentIntentId)
            };

            var validatedCount = ordine.Biglietti.Count(b => b.Stato == BigliettoState.Validated);
            item.HasValidatedTickets = validatedCount > 0;

            switch (ordine.Stato)
            {
                case OrdineState.Paid:
                    preview.PaidOrdersCount++;
                    preview.IssuedTicketsCount += ordine.NumeroBiglietti;
                    preview.ValidatedTicketsCount += validatedCount;
                    preview.CardRefundTotal += ordine.ImportoCarta;
                    preview.CreditRefundTotal += ordine.ImportoCredito;
                    preview.TotalRefundAmount += ordine.TotaleLordo;

                    if (validatedCount > 0)
                    {
                        var validatedWarning = $"Biglietti validati: {validatedCount}";
                        item.WarningReasons.Add("VALIDATED_TICKETS");
                        if (!preview.ManualReviewReasons.Contains(validatedWarning))
                            preview.ManualReviewReasons.Add(validatedWarning);
                    }
                    if (showStarted)
                    {
                        var startedWarning = "Spettacolo gi\u00e0 iniziato";
                        item.WarningReasons.Add("SHOW_STARTED");
                        if (!preview.ManualReviewReasons.Contains(startedWarning))
                            preview.ManualReviewReasons.Add(startedWarning);
                    }

                    if (validatedCount > 0 || showStarted)
                        preview.ManualReviewCount++;
                    break;

                case OrdineState.Pending:
                    preview.PendingOrdersCount++;
                    break;

                case OrdineState.CheckoutInProgress:
                    preview.CheckoutInProgressOrdersCount++;
                    if (showStarted)
                        item.WarningReasons.Add("SHOW_STARTED_CHECKOUT_IN_PROGRESS");
                    break;
            }

            if (ordine.User != null && ordine.User.AnonymizedAtUtc == null)
                preview.EmailRecipientsCount++;

            preview.Items.Add(item);
        }

        if (preview.ManualReviewCount > 0)
        {
            preview.Warnings.Add("Alcuni ordini richiedono revisione manuale per i rimborsi.");
            if (preview.ValidatedTicketsCount > 0)
                preview.Warnings.Add($"Sono presenti {preview.ValidatedTicketsCount} biglietti gi\u00e0 validati.");
            if (showStarted)
                preview.Warnings.Add("Lo spettacolo \u00e8 gi\u00e0 iniziato.");
        }

        if (preview.CheckoutInProgressOrdersCount > 0)
            preview.Warnings.Add($"Ci sono {preview.CheckoutInProgressOrdersCount} ordini in fase di checkout che verranno annullati.");

        await _audit.LogAsync("show_cancellation_preview", null, actorUserId, null, null, null,
            JsonSerializer.Serialize(new { showId }));

        return preview;
    }

    public async Task<ShowCancellationResultDTO> CancelShowAsync(int showId, ShowCancellationRequestDTO request, int actorUserId, UserRole actorRole)
    {
        if (actorRole != UserRole.Admin && actorRole != UserRole.PowerUser)
            throw new UnauthorizedAccessException("Solo Admin e PowerUser possono cancellare uno spettacolo.");

        if (string.IsNullOrWhiteSpace(request.Reason))
            throw new ArgumentException("Il motivo della cancellazione \u00e8 obbligatorio.");

        var show = await _db.Shows
            .Include(s => s.Film)
            .Include(s => s.Cinema)
            .Include(s => s.Sala)
            .Include(s => s.Ordini)
                .ThenInclude(o => o.Biglietti)
            .Include(s => s.Ordini)
                .ThenInclude(o => o.User)
            .FirstOrDefaultAsync(s => s.Id == showId);

        if (show is null)
            throw new KeyNotFoundException($"Show {showId} non trovato.");

        if (show.State == ShowState.Cancelled)
            throw new InvalidOperationException("Lo spettacolo \u00e8 gi\u00e0 stato cancellato.");

        var now = DateTime.UtcNow;
        var showStarted = show.StartAtUtc <= now;

        var paidAutoRefundable = new List<Ordine>();
        var paidManualReview = new List<(Ordine Ordine, string ReasonCode)>();

        foreach (var ordine in show.Ordini)
        {
            if (ordine.Stato != OrdineState.Paid)
                continue;

            var hasValidated = ordine.Biglietti.Any(b => b.Stato == BigliettoState.Validated);
            if (hasValidated || showStarted)
            {
                string reasonCode;
                if (hasValidated && showStarted)
                    reasonCode = "VALIDATED_TICKETS_AND_SHOW_STARTED";
                else if (hasValidated)
                    reasonCode = "VALIDATED_TICKETS";
                else
                    reasonCode = "SHOW_STARTED";

                paidManualReview.Add((ordine, reasonCode));
            }
            else
            {
                paidAutoRefundable.Add(ordine);
            }
        }

        if (showStarted)
            throw new InvalidOperationException("Lo spettacolo è già iniziato o passato: usa la revisione manuale per gestire annullamento e rimborsi.");

        if (paidManualReview.Count > 0)
            throw new InvalidOperationException("Sono presenti biglietti validati: usa la revisione manuale per gestire annullamento e rimborsi.");

        if (paidAutoRefundable.Count > 0 && !request.ConfirmPaidTickets)
            throw new ArgumentException("Conferma obbligatoria: sono presenti ordini pagati che verranno annullati e rimborsati.");

        var checkoutSessionIds = show.Ordini
            .Where(o => o.Stato == OrdineState.CheckoutInProgress && !string.IsNullOrEmpty(o.StripeCheckoutSessionId))
            .Select(o => o.StripeCheckoutSessionId!)
            .ToList();

        var result = new ShowCancellationResultDTO();
        int cancellationId;
        var createdRefundIds = new List<int>();

        using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            show.State = ShowState.Cancelled;
            show.CancelledAtUtc = now;
            show.CancelledByUserId = actorUserId;
            show.CancellationReason = request.Reason;
            show.CancellationPublicMessage = request.PublicMessage;

            var cancellation = new ShowCancellation
            {
                ShowId = showId,
                CancelledAtUtc = now,
                CancelledByUserId = actorUserId,
                Reason = request.Reason,
                PublicMessage = request.PublicMessage,
                InternalNotes = request.InternalNotes,
                RefundMode = paidManualReview.Count > 0 ? "ManualReview" : "Auto",
                EmailRequested = request.SendEmail,
                EmailSubject = request.EmailSubject,
                EmailBody = request.EmailBody,
                CreatedAtUtc = now
            };
            _db.ShowCancellations.Add(cancellation);
            await _db.SaveChangesAsync();
            cancellationId = cancellation.Id;
            result.CancellationId = cancellationId;

            int ordersCancelled = 0;
            int ticketsCancelled = 0;

            foreach (var ordine in show.Ordini.Where(o => o.Stato == OrdineState.Pending))
            {
                var holds = await _db.ShowPostiStato
                    .Where(sps => sps.ShowId == showId && sps.OrdineId == ordine.Id && sps.Stato == ShowPostoState.Hold)
                    .ToListAsync();
                if (holds.Count > 0)
                    _db.ShowPostiStato.RemoveRange(holds);

                ordine.Stato = OrdineState.Cancelled;
                ordersCancelled++;
            }

            foreach (var ordine in show.Ordini.Where(o => o.Stato == OrdineState.CheckoutInProgress))
            {
                if (ordine.CreditoRiservato > 0)
                {
                    await _credito.ReleaseReservedOrderCreditAsync(ordine.UserId, ordine.Id,
                        $"SHOW_CANCEL_RELEASE:{cancellationId}:{ordine.Id}");
                    ordine.CreditoRiservato = 0m;
                }

                var holds = await _db.ShowPostiStato
                    .Where(sps => sps.ShowId == showId && sps.OrdineId == ordine.Id && sps.Stato == ShowPostoState.Hold)
                    .ToListAsync();
                if (holds.Count > 0)
                    _db.ShowPostiStato.RemoveRange(holds);

                ordine.Stato = OrdineState.Cancelled;
                ordersCancelled++;
            }

            foreach (var ordine in paidAutoRefundable)
            {
                foreach (var biglietto in ordine.Biglietti)
                {
                    biglietto.Stato = BigliettoState.Cancelled;
                    biglietto.CancelledAtUtc = now;
                    biglietto.CancelledByUserId = actorUserId;
                    biglietto.CancellationReason = $"Show {showId} cancellato: {request.Reason}";
                    ticketsCancelled++;
                }

                var metodo = ordine.ImportoCarta > 0 && ordine.ImportoCredito > 0 ? "CardAndCredit"
                    : ordine.ImportoCarta > 0 ? "Card"
                    : "Credit";

                var refund = new OrdineRefund
                {
                    ShowCancellationId = cancellationId,
                    OrdineId = ordine.Id,
                    UserId = ordine.UserId,
                    Status = RefundStatus.Pending,
                    Metodo = metodo,
                    ImportoCarta = ordine.ImportoCarta,
                    ImportoCredito = ordine.ImportoCredito,
                    ImportoTotale = ordine.TotaleLordo,
                    StripePaymentIntentId = ordine.StripePaymentIntentId,
                    CreatedAtUtc = now,
                    CreatedByUserId = actorUserId
                };
                _db.OrdineRefunds.Add(refund);
                await _db.SaveChangesAsync();
                createdRefundIds.Add(refund.Id);

                foreach (var biglietto in ordine.Biglietti)
                    biglietto.OrdineRefundId = refund.Id;
            }

            foreach (var (ordine, reasonCode) in paidManualReview)
            {
                foreach (var biglietto in ordine.Biglietti)
                {
                    biglietto.Stato = BigliettoState.Cancelled;
                    biglietto.CancelledAtUtc = now;
                    biglietto.CancelledByUserId = actorUserId;
                    biglietto.CancellationReason = $"Show {showId} cancellato: {request.Reason}";
                    ticketsCancelled++;
                }

                var review = new ManualRefundReview
                {
                    ShowCancellationId = cancellationId,
                    OrdineId = ordine.Id,
                    UserId = ordine.UserId,
                    ReasonCode = reasonCode,
                    Status = "Pending",
                    CreatedAtUtc = now,
                    CreatedByUserId = actorUserId
                };
                _db.ManualRefundReviews.Add(review);
                ordersCancelled++;
            }

            var metadataJson = JsonSerializer.Serialize(new
            {
                showId,
                cancellationId,
                paidAutoCount = paidAutoRefundable.Count,
                manualReviewCount = paidManualReview.Count,
                pendingCount = show.Ordini.Count(o => o.Stato == OrdineState.Pending),
                checkoutCount = show.Ordini.Count(o => o.Stato == OrdineState.CheckoutInProgress),
                reason = request.Reason,
                hasPublicMessage = !string.IsNullOrEmpty(request.PublicMessage)
            });

            await _audit.LogAsync("show_cancelled", null, actorUserId, null, null, null, metadataJson);

            await _db.SaveChangesAsync();
            await transaction.CommitAsync();

            result.ShowState = ShowState.Cancelled.ToString();
            result.TicketsCancelledCount = ticketsCancelled;
            result.OrdersCancelledCount = ordersCancelled;
            result.ManualReviewCount = paidManualReview.Count;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }

        foreach (var sessionId in checkoutSessionIds)
        {
            try
            {
                await _stripe.ExpireCheckoutSessionAsync(sessionId);
            }
            catch (Exception ex)
            {
                await _audit.LogAsync("show_cancel_expire_session_failed", null, actorUserId, null, null, null,
                    JsonSerializer.Serialize(new { sessionId, error = ex.Message }));
                result.Warnings.Add($"Errore nell\u2019espirare la sessione Stripe {sessionId}: {ex.Message}");
            }
        }

        if (request.ProcessRefundsNow && createdRefundIds.Count > 0)
        {
            var processResult = await ProcessRefundsInternalAsync(cancellationId, actorUserId, refund => refund.Status == RefundStatus.Pending);
            result.RefundsCompletedCount = processResult.completed;
            result.RefundsFailedCount = processResult.failed;
            result.RefundsPendingCount = createdRefundIds.Count - processResult.completed - processResult.failed;
        }
        else
        {
            result.RefundsPendingCount = createdRefundIds.Count;
        }

        if (request.SendEmail)
        {
            var emailResult = await SendCancellationEmailsInternalAsync(cancellationId, show, request, now);
            result.EmailsSentCount = emailResult.sent;
            result.EmailsFailedCount = emailResult.failed;
        }

        if (paidManualReview.Count > 0)
            result.Warnings.Add($"{paidManualReview.Count} ordini richiedono revisione manuale per i rimborsi.");

        return result;
    }

    public async Task<ShowCancellationResultDTO> ProcessRefundsAsync(int cancellationId, int actorUserId, UserRole actorRole)
    {
        if (actorRole != UserRole.Admin && actorRole != UserRole.PowerUser)
            throw new UnauthorizedAccessException("Solo Admin e PowerUser possono elaborare i rimborsi.");

        var result = new ShowCancellationResultDTO { CancellationId = cancellationId };

        var (completed, failed) = await ProcessRefundsInternalAsync(cancellationId, actorUserId,
            r => r.Status == RefundStatus.Pending || r.Status == RefundStatus.Failed || r.Status == RefundStatus.Partial);

        result.RefundsCompletedCount = completed;
        result.RefundsFailedCount = failed;

        var remaining = await _db.OrdineRefunds
            .CountAsync(r => r.ShowCancellationId == cancellationId && r.Status == RefundStatus.Pending);
        result.RefundsPendingCount = remaining;

        await _audit.LogAsync("show_refunds_processed", null, actorUserId, null, null, null,
            JsonSerializer.Serialize(new { cancellationId, completed, failed, remaining }));

        return result;
    }

    public async Task<ShowCancellationResultDTO> RetryFailedRefundsAsync(int cancellationId, int actorUserId, UserRole actorRole)
    {
        if (actorRole != UserRole.Admin && actorRole != UserRole.PowerUser)
            throw new UnauthorizedAccessException("Solo Admin e PowerUser possono ritentare i rimborsi falliti.");

        var result = new ShowCancellationResultDTO { CancellationId = cancellationId };

        var (completed, failed) = await ProcessRefundsInternalAsync(cancellationId, actorUserId,
            r => r.Status == RefundStatus.Failed);

        result.RefundsCompletedCount = completed;
        result.RefundsFailedCount = failed;

        await _audit.LogAsync("show_refunds_retry_failed", null, actorUserId, null, null, null,
            JsonSerializer.Serialize(new { cancellationId, completed, failed }));

        return result;
    }

    public async Task<ShowCancellationResultDTO> RetryFailedEmailsAsync(int cancellationId, int actorUserId, UserRole actorRole)
    {
        if (actorRole != UserRole.Admin && actorRole != UserRole.PowerUser)
            throw new UnauthorizedAccessException("Solo Admin e PowerUser possono ritentare l\u2019invio delle email.");

        var result = new ShowCancellationResultDTO { CancellationId = cancellationId };

        var refunds = await _db.OrdineRefunds
            .Include(r => r.Ordine!)
                .ThenInclude(o => o.Biglietti)
            .Include(r => r.Ordine!)
                .ThenInclude(o => o.User)
            .Include(r => r.Ordine!)
                .ThenInclude(o => o.Show!)
                    .ThenInclude(s => s.Film)
            .Include(r => r.Ordine!)
                .ThenInclude(o => o.Show!)
                    .ThenInclude(s => s.Cinema)
            .Include(r => r.Ordine!)
                .ThenInclude(o => o.Show!)
                    .ThenInclude(s => s.Sala)
            .Where(r => r.ShowCancellationId == cancellationId
                && r.EmailSentAtUtc == null
                && r.EmailLastError != null)
            .ToListAsync();

        if (refunds.Count == 0)
        {
            await _audit.LogAsync("show_emails_retry_none", null, actorUserId, null, null, null,
                JsonSerializer.Serialize(new { cancellationId }));
            return result;
        }

        var cancellation = await _db.ShowCancellations
            .Include(sc => sc.Show!)
                .ThenInclude(s => s.Film)
            .Include(sc => sc.Show!)
                .ThenInclude(s => s.Cinema)
            .Include(sc => sc.Show!)
                .ThenInclude(s => s.Sala)
            .FirstOrDefaultAsync(sc => sc.Id == cancellationId);

        var now = DateTime.UtcNow;
        int sent = 0;
        int failed = 0;

        foreach (var refund in refunds)
        {
            var ordine = refund.Ordine;
            if (ordine?.User == null)
                continue;
            if (ordine.User.AnonymizedAtUtc != null)
                continue;

            try
            {
                var emailDto = BuildCancellationEmailDto(ordine, cancellation, now);
                var emailResult = await _email.SendShowCancellationAsync(emailDto);

                refund.EmailRetryCount++;
                if (emailResult.Success)
                {
                    refund.EmailSentAtUtc = now;
                    refund.EmailLastError = null;
                    sent++;
                }
                else
                {
                    refund.EmailLastError = emailResult.ErrorMessage;
                    failed++;
                }
            }
            catch (Exception ex)
            {
                refund.EmailRetryCount++;
                refund.EmailLastError = ex.Message;
                failed++;
            }
        }

        await _db.SaveChangesAsync();

        result.EmailsSentCount = sent;
        result.EmailsFailedCount = failed;

        await _audit.LogAsync("show_emails_retry_completed", null, actorUserId, null, null, null,
            JsonSerializer.Serialize(new { cancellationId, sent, failed }));

        return result;
    }

    public async Task<ShowCancellationDetailDTO?> GetCancellationAsync(int cancellationId)
    {
        var cancellation = await _db.ShowCancellations
            .Include(sc => sc.Show!)
                .ThenInclude(s => s.Film)
            .Include(sc => sc.Show!)
                .ThenInclude(s => s.Cinema)
            .Include(sc => sc.CancelledByUser)
            .Include(sc => sc.Refunds)
                .ThenInclude(r => r.Ordine)
            .Include(sc => sc.Refunds)
                .ThenInclude(r => r.User)
            .Include(sc => sc.ManualReviews)
            .FirstOrDefaultAsync(sc => sc.Id == cancellationId);

        if (cancellation is null)
            return null;

        var detail = new ShowCancellationDetailDTO
        {
            Id = cancellation.Id,
            ShowId = cancellation.ShowId,
            FilmTitolo = cancellation.Show?.Film?.Titolo,
            CinemaNome = cancellation.Show?.Cinema?.Nome,
            CancelledAtUtc = cancellation.CancelledAtUtc,
            CancelledByName = cancellation.CancelledByUser != null
                ? $"{cancellation.CancelledByUser.Nome} {cancellation.CancelledByUser.Cognome}"
                : string.Empty,
            Reason = cancellation.Reason,
            PublicMessage = cancellation.PublicMessage,
            InternalNotes = cancellation.InternalNotes,
            RefundMode = cancellation.RefundMode,
            EmailRequested = cancellation.EmailRequested,
            EmailSubject = cancellation.EmailSubject,
            ManualReviewCount = cancellation.ManualReviews.Count,
            Refunds = cancellation.Refunds.Select(r => new OrdineRefundDTO
            {
                Id = r.Id,
                OrdineId = r.OrdineId,
                CodiceOrdine = r.Ordine?.CodiceOrdine ?? string.Empty,
                UserId = r.UserId,
                UserEmail = r.User?.Email,
                Status = r.Status.ToString(),
                Metodo = r.Metodo,
                ImportoCarta = r.ImportoCarta,
                ImportoCredito = r.ImportoCredito,
                ImportoTotale = r.ImportoTotale,
                StripeRefundId = r.StripeRefundId,
                StripeRefundStatus = r.StripeRefundStatus,
                FailureMessage = r.FailureMessage,
                RetryCount = r.RetryCount,
                CreatedAtUtc = r.CreatedAtUtc,
                CompletedAtUtc = r.CompletedAtUtc,
                LastAttemptAtUtc = r.LastAttemptAtUtc,
                EmailSent = r.EmailSentAtUtc != null,
                EmailLastError = r.EmailLastError,
                EmailRetryCount = r.EmailRetryCount
            }).ToList()
        };

        return detail;
    }

    public async Task<ManualRefundReviewListDTO> GetManualReviewsAsync(
        int? showCancellationId, string? reasonCode, string? status, string? search,
        int page, int pageSize, int actorUserId, UserRole actorRole)
    {
        if (actorRole != UserRole.Admin && actorRole != UserRole.PowerUser)
            throw new UnauthorizedAccessException("Solo Admin e PowerUser possono consultare le revisioni manuali.");

        if (page <= 0) page = 1;
        if (pageSize <= 0) pageSize = 20;
        if (pageSize > 100) pageSize = 100;

        var query = _db.ManualRefundReviews
            .Include(r => r.ShowCancellation!)
                .ThenInclude(sc => sc.Show!)
                    .ThenInclude(s => s.Film)
            .Include(r => r.ShowCancellation!)
                .ThenInclude(sc => sc.Show!)
                    .ThenInclude(s => s.Cinema)
            .Include(r => r.Ordine!)
                .ThenInclude(o => o.Biglietti)
            .Include(r => r.User)
            .Include(r => r.CreatedByUser)
            .Include(r => r.ReviewedByOperator)
            .AsQueryable();

        if (showCancellationId.HasValue)
            query = query.Where(r => r.ShowCancellationId == showCancellationId.Value);

        if (!string.IsNullOrWhiteSpace(reasonCode))
            query = query.Where(r => r.ReasonCode == reasonCode.Trim());

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(r => r.Status == status.Trim());

        if (!string.IsNullOrWhiteSpace(search))
        {
            var normalizedSearch = search.Trim().ToLowerInvariant();
            query = query.Where(r =>
                (r.Ordine != null && r.Ordine.CodiceOrdine.ToLower().Contains(normalizedSearch))
                || (r.User != null && r.User.Email.ToLower().Contains(normalizedSearch))
                || (r.ShowCancellation != null
                    && r.ShowCancellation.Show != null
                    && r.ShowCancellation.Show.Film != null
                    && r.ShowCancellation.Show.Film.Titolo.ToLower().Contains(normalizedSearch)));
        }

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderByDescending(r => r.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var itemDTOs = new List<ManualRefundReviewItemDTO>();
        foreach (var review in items)
        {
            var show = review.ShowCancellation?.Show;
            var ordine = review.Ordine;
            int issuedCount = 0, validatedCount = 0, cancelledCount = 0;

            if (ordine?.Biglietti != null)
            {
                foreach (var b in ordine.Biglietti)
                {
                    switch (b.Stato)
                    {
                        case BigliettoState.Issued: issuedCount++; break;
                        case BigliettoState.Validated: validatedCount++; break;
                        case BigliettoState.Cancelled: cancelledCount++; break;
                    }
                }
            }

            var linkedRefund = await _db.OrdineRefunds
                .FirstOrDefaultAsync(r => r.OrdineId == review.OrdineId);

            itemDTOs.Add(new ManualRefundReviewItemDTO
            {
                ReviewId = review.Id,
                ShowCancellationId = review.ShowCancellationId,
                OrdineId = review.OrdineId,
                CodiceOrdine = ordine?.CodiceOrdine ?? string.Empty,
                UserId = review.UserId,
                UserEmail = review.User?.Email,
                UserNome = review.User != null ? $"{review.User.Nome} {review.User.Cognome}" : null,
                ReasonCode = review.ReasonCode,
                Status = review.Status,
                Resolution = review.Resolution,
                ResolutionNotes = review.ResolutionNotes,
                FilmTitolo = show?.Film?.Titolo,
                CinemaNome = show?.Cinema?.Nome,
                ShowStartAtUtc = show?.StartAtUtc ?? default,
                TicketsIssuedCount = issuedCount,
                TicketsValidatedCount = validatedCount,
                TicketsCancelledCount = cancelledCount,
                CardAmount = ordine?.ImportoCarta ?? 0,
                CreditAmount = ordine?.ImportoCredito ?? 0,
                TotalAmount = ordine?.TotaleLordo ?? 0,
                StripePaymentIntentId = ordine?.StripePaymentIntentId,
                StripeRefundId = linkedRefund?.StripeRefundId,
                StripeRefundStatus = linkedRefund?.StripeRefundStatus,
                FailureMessage = linkedRefund?.FailureMessage,
                EmailSent = linkedRefund?.EmailSentAtUtc != null,
                ReviewedByOperatorId = review.ReviewedByOperatorId,
                ReviewedByOperatorName = review.ReviewedByOperator != null
                    ? $"{review.ReviewedByOperator.Nome} {review.ReviewedByOperator.Cognome}"
                    : null,
                CreatedAtUtc = review.CreatedAtUtc,
                ReviewedAtUtc = review.ReviewedAtUtc
            });
        }

        return new ManualRefundReviewListDTO
        {
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize,
            TotalPages = (int)Math.Ceiling((double)totalCount / pageSize),
            Items = itemDTOs
        };
    }

    public async Task<ManualRefundReviewResultDTO> ResolveManualReviewAsync(
        int reviewId, ResolveManualRefundReviewDTO request, int actorUserId, UserRole actorRole)
    {
        if (actorRole != UserRole.Admin && actorRole != UserRole.PowerUser)
            throw new UnauthorizedAccessException("Solo Admin e PowerUser possono risolvere le revisioni manuali.");

        if (string.IsNullOrWhiteSpace(request.Decision))
            throw new ArgumentException("La decisione \u00e8 obbligatoria.");

        var allowedDecisions = new HashSet<string> { "RefundFullSameMethod", "NoRefund", "Defer" };
        if (!allowedDecisions.Contains(request.Decision))
            throw new ArgumentException($"Decisione non valida. Valori consentiti: {string.Join(", ", allowedDecisions)}");

        if (request.Decision == "NoRefund" && string.IsNullOrWhiteSpace(request.ResolutionNotes))
            throw new ArgumentException("La motivazione è obbligatoria quando si decide di non rimborsare.");

        var review = await _db.ManualRefundReviews
            .Include(r => r.Ordine!)
                .ThenInclude(o => o.Biglietti)
            .Include(r => r.Ordine!)
                .ThenInclude(o => o.User)
            .Include(r => r.Ordine!)
                .ThenInclude(o => o.Show!)
                    .ThenInclude(s => s.Film)
            .Include(r => r.Ordine!)
                .ThenInclude(o => o.Show!)
                    .ThenInclude(s => s.Cinema)
            .Include(r => r.Ordine!)
                .ThenInclude(o => o.Show!)
                    .ThenInclude(s => s.Sala)
            .Include(r => r.ShowCancellation)
            .FirstOrDefaultAsync(r => r.Id == reviewId);

        if (review is null)
            throw new KeyNotFoundException($"Review {reviewId} non trovata.");

        if (review.Status != "Pending")
            throw new InvalidOperationException($"La review {reviewId} \u00e8 gi\u00e0 stata risolta (stato: {review.Status}).");

        var now = DateTime.UtcNow;
        var result = new ManualRefundReviewResultDTO
        {
            ReviewId = reviewId,
            Decision = request.Decision
        };

        if (request.Decision == "Defer")
        {
            review.ResolutionNotes = request.ResolutionNotes;

            await _db.SaveChangesAsync();

            await _audit.LogAsync("manual_review_deferred", review.UserId, actorUserId, null, null, null,
                JsonSerializer.Serialize(new { reviewId, decision = request.Decision }));

            result.RefundStatus = null;
            result.EmailStatus = null;
            result.Warnings.Add("Review rinviata. Sar\u00e0 necessario intervenire in seguito.");
            return result;
        }

            review.ReviewedByUserId = actorUserId;
            review.ReviewedByOperatorId = actorUserId;
            review.ReviewedAtUtc = now;
            review.Resolution = request.Decision;
            review.ResolutionNotes = request.ResolutionNotes;

            if (request.Decision == "RefundFullSameMethod")
            {
                review.Status = "Processing";

                var ordine = review.Ordine;
                if (ordine is null)
                    throw new InvalidOperationException("Ordine non trovato per la review.");

                var existingRefund = await _db.OrdineRefunds
                    .FirstOrDefaultAsync(r => r.OrdineId == ordine.Id);

                if (existingRefund == null)
                {
                    var metodo = ordine.ImportoCarta > 0 && ordine.ImportoCredito > 0 ? "CardAndCredit"
                        : ordine.ImportoCarta > 0 ? "Card"
                        : "Credit";

                    var newRefund = new OrdineRefund
                    {
                        ShowCancellationId = review.ShowCancellationId,
                        OrdineId = ordine.Id,
                        UserId = ordine.UserId,
                        Status = RefundStatus.Pending,
                        Metodo = metodo,
                        ImportoCarta = ordine.ImportoCarta,
                        ImportoCredito = ordine.ImportoCredito,
                        ImportoTotale = ordine.TotaleLordo,
                        StripePaymentIntentId = ordine.StripePaymentIntentId,
                        CreatedAtUtc = now,
                        CreatedByUserId = actorUserId
                    };
                    _db.OrdineRefunds.Add(newRefund);
                    await _db.SaveChangesAsync();

                    foreach (var biglietto in ordine.Biglietti)
                        biglietto.OrdineRefundId = newRefund.Id;

                    await _db.SaveChangesAsync();

                    await ProcessSingleRefundAsync(newRefund, actorUserId);
                    review.Status = newRefund.Status == RefundStatus.Completed ? "Resolved" : "Processing";
                    result.RefundStatus = newRefund.Status.ToString();

                    if (request.SendEmail && ordine.User != null && ordine.User.AnonymizedAtUtc == null)
                    {
                        try
                        {
                            var emailDto = BuildCancellationEmailDto(ordine, review.ShowCancellation, now);
                            if (!string.IsNullOrEmpty(request.ResolutionNotes))
                                emailDto.RefundStatusMessage = request.ResolutionNotes;

                            var emailResult = await _email.SendShowCancellationAsync(emailDto);
                            newRefund.EmailSentAtUtc = emailResult.Success ? now : null;
                            newRefund.EmailLastError = emailResult.Success ? null : emailResult.ErrorMessage;
                            result.EmailStatus = emailResult.Success ? "Sent" : "Failed";
                        }
                        catch (Exception ex)
                        {
                            newRefund.EmailLastError = ex.Message;
                            newRefund.EmailRetryCount++;
                            result.EmailStatus = "Failed";
                            result.Warnings.Add($"Errore invio email: {ex.Message}");
                        }
                    }
                }
                else
                {
                    existingRefund.Status = RefundStatus.Pending;
                    await ProcessSingleRefundAsync(existingRefund, actorUserId);
                    review.Status = existingRefund.Status == RefundStatus.Completed ? "Resolved" : "Processing";
                    result.RefundStatus = existingRefund.Status.ToString();
                }
            }
            else if (request.Decision == "NoRefund")
            {
                review.Status = "Resolved";
                result.RefundStatus = "NoRefund";

                if (request.SendEmail && review.Ordine?.User != null && review.Ordine.User.AnonymizedAtUtc == null)
                {
                    try
                    {
                        var emailDto = BuildCancellationEmailDto(review.Ordine, review.ShowCancellation, now);
                        emailDto.RefundStatusMessage = request.ResolutionNotes ?? "Nessun rimborso";
                        var emailResult = await _email.SendShowCancellationAsync(emailDto);
                        result.EmailStatus = emailResult.Success ? "Sent" : "Failed";
                    }
                    catch (Exception ex)
                    {
                        result.EmailStatus = "Failed";
                        result.Warnings.Add($"Errore invio email: {ex.Message}");
                    }
                }
            }

            await _db.SaveChangesAsync();

            await _audit.LogAsync("manual_review_resolved", review.UserId, actorUserId, null, null, null,
                JsonSerializer.Serialize(new
                {
                    reviewId,
                    ordineId = review.OrdineId,
                    decision = request.Decision,
                    refundStatus = result.RefundStatus,
                    emailStatus = result.EmailStatus
                }));

        return result;
    }

    private async Task<(int completed, int failed)> ProcessRefundsInternalAsync(
        int cancellationId, int actorUserId, Func<OrdineRefund, bool> statusFilter)
    {
        var refunds = await _db.OrdineRefunds
            .Include(r => r.Ordine!)
                .ThenInclude(o => o.User)
            .Where(r => r.ShowCancellationId == cancellationId)
            .ToListAsync();

        var toProcess = refunds.Where(statusFilter).ToList();
        int completed = 0;
        int failed = 0;

        foreach (var refund in toProcess)
        {
            await ProcessSingleRefundAsync(refund, actorUserId);
            if (refund.Status == RefundStatus.Completed)
                completed++;
            else if (refund.Status == RefundStatus.Failed)
                failed++;
        }

        await _db.SaveChangesAsync();
        return (completed, failed);
    }

    private async Task ProcessSingleRefundAsync(OrdineRefund refund, int actorUserId)
    {
        var now = DateTime.UtcNow;
        refund.LastAttemptAtUtc = now;
        refund.RetryCount++;
        refund.Status = RefundStatus.Processing;

        bool cardOk = true;
        bool creditOk = true;

        if (refund.ImportoCarta > 0 && string.IsNullOrEmpty(refund.StripePaymentIntentId) && !string.IsNullOrEmpty(refund.Ordine?.StripeCheckoutSessionId))
        {
            try
            {
                var session = await _stripe.GetCheckoutSessionAsync(refund.Ordine.StripeCheckoutSessionId);
                if (!string.IsNullOrWhiteSpace(session.PaymentIntentId))
                    refund.StripePaymentIntentId = session.PaymentIntentId;
            }
            catch (Exception ex)
            {
                refund.FailureMessage = $"Stripe payment intent recovery failed: {ex.Message}";
            }
        }

        if (refund.ImportoCarta > 0 && string.IsNullOrEmpty(refund.StripePaymentIntentId))
        {
            var currentMessage = refund.FailureMessage;
            refund.FailureMessage = string.IsNullOrEmpty(currentMessage)
                ? "Stripe card refund failed: PaymentIntent mancante."
                : $"{currentMessage} | Stripe card refund failed: PaymentIntent mancante.";
            cardOk = false;
        }
        else if (refund.ImportoCarta > 0)
        {
            try
            {
                var stripeRequest = new StripeCreateRefundRequest
                {
                    OrderId = refund.OrdineId,
                    OrderCode = refund.Ordine?.CodiceOrdine ?? string.Empty,
                    UserId = refund.UserId,
                    ShowId = refund.Ordine?.ShowId ?? 0,
                    ShowCancellationId = refund.ShowCancellationId,
                    PaymentIntentId = refund.StripePaymentIntentId!,
                    Amount = refund.ImportoCarta,
                    Currency = "eur"
                };

                var idempotencyKey = $"refund-show-{refund.ShowCancellationId}-order-{refund.OrdineId}-card";

                var stripeResult = await _stripe.CreateRefundAsync(stripeRequest, idempotencyKey);

                refund.StripeRefundId = stripeResult.Id;
                refund.StripeRefundStatus = stripeResult.Status;

                if (!string.IsNullOrEmpty(stripeResult.FailureReason))
                {
                    refund.FailureMessage = stripeResult.FailureReason;
                    cardOk = false;
                }
                else if (!string.Equals(stripeResult.Status, "succeeded", StringComparison.OrdinalIgnoreCase))
                {
                    refund.FailureMessage = $"Stripe refund non ancora completato: stato {stripeResult.Status}.";
                    cardOk = false;
                }
            }
            catch (Exception ex)
            {
                refund.FailureMessage = $"Stripe card refund failed: {ex.Message}";
                cardOk = false;
            }
        }

        if (refund.ImportoCredito > 0)
        {
            try
            {
                var note = $"SHOW_CANCEL_REFUND:{refund.ShowCancellationId}:{refund.OrdineId}";
                var ordine = refund.Ordine;

                var movimento = await _credito.RefundPaidOrderCreditAsync(
                    refund.UserId,
                    refund.OrdineId,
                    refund.ImportoCredito,
                    actorUserId,
                    ordine?.CinemaId,
                    note);

                refund.CreditRefundMovementId = movimento.Id;
            }
            catch (Exception ex)
            {
                var currentMessage = refund.FailureMessage;
                refund.FailureMessage = string.IsNullOrEmpty(currentMessage)
                    ? $"Credit refund failed: {ex.Message}"
                    : $"{currentMessage} | Credit refund failed: {ex.Message}";
                creditOk = false;
            }
        }

        if (cardOk && creditOk)
        {
            refund.Status = RefundStatus.Completed;
            refund.CompletedAtUtc = now;
            refund.ProcessedAtUtc = now;
        }
        else
        {
            refund.Status = RefundStatus.Failed;
            refund.ProcessedAtUtc = now;
        }
    }

    private async Task<(int sent, int failed)> SendCancellationEmailsInternalAsync(
        int cancellationId, Show show, ShowCancellationRequestDTO request, DateTime now)
    {
        int sent = 0;
        int failed = 0;

        var refunds = await _db.OrdineRefunds
            .Include(r => r.Ordine!)
                .ThenInclude(o => o.Biglietti)
            .Include(r => r.Ordine!)
                .ThenInclude(o => o.User)
            .Where(r => r.ShowCancellationId == cancellationId)
            .ToListAsync();

        foreach (var refund in refunds)
        {
            var ordine = refund.Ordine;
            if (ordine?.User == null)
                continue;
            if (ordine.User.AnonymizedAtUtc != null)
                continue;

            try
            {
                var emailDto = new ShowCancellationEmailDTO
                {
                    OrdineId = ordine.Id,
                    CodiceOrdine = ordine.CodiceOrdine,
                    RecipientEmail = ordine.User.Email,
                    RecipientNome = $"{ordine.User.Nome} {ordine.User.Cognome}",
                    FilmTitolo = show.Film?.Titolo ?? string.Empty,
                    CinemaNome = show.Cinema?.Nome ?? string.Empty,
                    SalaNome = show.Sala?.Nome ?? string.Empty,
                    StartAtUtc = show.StartAtUtc,
                    TicketCodes = ordine.Biglietti.Select(b => b.CodiceBiglietto).ToList(),
                    NumeroBiglietti = ordine.NumeroBiglietti,
                    ImportoCarta = ordine.ImportoCarta,
                    ImportoCredito = ordine.ImportoCredito,
                    ImportoTotale = ordine.TotaleLordo,
                    PublicMessage = request.PublicMessage,
                    CustomSubject = request.EmailSubject,
                    CustomBody = request.EmailBody
                };

                var emailResult = await _email.SendShowCancellationAsync(emailDto);

                refund.EmailRetryCount++;
                if (emailResult.Success)
                {
                    refund.EmailSentAtUtc = now;
                    refund.EmailLastError = null;
                    sent++;
                }
                else
                {
                    refund.EmailLastError = emailResult.ErrorMessage;
                    failed++;
                }
            }
            catch (Exception ex)
            {
                refund.EmailRetryCount++;
                refund.EmailLastError = ex.Message;
                failed++;
            }
        }

        await _db.SaveChangesAsync();
        return (sent, failed);
    }

    private static ShowCancellationEmailDTO BuildCancellationEmailDto(Ordine ordine, ShowCancellation? cancellation, DateTime now)
    {
        var show = ordine.Show;
        return new ShowCancellationEmailDTO
        {
            OrdineId = ordine.Id,
            CodiceOrdine = ordine.CodiceOrdine,
            RecipientEmail = ordine.User?.Email ?? string.Empty,
            RecipientNome = ordine.User != null ? $"{ordine.User.Nome} {ordine.User.Cognome}" : null,
            FilmTitolo = show?.Film?.Titolo ?? string.Empty,
            CinemaNome = show?.Cinema?.Nome ?? string.Empty,
            SalaNome = show?.Sala?.Nome ?? string.Empty,
            StartAtUtc = show?.StartAtUtc ?? default,
            TicketCodes = ordine.Biglietti?.Select(b => b.CodiceBiglietto).ToList() ?? new List<string>(),
            NumeroBiglietti = ordine.NumeroBiglietti,
            ImportoCarta = ordine.ImportoCarta,
            ImportoCredito = ordine.ImportoCredito,
            ImportoTotale = ordine.TotaleLordo,
            PublicMessage = cancellation?.PublicMessage,
            CustomSubject = cancellation?.EmailSubject,
            CustomBody = cancellation?.EmailBody
        };
    }
}
