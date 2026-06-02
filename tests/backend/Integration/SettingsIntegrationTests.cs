using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FilmAPI.DTO;
using FilmAPI.Model;

namespace FilmAPI.Tests.Integration;

public class SettingsIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public SettingsIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task SET1_GetSettings_Admin_ReturnsDefaultSettings()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAdminClient();

        var response = await client.GetAsync("/admin/settings");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<PlatformSettings>();
        Assert.NotNull(payload);
        Assert.Equal(1, payload.Id);
        Assert.True(payload.DefaultBaseTicketPrice > 0);
        Assert.True(payload.DefaultBufferMinutes >= 0);
        Assert.True(payload.VipSurchargePercent >= 0);
        Assert.True(payload.AccessDiscountPercent >= 0);
    }

    [Fact]
    public async Task SET2_PutSettings_Admin_UpdatesAndReturnsSettings()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAdminClient();

        var update = new
        {
            defaultBaseTicketPrice = 12.00m,
            defaultBufferMinutes = 20,
            vipSurchargePercent = 25m,
            accessDiscountPercent = 15m
        };

        var response = await client.PutAsJsonAsync("/admin/settings", update);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<PlatformSettings>();
        Assert.NotNull(payload);
        Assert.Equal(12.00m, payload.DefaultBaseTicketPrice);
        Assert.Equal(20, payload.DefaultBufferMinutes);
        Assert.Equal(25m, payload.VipSurchargePercent);
        Assert.Equal(15m, payload.AccessDiscountPercent);
    }

    [Fact]
    public async Task SET3_PutSettings_WithInvalidPrice_ReturnsBadRequest()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAdminClient();

        var update = new
        {
            defaultBaseTicketPrice = -5m,
            defaultBufferMinutes = 15,
            vipSurchargePercent = 20m,
            accessDiscountPercent = 20m
        };

        var response = await client.PutAsJsonAsync("/admin/settings", update);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task SET4_PutSettings_WithOutOfRangeBuffer_ReturnsBadRequest()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAdminClient();

        var update = new
        {
            defaultBaseTicketPrice = 10m,
            defaultBufferMinutes = 200,
            vipSurchargePercent = 20m,
            accessDiscountPercent = 20m
        };

        var response = await client.PutAsJsonAsync("/admin/settings", update);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task SET5_GetSettings_PowerUser_ReturnsForbidden()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreatePowerUserClient();

        var response = await client.GetAsync("/admin/settings");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task SET6_PutSettings_PowerUser_ReturnsForbidden()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreatePowerUserClient();

        var update = new
        {
            defaultBaseTicketPrice = 10m,
            defaultBufferMinutes = 10,
            vipSurchargePercent = 20m,
            accessDiscountPercent = 20m
        };

        var response = await client.PutAsJsonAsync("/admin/settings", update);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task SET7_GetSettings_Anonymous_ReturnsUnauthorized()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAnonymousClient();

        var response = await client.GetAsync("/admin/settings");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task SET8_GetSettings_User_ReturnsForbidden()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateUserClient();

        var response = await client.GetAsync("/admin/settings");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task SET9_GetSettings_ReturnsPreviouslyUpdatedValues()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAdminClient();

        var update = new
        {
            defaultBaseTicketPrice = 9.99m,
            defaultBufferMinutes = 30,
            vipSurchargePercent = 30m,
            accessDiscountPercent = 10m
        };

        await client.PutAsJsonAsync("/admin/settings", update);

        var response = await client.GetAsync("/admin/settings");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<PlatformSettings>();
        Assert.NotNull(payload);
        Assert.Equal(9.99m, payload.DefaultBaseTicketPrice);
        Assert.Equal(30, payload.DefaultBufferMinutes);
        Assert.Equal(30m, payload.VipSurchargePercent);
        Assert.Equal(10m, payload.AccessDiscountPercent);
    }

    [Fact]
    public async Task SET10_GetSettings_SerializesUpdatedAtUtcWithZuluSuffix()
    {
        await _factory.ResetDatabaseAsync();
        var client = _factory.CreateAdminClient();

        var response = await client.GetAsync("/admin/settings");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(json);

        var updatedAtUtc = document.RootElement.GetProperty("updatedAtUtc").GetString();

        Assert.NotNull(updatedAtUtc);
        Assert.EndsWith("Z", updatedAtUtc, StringComparison.Ordinal);
    }
}
