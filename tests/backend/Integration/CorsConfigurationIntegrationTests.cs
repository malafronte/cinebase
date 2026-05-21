using System.Net.Http.Headers;
using FilmAPI.Data;
using FilmAPI.Model;

namespace FilmAPI.Tests.Integration;

public class CorsConfigurationIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public CorsConfigurationIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task CORS1_AllowedOrigin_SimpleApiRequest_ReturnsAllowOrigin_And_Credentials()
    {
        await _factory.ResetDatabaseAsync();

        var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/config/frontend");
        request.Headers.Add("Origin", "http://localhost:5001");

        using var response = await client.SendAsync(request);

        response.EnsureSuccessStatusCode();
        Assert.Equal("http://localhost:5001", GetRequiredHeader(response, "Access-Control-Allow-Origin"));
        Assert.Contains("Authorization", GetRequiredHeader(response, "Access-Control-Expose-Headers"), StringComparison.OrdinalIgnoreCase);
        Assert.Equal("true", GetRequiredHeader(response, "Access-Control-Allow-Credentials"));
    }

    [Fact]
    public async Task CORS2_DisallowedOrigin_SimpleApiRequest_DoesNotReturnAllowOrigin()
    {
        await _factory.ResetDatabaseAsync();

        var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/config/frontend");
        request.Headers.Add("Origin", "https://evil.example");

        using var response = await client.SendAsync(request);

        response.EnsureSuccessStatusCode();
        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task CORS3_AllowedOrigin_PreflightForMediaUpload_AllowsAuthorization_And_ContentType()
    {
        await _factory.ResetDatabaseAsync();

        var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/media/covers");
        request.Headers.Add("Origin", "http://localhost:5001");
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");

        using var response = await client.SendAsync(request);

        Assert.True(response.IsSuccessStatusCode);
        Assert.Equal("http://localhost:5001", GetRequiredHeader(response, "Access-Control-Allow-Origin"));

        var allowedHeaders = GetRequiredHeader(response, "Access-Control-Allow-Headers");
        Assert.Contains("authorization", allowedHeaders, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("content-type", allowedHeaders, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("true", GetRequiredHeader(response, "Access-Control-Allow-Credentials"));
    }

    [Fact]
    public async Task CORS4_DisallowedOrigin_Preflight_DoesNotReturnAllowOrigin()
    {
        await _factory.ResetDatabaseAsync();

        var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/auth/refresh");
        request.Headers.Add("Origin", "https://preview-unauthorized.example");
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");

        using var response = await client.SendAsync(request);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task CORS5_AllowedOrigins_WorkForAuthenticatedFetch_And_MediaUpload()
    {
        await _factory.ResetDatabaseAsync(async db =>
        {
            db.Users.Add(new User
            {
                Id = 1,
                Email = "cors@test.com",
                NormalizedEmail = "CORS@TEST.COM",
                PasswordHash = "hash",
                LocalCredentialsEnabled = true,
                Nome = "Cors",
                Cognome = "User",
                Ruolo = UserRole.User,
                DataRegistrazione = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        });

        var authClient = _factory.CreateUserClient(1);
        using var authRequest = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        authRequest.Headers.Add("Origin", "http://127.0.0.1:5001");
        authRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "test-token");

        using var authResponse = await authClient.SendAsync(authRequest);
        authResponse.EnsureSuccessStatusCode();
        Assert.Equal("http://127.0.0.1:5001", GetRequiredHeader(authResponse, "Access-Control-Allow-Origin"));

        var uploadClient = _factory.CreatePowerUserClient(1);
        uploadClient.DefaultRequestHeaders.Add("Origin", "http://localhost:5001");

        using var content = CreateCoverUploadContent();
        using var uploadResponse = await uploadClient.PostAsync("/api/media/covers", content);

        uploadResponse.EnsureSuccessStatusCode();
        Assert.Equal("http://localhost:5001", GetRequiredHeader(uploadResponse, "Access-Control-Allow-Origin"));
    }

    private static string GetRequiredHeader(HttpResponseMessage response, string name)
    {
        Assert.True(response.Headers.TryGetValues(name, out var values), $"Header '{name}' mancante.");
        return string.Join(",", values);
    }

    private static MultipartFormDataContent CreateCoverUploadContent()
    {
        var content = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent([137, 80, 78, 71]);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        content.Add(fileContent, "file", "cover.png");
        return content;
    }
}
