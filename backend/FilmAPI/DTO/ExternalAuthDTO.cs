using System.ComponentModel.DataAnnotations;

namespace FilmAPI.DTO;

public class ExternalProviderDTO
{
    public string Provider { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string AuthorizationUrl { get; set; } = string.Empty;
}

public class ExternalExchangeRequestDTO
{
    [Required]
    public string Code { get; set; } = string.Empty;

    [MaxLength(128)]
    public string? DeviceId { get; set; }
}
