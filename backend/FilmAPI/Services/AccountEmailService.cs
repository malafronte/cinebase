using System.Net;
using System.Text;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using MimeKit;

namespace FilmAPI.Services;

public class AccountEmailService : IAccountEmailService
{
    private readonly ILogger<AccountEmailService> _logger;
    private readonly string? _smtpHost;
    private readonly int _smtpPort;
    private readonly string? _smtpUser;
    private readonly string? _smtpPassword;
    private readonly string? _fromEmail;
    private readonly string? _fromName;
    public AccountEmailService(ILogger<AccountEmailService> logger)
    {
        _logger = logger;
        _smtpHost = ReadSetting("SMTP_HOST");
        _smtpPort = int.TryParse(Environment.GetEnvironmentVariable("SMTP_PORT"), out var port) ? port : 587;
        _smtpUser = ReadSetting("SMTP_USER");
        _smtpPassword = ReadSetting("SMTP_PASSWORD");
        _fromEmail = ReadSetting("SMTP_FROM_EMAIL");
        _fromName = ReadSetting("SMTP_FROM_NAME") ?? "CineBase";
    }

    public Task<EmailSendResult> SendEmailVerificationAsync(string toEmail, string toName, string verificationUrl, CancellationToken cancellationToken = default)
    {
        var subject = "CineBase - Verifica la tua email";
        var title = "Conferma il tuo indirizzo email";
        return SendAccountEmailAsync(toEmail, toName, subject, title, verificationUrl, "Verifica email", cancellationToken);
    }

    public Task<EmailSendResult> SendPasswordResetAsync(string toEmail, string toName, string resetUrl, CancellationToken cancellationToken = default)
    {
        var subject = "CineBase - Recupero password";
        var title = "Recupero password CineBase";
        return SendAccountEmailAsync(toEmail, toName, subject, title, resetUrl, "Reimposta password", cancellationToken);
    }

    public Task<EmailSendResult> SendSetPasswordAsync(string toEmail, string toName, string setupUrl, CancellationToken cancellationToken = default)
    {
        var subject = "CineBase - Imposta la tua password";
        var title = "Imposta la tua password";
        return SendAccountEmailAsync(toEmail, toName, subject, title, setupUrl, "Imposta password", cancellationToken);
    }

    public Task<EmailSendResult> SendAdminInviteAsync(string toEmail, string toName, string inviteUrl, string ruolo, CancellationToken cancellationToken = default)
    {
        var subject = $"CineBase - Invito account {ruolo}";
        var titleHtml = $"<h1 style=\"margin-bottom: 8px;\">Invito account {WebUtility.HtmlEncode(ruolo)} CineBase</h1>";
        var paragraph = $"<p>Sei stato invitato a creare un account {WebUtility.HtmlEncode(ruolo)} su CineBase.</p>";
        return SendAccountEmailCustomAsync(toEmail, toName, subject, titleHtml, paragraph, inviteUrl, "Imposta password e attiva account", cancellationToken);
    }

    public Task<EmailSendResult> SendPasswordChangedAsync(string toEmail, string toName, CancellationToken cancellationToken = default)
    {
        if (!HasCompleteConfiguration())
        {
            return Task.FromResult(new EmailSendResult { Success = false, ErrorMessage = "Configurazione SMTP incompleta." });
        }

        try
        {
            var message = BuildInfoMessage(
                toEmail,
                toName,
                "CineBase - Password modificata",
                "Conferma modifica password",
                $"<p>La tua password è stata modificata con successo.</p><p>Se non hai richiesto questa modifica, contatta immediatamente l'amministratore.</p>");

            return SendAsync(message, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Invio email notifica cambio password fallito per {Email}", toEmail);
            return Task.FromResult(new EmailSendResult { Success = false, ErrorMessage = ex.Message });
        }
    }

    public Task<EmailSendResult> SendAccountDeletionConfirmationAsync(string toEmail, string toName, string confirmationUrl, CancellationToken cancellationToken = default)
    {
        var subject = "CineBase - Conferma cancellazione account";
        var title = "Conferma cancellazione account CineBase";

        if (!HasCompleteConfiguration())
        {
            return Task.FromResult(new EmailSendResult { Success = false, ErrorMessage = "Configurazione SMTP incompleta." });
        }

        try
        {
            var message = BuildInfoMessage(
                toEmail,
                toName,
                subject,
                title,
                $"<p>Hai richiesto la cancellazione del tuo account CineBase.</p>"
                + $"<p>La cancellazione è irreversibile. I tuoi dati personali saranno anonimizzati.</p>"
                + $"<p>I dati delle transazioni (ordini, biglietti, credito) saranno conservati in forma anonima per obblighi fiscali (10 anni).</p>"
                + $"<p style=\"margin: 24px 0;\">"
                + $"  <a href=\"{WebUtility.HtmlEncode(confirmationUrl)}\" style=\"background-color: #dc2626; color: #ffffff; padding: 12px 24px; text-decoration: none; border-radius: 6px; display: inline-block;\">Conferma cancellazione account</a>"
                + $"</p>"
                + $"<p>In alternativa, copia e incolla questo link nel browser:</p>"
                + $"<p style=\"color: #6b7280; word-break: break-all;\">{WebUtility.HtmlEncode(confirmationUrl)}</p>"
                + $"<p style=\"color: #6b7280; font-size: 0.875em;\">Questo link è valido solo per un tempo limitato e può essere usato una sola volta.</p>"
                + $"<p style=\"color: #6b7280; font-size: 0.875em;\">Se non hai richiesto la cancellazione, ignora questa email. Il tuo account rimarrà attivo.</p>");

            return SendAsync(message, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Invio email conferma cancellazione fallito per {Email}", toEmail);
            return Task.FromResult(new EmailSendResult { Success = false, ErrorMessage = ex.Message });
        }
    }

    private async Task<EmailSendResult> SendAccountEmailAsync(string toEmail, string toName, string subject, string title, string actionUrl, string actionLabel, CancellationToken cancellationToken)
    {
        if (!HasCompleteConfiguration())
        {
            return new EmailSendResult { Success = false, ErrorMessage = "Configurazione SMTP incompleta." };
        }

        var encodedName = WebUtility.HtmlEncode(toName);
        var encodedTitle = WebUtility.HtmlEncode(title);
        var encodedUrl = WebUtility.HtmlEncode(actionUrl);
        var encodedLabel = WebUtility.HtmlEncode(actionLabel);

        var htmlBody = $"""
<html>
  <body style="font-family: Arial, sans-serif; color: #111827; line-height: 1.5;">
    <h1 style="margin-bottom: 8px;">{encodedTitle}</h1>
    <p>Ciao {encodedName},</p>
    <p>Usa il pulsante qui sotto per procedere:</p>
    <p style="margin: 24px 0;">
      <a href="{encodedUrl}" style="background-color: #2563eb; color: #ffffff; padding: 12px 24px; text-decoration: none; border-radius: 6px; display: inline-block;">{encodedLabel}</a>
    </p>
    <p>In alternativa, copia e incolla questo link nel browser:</p>
    <p style="color: #6b7280; word-break: break-all;">{encodedUrl}</p>
    <p style="color: #6b7280; font-size: 0.875em;">Questo link è valido solo per un tempo limitato e può essere usato una sola volta.</p>
    <p style="color: #6b7280; font-size: 0.875em;">Se non hai richiesto questa email, puoi ignorarla.</p>
  </body>
</html>
""";

        var textBody = $"""
{title}

Ciao {toName},

Usa il link qui sotto per procedere:
{actionUrl}

Questo link è valido solo per un tempo limitato e può essere usato una sola volta.
Se non hai richiesto questa email, ignorala.
""";

        try
        {
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(_fromName, _fromEmail!));
            message.To.Add(new MailboxAddress(toName, toEmail));
            message.Subject = subject;

            var bodyBuilder = new BodyBuilder
            {
                TextBody = textBody,
                HtmlBody = htmlBody
            };
            message.Body = bodyBuilder.ToMessageBody();

            return await SendAsync(message, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Invio email account fallito per {Email}", toEmail);
            return new EmailSendResult { Success = false, ErrorMessage = ex.Message };
        }
    }

    private async Task<EmailSendResult> SendAccountEmailCustomAsync(string toEmail, string toName, string subject, string titleHtml, string paragraphHtml, string actionUrl, string actionLabel, CancellationToken cancellationToken)
    {
        if (!HasCompleteConfiguration())
        {
            return new EmailSendResult { Success = false, ErrorMessage = "Configurazione SMTP incompleta." };
        }

        var encodedUrl = WebUtility.HtmlEncode(actionUrl);
        var encodedLabel = WebUtility.HtmlEncode(actionLabel);

        var htmlBody = $"""
<html>
  <body style="font-family: Arial, sans-serif; color: #111827; line-height: 1.5;">
    {titleHtml}
    <p>Ciao {WebUtility.HtmlEncode(toName)},</p>
    {paragraphHtml}
    <p style="margin: 24px 0;">
      <a href="{encodedUrl}" style="background-color: #2563eb; color: #ffffff; padding: 12px 24px; text-decoration: none; border-radius: 6px; display: inline-block;">{encodedLabel}</a>
    </p>
    <p>In alternativa, copia e incolla questo link nel browser:</p>
    <p style="color: #6b7280; word-break: break-all;">{encodedUrl}</p>
    <p style="color: #6b7280; font-size: 0.875em;">Questo link è valido solo per un tempo limitato e può essere usato una sola volta.</p>
  </body>
</html>
""";

        var textBody = $"{toName}, usa il link per procedere: {actionUrl}";

        try
        {
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(_fromName, _fromEmail!));
            message.To.Add(new MailboxAddress(toName, toEmail));
            message.Subject = subject;

            var bodyBuilder = new BodyBuilder
            {
                TextBody = textBody,
                HtmlBody = htmlBody
            };
            message.Body = bodyBuilder.ToMessageBody();

            return await SendAsync(message, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Invio email account fallito per {Email}", toEmail);
            return new EmailSendResult { Success = false, ErrorMessage = ex.Message };
        }
    }

    private MimeMessage BuildInfoMessage(string toEmail, string toName, string subject, string title, string bodyHtml)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(_fromName, _fromEmail!));
        message.To.Add(new MailboxAddress(toName, toEmail));
        message.Subject = subject;

        var encodedTitle = WebUtility.HtmlEncode(title);

        var htmlBody = $"""
<html>
  <body style="font-family: Arial, sans-serif; color: #111827; line-height: 1.5;">
    <h1 style="margin-bottom: 8px;">{encodedTitle}</h1>
    <p>Ciao {WebUtility.HtmlEncode(toName)},</p>
    {bodyHtml}
  </body>
</html>
""";

        var bodyBuilder = new BodyBuilder
        {
            TextBody = $"{title}\n\n{bodyHtml}",
            HtmlBody = htmlBody
        };
        message.Body = bodyBuilder.ToMessageBody();

        return message;
    }

    private async Task<EmailSendResult> SendAsync(MimeMessage message, CancellationToken cancellationToken)
    {
        try
        {
            using var client = new SmtpClient();
            await client.ConnectAsync(_smtpHost!, _smtpPort, SecureSocketOptions.StartTls, cancellationToken);
            await client.AuthenticateAsync(_smtpUser!, _smtpPassword!, cancellationToken);
            await client.SendAsync(message, cancellationToken);
            await client.DisconnectAsync(true, cancellationToken);

            return new EmailSendResult
            {
                Success = true,
                SentAtUtc = DateTime.UtcNow
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Invio email SMTP fallito");
            return new EmailSendResult
            {
                Success = false,
                ErrorMessage = ex.Message
            };
        }
    }

    private bool HasCompleteConfiguration()
    {
        return !string.IsNullOrWhiteSpace(_smtpHost)
            && !string.IsNullOrWhiteSpace(_smtpUser)
            && !string.IsNullOrWhiteSpace(_smtpPassword)
            && !string.IsNullOrWhiteSpace(_fromEmail);
    }

    private static string? ReadSetting(string name)
    {
        var value = Environment.GetEnvironmentVariable(name);
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var trimmed = value.Trim();
        return IsPlaceholder(trimmed) ? null : trimmed;
    }

    private static bool IsPlaceholder(string value)
    {
        return value.StartsWith('<') && value.EndsWith('>');
    }
}
