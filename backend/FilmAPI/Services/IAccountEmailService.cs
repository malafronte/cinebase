namespace FilmAPI.Services;

public interface IAccountEmailService
{
    Task<EmailSendResult> SendEmailVerificationAsync(string toEmail, string toName, string verificationUrl, CancellationToken cancellationToken = default);
    Task<EmailSendResult> SendPasswordResetAsync(string toEmail, string toName, string resetUrl, CancellationToken cancellationToken = default);
    Task<EmailSendResult> SendSetPasswordAsync(string toEmail, string toName, string setupUrl, CancellationToken cancellationToken = default);
    Task<EmailSendResult> SendAdminInviteAsync(string toEmail, string toName, string inviteUrl, string ruolo, CancellationToken cancellationToken = default);
    Task<EmailSendResult> SendPasswordChangedAsync(string toEmail, string toName, CancellationToken cancellationToken = default);
    Task<EmailSendResult> SendAccountDeletionConfirmationAsync(string toEmail, string toName, string confirmationUrl, CancellationToken cancellationToken = default);
}
