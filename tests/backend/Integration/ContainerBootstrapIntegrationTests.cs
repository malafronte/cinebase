using System.Net;
using System.Reflection;
using FilmAPI.Data;
using FilmAPI.Services;
using Microsoft.Extensions.DependencyInjection;

namespace FilmAPI.Tests.Integration;

public class ContainerBootstrapIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public ContainerBootstrapIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task CTB1_Readiness_ReturnsOk_WhenDatabaseIsAvailable()
    {
        await _factory.ResetDatabaseAsync();

        var client = _factory.CreateClient();
        var response = await client.GetAsync("/api/health/ready");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json; charset=utf-8", response.Content.Headers.ContentType?.ToString());
        var payload = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"status\":\"ok\"", payload, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CTB2_Readiness_ReturnsServiceUnavailable_WhenBootstrapStateIsNotReady()
    {
        await _factory.ResetDatabaseAsync();

        using var isolatedFactory = _factory.WithWebHostBuilder(_ => { });
        var bootstrapState = isolatedFactory.Services.GetRequiredService<BackendBootstrapState>();
        SetBootstrapState(bootstrapState, isReady: false);

        var client = isolatedFactory.CreateClient();
        var response = await client.GetAsync("/api/health/ready");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    private static void SetBootstrapState(BackendBootstrapState state, bool isReady)
    {
        var field = typeof(BackendBootstrapState).GetField("_isReady", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field!.SetValue(state, isReady ? 1 : 0);
    }
}
