using FilmAPI.DTO;
using FilmAPI.Model;

namespace FilmAPI.Services;

public interface IAccountDeletionService
{
    Task<UserDataExportDTO> ExportUserDataAsync(int userId);
    Task RequestDeletionAsync(int userId, TokenCreationContext context);
    Task ConfirmDeletionAsync(string token, TokenCreationContext context);
    Task AdminDeleteUserAsync(int targetUserId, int requestingUserId, TokenCreationContext context);
    Task<UserDataExportDTO> AdminExportUserDataAsync(int targetUserId, int requestingUserId);
    Task AdminToggleDisableAsync(int targetUserId, int requestingUserId, bool disable);
}
