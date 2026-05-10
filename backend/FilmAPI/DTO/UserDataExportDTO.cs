namespace FilmAPI.DTO;

public class UserDataExportDTO
{
    public UserProfileExportDTO Profile { get; set; } = new();
    public AccountSecurityDTO Security { get; set; } = new();
    public List<OrdineExportDTO> Ordini { get; set; } = new();
    public List<BigliettoExportDTO> Biglietti { get; set; } = new();
    public List<MovimentoCreditoExportDTO> Credito { get; set; } = new();
    public List<ExternalLoginExportDTO> ExternalLogins { get; set; } = new();
    public List<CinemaStaffAssignmentDTO> CinemaStaffAssignments { get; set; } = new();
    public DateTime RichiestoIl { get; set; }
    public string Formato { get; set; } = "JSON";
}

public class UserProfileExportDTO
{
    public int Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string Nome { get; set; } = string.Empty;
    public string Cognome { get; set; } = string.Empty;
    public string? Telefono { get; set; }
    public string Ruolo { get; set; } = string.Empty;
    public DateTime DataRegistrazione { get; set; }
}

public class OrdineExportDTO
{
    public int Id { get; set; }
    public string CodiceOrdine { get; set; } = string.Empty;
    public string Stato { get; set; } = string.Empty;
    public decimal TotaleLordo { get; set; }
    public decimal ImportoCredito { get; set; }
    public decimal ImportoCarta { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public bool IsAnnullato { get; set; }
}

public class BigliettoExportDTO
{
    public int Id { get; set; }
    public string CodiceBiglietto { get; set; } = string.Empty;
    public string FilmTitolo { get; set; } = string.Empty;
    public string CinemaNome { get; set; } = string.Empty;
    public DateTime StartAtUtc { get; set; }
    public string Settore { get; set; } = string.Empty;
    public int Fila { get; set; }
    public int Numero { get; set; }
    public decimal PrezzoTotale { get; set; }
    public string Stato { get; set; } = string.Empty;
    public DateTime? ValidatoAtUtc { get; set; }
}

public class MovimentoCreditoExportDTO
{
    public int Id { get; set; }
    public string Tipo { get; set; } = string.Empty;
    public decimal Importo { get; set; }
    public decimal SaldoPre { get; set; }
    public decimal SaldoPost { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public string? Note { get; set; }
}

public class ExternalLoginExportDTO
{
    public string Provider { get; set; } = string.Empty;
    public string? ProviderTenantId { get; set; }
    public string EmailAtLogin { get; set; } = string.Empty;
    public DateTime LinkedAtUtc { get; set; }
    public DateTime? LastLoginAtUtc { get; set; }
}

public class AccountDeletionConfirmDTO
{
    public string Token { get; set; } = string.Empty;
}

public class AdminToggleDisableDTO
{
    public string? Note { get; set; }
}
