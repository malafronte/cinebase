using FilmAPI.DTO;
using FilmAPI.Model;

namespace FilmAPI.Services;

public interface IUserAdminService
{
    Task<List<UserAdminDTO>> GetAllUsersAsync();
    Task<AdminUserPagedResultDTO> GetUsersPagedAsync(int page, int pageSize, string? search, string? role);
    Task<AdminUserListItemDTO> CreateInviteAsync(CreateAdminUserInviteDTO dto, int requestingUserId, TokenCreationContext context);
    Task SendPasswordSetupAsync(int userId, int requestingUserId, TokenCreationContext context);
    Task<AdminUserListItemDTO?> UpdateUserRoleAsync(int userId, UpdateRuoloDTO dto, int requestingUserId);
    Task<AdminUserSecurityDTO?> GetUserSecurityAsync(int userId);
    Task<List<AdminAssignableRoleDTO>> GetAssignableRolesAsync();
    Task<List<CinemaStaffAssignmentDTO>> GetUserCinemaAssignmentsAsync(int userId);
    Task<List<CinemaStaffAssignmentDTO>> UpdateUserCinemaAssignmentsAsync(int userId, CinemaStaffAssignmentsUpdateDTO dto, int requestingUserId);
}
