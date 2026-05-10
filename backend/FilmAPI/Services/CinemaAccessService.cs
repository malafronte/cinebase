using FilmAPI.Data;
using FilmAPI.DTO;
using FilmAPI.Model;
using Microsoft.EntityFrameworkCore;

namespace FilmAPI.Services;

public interface ICinemaAccessService
{
    Task<IReadOnlyList<OperationalCinemaDTO>> GetOperationalCinemasAsync(int userId, UserRole role);
    Task<bool> CanValidateTicketsAsync(int userId, UserRole role, int cinemaId);
    Task<bool> CanTopUpCreditAsync(int userId, UserRole role, int cinemaId);
    Task<bool> CanManageShowsAsync(int userId, UserRole role, int cinemaId);
    Task EnsureCanValidateTicketsAsync(int userId, UserRole role, int cinemaId);
    Task EnsureCanTopUpCreditAsync(int userId, UserRole role, int cinemaId);
    Task EnsureCanManageShowsAsync(int userId, UserRole role, int cinemaId);
}

public class CinemaAccessService : ICinemaAccessService
{
    private readonly FilmDbContext _context;

    public CinemaAccessService(FilmDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<OperationalCinemaDTO>> GetOperationalCinemasAsync(int userId, UserRole role)
    {
        if (role == UserRole.Admin || role == UserRole.PowerUser)
        {
            return await _context.Cinemas
                .OrderBy(c => c.Citta).ThenBy(c => c.Nome)
                .Select(c => new OperationalCinemaDTO
                {
                    CinemaId = c.Id,
                    CinemaNome = c.Nome,
                    CinemaCitta = c.Citta,
                    CanValidateTickets = true,
                    CanTopUpCredit = true,
                    CanManageShows = true
                })
                .ToListAsync();
        }

        if (role == UserRole.CinemaStaff)
        {
            return await _context.UserCinemaAssignments
                .Where(a => a.UserId == userId && a.IsActive)
                .Include(a => a.Cinema)
                .OrderBy(a => a.Cinema!.Citta).ThenBy(a => a.Cinema!.Nome)
                .Select(a => new OperationalCinemaDTO
                {
                    CinemaId = a.CinemaId,
                    CinemaNome = a.Cinema!.Nome,
                    CinemaCitta = a.Cinema.Citta,
                    CanValidateTickets = a.CanValidateTickets,
                    CanTopUpCredit = a.CanTopUpCredit,
                    CanManageShows = a.CanManageShows
                })
                .ToListAsync();
        }

        return Array.Empty<OperationalCinemaDTO>();
    }

    public async Task<bool> CanValidateTicketsAsync(int userId, UserRole role, int cinemaId)
    {
        if (role == UserRole.Admin || role == UserRole.PowerUser) return true;
        if (role != UserRole.CinemaStaff) return false;

        return await _context.UserCinemaAssignments
            .AnyAsync(a => a.UserId == userId && a.CinemaId == cinemaId && a.IsActive && a.CanValidateTickets);
    }

    public async Task<bool> CanTopUpCreditAsync(int userId, UserRole role, int cinemaId)
    {
        if (role == UserRole.Admin || role == UserRole.PowerUser) return true;
        if (role != UserRole.CinemaStaff) return false;

        return await _context.UserCinemaAssignments
            .AnyAsync(a => a.UserId == userId && a.CinemaId == cinemaId && a.IsActive && a.CanTopUpCredit);
    }

    public async Task<bool> CanManageShowsAsync(int userId, UserRole role, int cinemaId)
    {
        if (role == UserRole.Admin || role == UserRole.PowerUser) return true;
        if (role != UserRole.CinemaStaff) return false;

        return await _context.UserCinemaAssignments
            .AnyAsync(a => a.UserId == userId && a.CinemaId == cinemaId && a.IsActive && a.CanManageShows);
    }

    public async Task EnsureCanValidateTicketsAsync(int userId, UserRole role, int cinemaId)
    {
        if (!await CanValidateTicketsAsync(userId, role, cinemaId))
            throw new UnauthorizedAccessException("Non sei autorizzato a validare biglietti in questo cinema.");
    }

    public async Task EnsureCanTopUpCreditAsync(int userId, UserRole role, int cinemaId)
    {
        if (!await CanTopUpCreditAsync(userId, role, cinemaId))
            throw new UnauthorizedAccessException("Non sei autorizzato a ricaricare credito in questo cinema.");
    }

    public async Task EnsureCanManageShowsAsync(int userId, UserRole role, int cinemaId)
    {
        if (!await CanManageShowsAsync(userId, role, cinemaId))
            throw new UnauthorizedAccessException("Non sei autorizzato a gestire gli show in questo cinema.");
    }
}
