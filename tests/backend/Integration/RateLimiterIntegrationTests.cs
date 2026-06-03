using System.Net;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace FilmAPI.Tests.Integration;

public class TightRateLimitWebApplicationFactory : CustomWebApplicationFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        builder.ConfigureAppConfiguration((context, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["LOGIN_RATE_LIMIT_PERMITS"] = "6",
                ["LOGIN_RATE_LIMIT_WINDOW_SECONDS"] = "60",
                ["FORGOT_PASSWORD_RATE_LIMIT_PERMITS"] = "3",
                ["FORGOT_PASSWORD_RATE_LIMIT_WINDOW_SECONDS"] = "60",
            });
        });
    }
}

public class RateLimiterIntegrationTests : IClassFixture<TightRateLimitWebApplicationFactory>
{
    private readonly TightRateLimitWebApplicationFactory _factory;

    private const int LoginPermits = 6;

    public RateLimiterIntegrationTests(TightRateLimitWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private static StringContent LoginBody(string email, string deviceId = "rl-test")
    {
        return new StringContent(
            $"{{\"email\":\"{email}\",\"password\":\"wrong\",\"deviceId\":\"{deviceId}\"}}",
            Encoding.UTF8,
            "application/json");
    }

    private static StringContent LoginBodyNoEmail()
    {
        return new StringContent(
            """{"password":"wrong","deviceId":"rl-anon"}""",
            Encoding.UTF8,
            "application/json");
    }

    private static StringContent ForgotPasswordBody(string email)
    {
        return new StringContent(
            $"{{\"email\":\"{email}\"}}",
            Encoding.UTF8,
            "application/json");
    }

    private static void AddXffHeader(HttpRequestMessage req, string ip)
    {
        req.Headers.TryAddWithoutValidation("X-Forwarded-For", ip);
    }

    [Fact]
    public async Task RL1_LoginRateLimit_BlocksAfterPermitLimit_SameEmail()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAnonymousClient();

        for (int i = 0; i < LoginPermits; i++)
        {
            var response = await client.PostAsync("/api/auth/login", LoginBody("r1@test.com"));
            Assert.NotEqual(HttpStatusCode.TooManyRequests, response.StatusCode);
        }

        var blocked = await client.PostAsync("/api/auth/login", LoginBody("r1@test.com"));
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
    }

    [Fact]
    public async Task RL2_DifferentEmail_ResetsCounter()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAnonymousClient();

        for (int i = 0; i < LoginPermits; i++)
            await client.PostAsync("/api/auth/login", LoginBody("r2a@test.com"));

        var blocked = await client.PostAsync("/api/auth/login", LoginBody("r2a@test.com"));
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);

        var allowed = await client.PostAsync("/api/auth/login", LoginBody("r2b@test.com"));
        Assert.NotEqual(HttpStatusCode.TooManyRequests, allowed.StatusCode);
    }

    [Fact]
    public async Task RL3_Response429_HasJsonBodyAndRetryAfterHeader()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAnonymousClient();

        for (int i = 0; i < LoginPermits; i++)
            await client.PostAsync("/api/auth/login", LoginBody("r3@test.com"));

        var response = await client.PostAsync("/api/auth/login", LoginBody("r3@test.com"));
        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Troppi tentativi", body);
        Assert.Contains("Riprova tra", body);

        Assert.True(response.Headers.Contains("Retry-After"));
        var retryAfter = response.Headers.GetValues("Retry-After").FirstOrDefault();
        Assert.NotNull(retryAfter);
        Assert.True(int.TryParse(retryAfter, out var seconds) && seconds > 0);
    }

    [Fact]
    public async Task RL4_ForgotPasswordRateLimit_BlocksAfterPermitLimit()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAnonymousClient();

        for (int i = 0; i < 3; i++)
        {
            var response = await client.PostAsync("/api/auth/forgot-password", ForgotPasswordBody("r4@test.com"));
            Assert.NotEqual(HttpStatusCode.TooManyRequests, response.StatusCode);
        }

        var blocked = await client.PostAsync("/api/auth/forgot-password", ForgotPasswordBody("r4@test.com"));
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
    }

    [Fact]
    public async Task RL5_ForgotPassword_DifferentEmail_ResetsCounter()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAnonymousClient();

        for (int i = 0; i < 3; i++)
            await client.PostAsync("/api/auth/forgot-password", ForgotPasswordBody("r5a@test.com"));

        var blocked = await client.PostAsync("/api/auth/forgot-password", ForgotPasswordBody("r5a@test.com"));
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);

        var allowed = await client.PostAsync("/api/auth/forgot-password", ForgotPasswordBody("r5b@test.com"));
        Assert.NotEqual(HttpStatusCode.TooManyRequests, allowed.StatusCode);
    }

    [Fact]
    public async Task RL6_XForwardedFor_DifferentIp_ResetsCounter()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAnonymousClient();

        for (int i = 0; i < LoginPermits; i++)
        {
            var req = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
            {
                Content = LoginBody("r6@test.com")
            };
            AddXffHeader(req, "10.0.0.1");
            var response = await client.SendAsync(req);
            Assert.NotEqual(HttpStatusCode.TooManyRequests, response.StatusCode);
        }

        {
            var req = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
            {
                Content = LoginBody("r6@test.com")
            };
            AddXffHeader(req, "10.0.0.1");
            var blocked = await client.SendAsync(req);
            Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        }

        {
            var req = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
            {
                Content = LoginBody("r6@test.com")
            };
            AddXffHeader(req, "10.0.0.2");
            var allowed = await client.SendAsync(req);
            Assert.NotEqual(HttpStatusCode.TooManyRequests, allowed.StatusCode);
        }
    }

    [Fact]
    public async Task RL7_NoEmailInJsonBody_FallsBackToAnonymousLimit()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAnonymousClient();

        for (int i = 0; i < 5; i++)
        {
            var response = await client.PostAsync("/api/auth/login", LoginBodyNoEmail());
            Assert.NotEqual(HttpStatusCode.TooManyRequests, response.StatusCode);
        }

        var blocked = await client.PostAsync("/api/auth/login", LoginBodyNoEmail());
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
    }
}
