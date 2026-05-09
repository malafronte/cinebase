namespace FilmAPI.Services;

public interface IUserSecurityAuditService
{
    Task LogAsync(string eventType, int? userId, int? actorUserId = null, string? provider = null, string? ipAddress = null, string? userAgent = null, string? metadataJson = null);
}
