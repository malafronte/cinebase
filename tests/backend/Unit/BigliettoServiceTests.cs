using FilmAPI.Services;

namespace FilmAPI.Tests.Unit;

public class BigliettoServiceTests
{
    [Fact]
    public void U_B1_ResolveValidationBaseUrl_WithAbsoluteValidationUrl_ReturnsConfiguredAbsoluteUrl()
    {
        var result = BigliettoService.ResolveValidationBaseUrl(
            "https://tickets.cinebase.it/admin/biglietti/validazione",
            "https://frontend.cinebase.it");

        result.Should().Be("https://tickets.cinebase.it/admin/biglietti/validazione");
    }

    [Fact]
    public void U_B2_ResolveValidationBaseUrl_WithRelativeValidationUrl_PrependsFrontendBaseUrl()
    {
        var result = BigliettoService.ResolveValidationBaseUrl(
            "/admin/biglietti/validazione",
            "https://frontend.cinebase.it/");

        result.Should().Be("https://frontend.cinebase.it/admin/biglietti/validazione");
    }

    [Fact]
    public void U_B3_ResolveValidationBaseUrl_WhenValidationUrlMissing_UsesFrontendFallback()
    {
        var result = BigliettoService.ResolveValidationBaseUrl(
            null,
            "https://frontend.cinebase.it");

        result.Should().Be("https://frontend.cinebase.it/admin/biglietti/validazione");
    }

    [Fact]
    public void U_B4_ResolveValidationBaseUrl_WithRelativePathWithoutLeadingSlash_NormalizesAgainstFrontendBaseUrl()
    {
        var result = BigliettoService.ResolveValidationBaseUrl(
            "admin/biglietti/validazione",
            "https://frontend.cinebase.it/");

        result.Should().Be("https://frontend.cinebase.it/admin/biglietti/validazione");
    }

    [Fact]
    public void U_B5_ResolveValidationBaseUrl_WhenEverythingMissing_UsesLocalhostFallback()
    {
        var result = BigliettoService.ResolveValidationBaseUrl(null, null);

        result.Should().Be("http://localhost:5001/admin/biglietti/validazione");
    }
}
