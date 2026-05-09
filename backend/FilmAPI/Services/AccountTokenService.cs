using System.Security.Cryptography;
using FilmAPI.Data;
using FilmAPI.DTO;
using FilmAPI.Model;
using Microsoft.EntityFrameworkCore;

namespace FilmAPI.Services;

public class AccountTokenService : IAccountTokenService
{
    private readonly FilmDbContext _context;

    public AccountTokenService(FilmDbContext context)
    {
        _context = context;
    }

    public async Task<string> CreateTokenAsync(int userId, AccountActionTokenPurpose purpose, TimeSpan ttl, int? actorUserId, TokenCreationContext? context)
    {
        await RevokeActiveTokensAsync(userId, purpose);

        var rawBytes = RandomNumberGenerator.GetBytes(32);
        var rawToken = Convert.ToBase64String(rawBytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

        var tokenHash = HashToken(rawToken);

        var entity = new AccountActionToken
        {
            UserId = userId,
            Purpose = purpose,
            TokenHash = tokenHash,
            ExpiresAtUtc = DateTime.UtcNow.Add(ttl),
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = actorUserId,
            RequestIp = context?.RequestIp,
            UserAgent = context?.UserAgent
        };

        _context.AccountActionTokens.Add(entity);
        await _context.SaveChangesAsync();

        return rawToken;
    }

    public async Task<AccountActionToken?> ValidateTokenAsync(string token, AccountActionTokenPurpose purpose)
    {
        if (string.IsNullOrWhiteSpace(token))
            return null;

        var tokenHash = HashToken(token);

        var entity = await _context.AccountActionTokens
            .FirstOrDefaultAsync(t =>
                t.TokenHash == tokenHash &&
                t.Purpose == purpose);

        if (entity is null)
            return null;

        if (entity.UsedAtUtc is not null)
            return null;

        if (entity.RevokedAtUtc is not null)
            return null;

        if (entity.ExpiresAtUtc < DateTime.UtcNow)
            return null;

        return entity;
    }

    public async Task<AccountActionToken?> ConsumeTokenAsync(string token, AccountActionTokenPurpose purpose)
    {
        var entity = await ValidateTokenAsync(token, purpose);
        if (entity is null)
            return null;

        entity.UsedAtUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        return entity;
    }

    public async Task RevokeActiveTokensAsync(int userId, AccountActionTokenPurpose purpose)
    {
        var activeTokens = await _context.AccountActionTokens
            .Where(t =>
                t.UserId == userId &&
                t.Purpose == purpose &&
                t.UsedAtUtc == null &&
                t.RevokedAtUtc == null &&
                t.ExpiresAtUtc > DateTime.UtcNow)
            .ToListAsync();

        var now = DateTime.UtcNow;
        foreach (var token in activeTokens)
        {
            token.RevokedAtUtc = now;
        }

        if (activeTokens.Count > 0)
        {
            await _context.SaveChangesAsync();
        }
    }

    public static string HashToken(string rawToken)
    {
        var hashBytes = SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(hashBytes);
    }
}
