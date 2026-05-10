using System.ComponentModel.DataAnnotations;

namespace FilmAPI.DTO;

public class CinemaStaffAssignmentDTO
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int CinemaId { get; set; }
    public string CinemaNome { get; set; } = string.Empty;
    public string CinemaCitta { get; set; } = string.Empty;
    public bool CanValidateTickets { get; set; }
    public bool CanTopUpCredit { get; set; }
    public bool CanManageShows { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
    public string? Notes { get; set; }
}

public class CinemaStaffAssignmentUpsertDTO
{
    [Required]
    public int CinemaId { get; set; }

    public bool CanValidateTickets { get; set; }
    public bool CanTopUpCredit { get; set; }
    public bool CanManageShows { get; set; }

    [Required]
    public bool IsActive { get; set; } = true;

    [MaxLength(500)]
    public string? Notes { get; set; }
}

public class CinemaStaffAssignmentsUpdateDTO
{
    [Required]
    public List<CinemaStaffAssignmentUpsertDTO> Assignments { get; set; } = new();
}

public class OperationalCinemaDTO
{
    public int CinemaId { get; set; }
    public string CinemaNome { get; set; } = string.Empty;
    public string CinemaCitta { get; set; } = string.Empty;
    public bool CanValidateTickets { get; set; }
    public bool CanTopUpCredit { get; set; }
    public bool CanManageShows { get; set; }
}

public class StaffOperationalCinemasResponseDTO
{
    public string Ruolo { get; set; } = string.Empty;
    public List<OperationalCinemaDTO> Cinemas { get; set; } = new();
}
