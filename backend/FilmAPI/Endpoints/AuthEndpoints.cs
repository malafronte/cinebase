using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using FilmAPI.DTO;
using FilmAPI.Model;
using FilmAPI.Services;

namespace FilmAPI.Endpoints;

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/auth");

        group.MapPost("/register", async (RegisterRequestDTO dto, HttpContext context, IAuthService service) =>
        {
            try
            {
                var tokenContext = new TokenCreationContext(
                    context.Connection.RemoteIpAddress?.ToString(),
                    context.Request.Headers.UserAgent.ToString());

                var result = await service.RegisterAsync(dto, tokenContext);
                return Results.Ok(result);
            }
            catch (InvalidOperationException ex) when (string.Equals(ex.Message, "Email già registrata", StringComparison.Ordinal))
            {
                return Results.Json(new { message = ex.Message }, statusCode: StatusCodes.Status409Conflict);
            }
            catch (InvalidOperationException ex)
            {
                return Results.Json(new { message = ex.Message }, statusCode: StatusCodes.Status400BadRequest);
            }
        }).AllowAnonymous();

        group.MapPost("/login", async (LoginRequestDTO dto, HttpContext context, IAuthService service) =>
        {
            try
            {
                var result = await service.LoginAsync(dto);
                AuthCookieService.AppendRefreshTokenCookie(context, result.RefreshToken, result.ExpiresAt);
                return Results.Ok(result);
            }
            catch (EmailVerificationRequiredException ex)
            {
                return Results.Json(new { message = ex.Message, code = "email_verification_required" }, statusCode: StatusCodes.Status403Forbidden);
            }
            catch (UnauthorizedAccessException)
            {
                return Results.Unauthorized();
            }
        }).AllowAnonymous().RequireRateLimiting("LoginRateLimit");

        group.MapPost("/email-verification/confirm", async (EmailVerificationConfirmDTO dto, HttpContext context, IAuthService service) =>
        {
            try
            {
                var tokenContext = new TokenCreationContext(
                    context.Connection.RemoteIpAddress?.ToString(),
                    context.Request.Headers.UserAgent.ToString());

                await service.VerifyEmailAsync(dto.Token, tokenContext);
                return Results.Ok(new { message = "Email verificata con successo. Ora puoi accedere." });
            }
            catch (InvalidOperationException ex)
            {
                return Results.Json(new { message = ex.Message }, statusCode: StatusCodes.Status400BadRequest);
            }
        }).AllowAnonymous();

        group.MapPost("/email-verification/resend", async (EmailVerificationRequestDTO dto, HttpContext context, IAuthService service) =>
        {
            var tokenContext = new TokenCreationContext(
                context.Connection.RemoteIpAddress?.ToString(),
                context.Request.Headers.UserAgent.ToString());

            await service.ResendEmailVerificationAsync(dto.Email, tokenContext);
            return Results.Ok(new { message = "Se l'indirizzo è associato a un account non ancora verificato, riceverai un nuovo link di conferma." });
        }).AllowAnonymous().RequireRateLimiting("ForgotPasswordRateLimit");

        group.MapPost("/refresh", async (RefreshTokenRequestDTO dto, HttpContext context, IAuthService service) =>
        {
            if (!AuthRequestGuard.HasAllowedOriginOrReferer(context))
            {
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            var refreshToken = AuthCookieService.ReadRefreshToken(context) ?? dto.RefreshToken;
            if (string.IsNullOrWhiteSpace(refreshToken))
            {
                return Results.Unauthorized();
            }

            try
            {
                var result = await service.RefreshAsync(refreshToken, dto.DeviceId);
                AuthCookieService.AppendRefreshTokenCookie(context, result.RefreshToken, result.ExpiresAt);
                return Results.Ok(result);
            }
            catch (UnauthorizedAccessException)
            {
                AuthCookieService.ExpireRefreshTokenCookie(context);
                return Results.Unauthorized();
            }
        }).AllowAnonymous();

        group.MapPost("/logout", async (RefreshTokenRequestDTO dto, HttpContext context, IAuthService service) =>
        {
            if (!AuthRequestGuard.HasAllowedOriginOrReferer(context))
            {
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            var refreshToken = AuthCookieService.ReadRefreshToken(context) ?? dto.RefreshToken;
            var revoked = await service.LogoutAsync(refreshToken ?? string.Empty, dto.DeviceId);
            AuthCookieService.ExpireRefreshTokenCookie(context);
            return Results.Ok(new { revoked });
        }).AllowAnonymous();

        group.MapGet("/me", async (HttpContext context, IAuthService service) =>
        {
            var userIdClaim = context.User.FindFirst("sub")?.Value
                ?? context.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
                ?? context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out var userId))
            {
                return Results.Unauthorized();
            }

            var userInfo = await service.GetUserByIdAsync(userId);
            return userInfo is null ? Results.Unauthorized() : Results.Ok(userInfo);
        }).RequireAuthorization("Authenticated");

        group.MapPost("/forgot-password", async (ForgotPasswordRequestDTO dto, HttpContext context, IAuthService service) =>
        {
            var tokenContext = new TokenCreationContext(
                context.Connection.RemoteIpAddress?.ToString(),
                context.Request.Headers.UserAgent.ToString());

            await service.ForgotPasswordAsync(dto, tokenContext);
            return Results.Ok(new { message = "Se l'indirizzo è associato a un account, riceverai un link per reimpostare la password." });
        }).AllowAnonymous().RequireRateLimiting("ForgotPasswordRateLimit");

        group.MapPost("/reset-password", async (ResetPasswordRequestDTO dto, HttpContext context, IAuthService service) =>
        {
            try
            {
                var tokenContext = new TokenCreationContext(
                    context.Connection.RemoteIpAddress?.ToString(),
                    context.Request.Headers.UserAgent.ToString());

                await service.ResetPasswordAsync(dto, tokenContext);
                return Results.Ok(new { message = "Password reimpostata con successo." });
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(ex.Message);
            }
        }).AllowAnonymous();

        group.MapPost("/change-password", async (ChangePasswordRequestDTO dto, HttpContext context, IAuthService service) =>
        {
            var userIdClaim = context.User.FindFirst("sub")?.Value
                ?? context.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
                ?? context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out var userId))
                return Results.Unauthorized();

            try
            {
                await service.ChangePasswordAsync(userId, dto);
                return Results.Ok(new { message = "Password modificata con successo. Effettua di nuovo il login." });
            }
            catch (UnauthorizedAccessException)
            {
                return Results.Unauthorized();
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(ex.Message);
            }
        }).RequireAuthorization("Authenticated");

        group.MapPost("/set-password/request", async (HttpContext context, IAuthService service) =>
        {
            var userIdClaim = context.User.FindFirst("sub")?.Value
                ?? context.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
                ?? context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out var userId))
                return Results.Unauthorized();

            try
            {
                var tokenContext = new TokenCreationContext(
                    context.Connection.RemoteIpAddress?.ToString(),
                    context.Request.Headers.UserAgent.ToString());

                await service.RequestSetPasswordAsync(userId, tokenContext);
                return Results.Ok(new { message = "Link per impostare la password inviato via email." });
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(ex.Message);
            }
        }).RequireAuthorization("Authenticated");

        group.MapGet("/security/me", async (HttpContext context, IAuthService service) =>
        {
            var userIdClaim = context.User.FindFirst("sub")?.Value
                ?? context.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
                ?? context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out var userId))
                return Results.Unauthorized();

            try
            {
                var security = await service.GetAccountSecurityAsync(userId);
                return Results.Ok(security);
            }
            catch (InvalidOperationException)
            {
                return Results.Unauthorized();
            }
        }).RequireAuthorization("Authenticated");

        group.MapPost("/me/legal-acceptance", async (HttpContext context, IAuthService service) =>
        {
            var userIdClaim = context.User.FindFirst("sub")?.Value
                ?? context.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
                ?? context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out var userId))
                return Results.Unauthorized();

            try
            {
                await service.AcceptLegalDocumentsAsync(userId);
                return Results.Ok(new { message = "Documenti legali accettati." });
            }
            catch (InvalidOperationException)
            {
                return Results.NotFound();
            }
        }).RequireAuthorization("Authenticated");

        group.MapPost("/me/export", async (HttpContext context, IAccountDeletionService service) =>
        {
            var userId = GetUserIdFromContext(context);
            if (userId == null) return Results.Unauthorized();

            try
            {
                var export = await service.ExportUserDataAsync(userId.Value);
                return Results.Ok(export);
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(ex.Message);
            }
        }).RequireAuthorization("Authenticated");

        group.MapPost("/me/delete/request", async (HttpContext context, IAccountDeletionService service) =>
        {
            var userId = GetUserIdFromContext(context);
            if (userId == null) return Results.Unauthorized();

            try
            {
                var tokenContext = new TokenCreationContext(
                    context.Connection.RemoteIpAddress?.ToString(),
                    context.Request.Headers.UserAgent.ToString());

                await service.RequestDeletionAsync(userId.Value, tokenContext);
                return Results.Ok(new { message = "Ti abbiamo inviato un'email di conferma. Clicca il link per completare la cancellazione." });
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(ex.Message);
            }
        }).RequireAuthorization("Authenticated");

        group.MapPost("/me/delete/confirm", async (AccountDeletionConfirmDTO dto, HttpContext context, IAccountDeletionService service) =>
        {
            try
            {
                var tokenContext = new TokenCreationContext(
                    context.Connection.RemoteIpAddress?.ToString(),
                    context.Request.Headers.UserAgent.ToString());

                await service.ConfirmDeletionAsync(dto.Token, tokenContext);
                return Results.Ok(new { message = "Account cancellato con successo. Grazie per aver usato CineBase." });
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(ex.Message);
            }
        }).AllowAnonymous();

        MapExternalAuthEndpoints(endpoints);
    }

    public static void MapExternalAuthCallbackEndpoints(this IEndpointRouteBuilder endpoints)
    {
        MapGoogleCallbackEndpoint(endpoints, "/auth/external/google/callback");
        MapMicrosoftCallbackEndpoint(endpoints, "/auth/external/microsoft/callback");
    }

    private static void MapExternalAuthEndpoints(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/auth/external");

        group.MapGet("/providers", (IExternalAuthService service) =>
        {
            var providers = service.GetProviders();
            return Results.Ok(providers);
        }).AllowAnonymous();

        group.MapGet("/google/start", async (string? redirect, HttpContext context, IExternalAuthService service) =>
        {
            try
            {
                var tokenContext = new TokenCreationContext(
                    context.Connection.RemoteIpAddress?.ToString(),
                    context.Request.Headers.UserAgent.ToString());

                var authUrl = await service.StartAsync(ExternalLoginProvider.Google, redirect, tokenContext);
                return Results.Redirect(authUrl);
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(ex.Message);
            }
        }).AllowAnonymous();

        MapGoogleCallbackEndpoint(group, "/google/callback");

        group.MapGet("/microsoft/start", async (string? redirect, HttpContext context, IExternalAuthService service) =>
        {
            try
            {
                var tokenContext = new TokenCreationContext(
                    context.Connection.RemoteIpAddress?.ToString(),
                    context.Request.Headers.UserAgent.ToString());

                var authUrl = await service.StartAsync(ExternalLoginProvider.Microsoft, redirect, tokenContext);
                return Results.Redirect(authUrl);
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(ex.Message);
            }
        }).AllowAnonymous();

        MapMicrosoftCallbackEndpoint(group, "/microsoft/callback");

        group.MapPost("/exchange", async (ExternalExchangeRequestDTO dto, HttpContext context, IExternalAuthService service) =>
        {
            try
            {
                var result = await service.ExchangeCodeAsync(dto.Code, dto.DeviceId);
                AuthCookieService.AppendRefreshTokenCookie(context, result.RefreshToken, result.ExpiresAt);
                return Results.Ok(result);
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(ex.Message);
            }
        }).AllowAnonymous();
    }

    private static RouteHandlerBuilder MapGoogleCallbackEndpoint(IEndpointRouteBuilder endpoints, string routePattern)
    {
        return endpoints.MapGet(routePattern, async (string code, string state, IExternalAuthService service) =>
        {
            try
            {
                var result = await service.HandleCallbackAsync(ExternalLoginProvider.Google, code, state);
                return Results.Redirect(result.RedirectUrl);
            }
            catch (InvalidOperationException ex)
            {
                return Results.Redirect(FrontendEnvironment.BuildFrontendUrl($"/accedi?error={Uri.EscapeDataString(ex.Message)}"));
            }
        }).AllowAnonymous();
    }

    private static RouteHandlerBuilder MapMicrosoftCallbackEndpoint(IEndpointRouteBuilder endpoints, string routePattern)
    {
        return endpoints.MapGet(routePattern, async (string code, string state, IExternalAuthService service) =>
        {
            try
            {
                var result = await service.HandleCallbackAsync(ExternalLoginProvider.Microsoft, code, state);
                return Results.Redirect(result.RedirectUrl);
            }
            catch (InvalidOperationException ex)
            {
                return Results.Redirect(FrontendEnvironment.BuildFrontendUrl($"/accedi?error={Uri.EscapeDataString(ex.Message)}"));
            }
        }).AllowAnonymous();
    }

    private static int? GetUserIdFromContext(HttpContext context)
    {
        var userIdClaim = context.User.FindFirst("sub")?.Value
            ?? context.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
            ?? context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out var userId))
            return null;

        return userId;
    }
}
