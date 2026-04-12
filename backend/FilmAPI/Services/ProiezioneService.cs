using FilmAPI.Data;
using FilmAPI.DTO;
using FilmAPI.Model;
using Microsoft.EntityFrameworkCore;

namespace FilmAPI.Services;

public interface IProiezioneService
{
    Task<List<ProiezioneDTO>> GetAllAsync();
    Task<ProiezionePagedResultDTO> GetPagedAsync(int page, int pageSize, string? search);
    Task<ProiezioneDTO?> GetByIdAsync(int id);
    Task<ProiezioneDTO> CreateAsync(ProiezioneCreateDTO dto);
    Task<ProiezioneDTO?> UpdateAsync(int id, ProiezioneUpdateDTO dto);
    Task<bool> DeleteAsync(int id);
}

public class ProiezioneService : IProiezioneService
{
    private readonly FilmDbContext _context;

    public ProiezioneService(FilmDbContext context)
    {
        _context = context;
    }

    public async Task<List<ProiezioneDTO>> GetAllAsync()
    {
        return await _context.Proiezioni
            .Select(p => new ProiezioneDTO
            {
                Id = p.Id,
                CinemaId = p.CinemaId,
                FilmId = p.FilmId,
                Data = p.Data,
                Ora = p.Ora
            })
            .ToListAsync();
    }

    public async Task<ProiezionePagedResultDTO> GetPagedAsync(int page, int pageSize, string? search)
    {
        var normalizedPage = page < 1 ? 1 : page;
        var normalizedPageSize = pageSize < 1 ? 10 : pageSize;

        var query = _context.Proiezioni
            .Include(p => p.Cinema)
            .Include(p => p.Film)
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var likePattern = $"%{search.Trim()}%";
            query = query.Where(p =>
                EF.Functions.Like(p.Id.ToString(), likePattern) ||
                EF.Functions.Like(p.CinemaId.ToString(), likePattern) ||
                EF.Functions.Like(p.FilmId.ToString(), likePattern) ||
                (p.Cinema != null && EF.Functions.Like(p.Cinema.Nome, likePattern)) ||
                (p.Film != null && EF.Functions.Like(p.Film.Titolo, likePattern)));
        }

        var totalCount = await query.CountAsync();
        var totalPages = totalCount == 0
            ? 1
            : (int)Math.Ceiling(totalCount / (double)normalizedPageSize);

        if (normalizedPage > totalPages)
        {
            normalizedPage = totalPages;
        }

        var items = await query
            .OrderBy(p => p.Id)
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .Select(p => new ProiezioneDTO
            {
                Id = p.Id,
                CinemaId = p.CinemaId,
                FilmId = p.FilmId,
                Data = p.Data,
                Ora = p.Ora
            })
            .ToListAsync();

        return new ProiezionePagedResultDTO
        {
            Items = items,
            Page = normalizedPage,
            PageSize = normalizedPageSize,
            TotalCount = totalCount,
            TotalPages = totalPages
        };
    }

    public async Task<ProiezioneDTO?> GetByIdAsync(int id)
    {
        var proiezione = await _context.Proiezioni.FindAsync(id);
        if (proiezione is null) return null;

        return new ProiezioneDTO
        {
            Id = proiezione.Id,
            CinemaId = proiezione.CinemaId,
            FilmId = proiezione.FilmId,
            Data = proiezione.Data,
            Ora = proiezione.Ora
        };
    }

    public async Task<ProiezioneDTO> CreateAsync(ProiezioneCreateDTO dto)
    {
        var film = await _context.Films.FindAsync(dto.FilmId);
        if (film is null)
        {
            throw new ArgumentException("Film non trovato");
        }

        var cinema = await _context.Cinemas.FindAsync(dto.CinemaId);
        if (cinema is null)
        {
            throw new ArgumentException("Cinema non trovato");
        }

        var proiezione = new Proiezione
        {
            CinemaId = dto.CinemaId,
            FilmId = dto.FilmId,
            Data = dto.Data,
            Ora = dto.Ora
        };

        var existing = await _context.Proiezioni
            .AnyAsync(p => p.CinemaId == dto.CinemaId 
                && p.FilmId == dto.FilmId 
                && p.Data == dto.Data 
                && p.Ora == dto.Ora);
        
        if (existing)
        {
            throw new InvalidOperationException("Esiste già una proiezione per questo cinema, film, data e ora");
        }

        _context.Proiezioni.Add(proiezione);
        await _context.SaveChangesAsync();

        return new ProiezioneDTO
        {
            Id = proiezione.Id,
            CinemaId = proiezione.CinemaId,
            FilmId = proiezione.FilmId,
            Data = proiezione.Data,
            Ora = proiezione.Ora
        };
    }

    public async Task<ProiezioneDTO?> UpdateAsync(int id, ProiezioneUpdateDTO dto)
    {
        var proiezione = await _context.Proiezioni.FindAsync(id);
        if (proiezione is null) return null;

        var film = await _context.Films.FindAsync(dto.FilmId);
        if (film is null)
        {
            throw new ArgumentException("Film non trovato");
        }

        var cinema = await _context.Cinemas.FindAsync(dto.CinemaId);
        if (cinema is null)
        {
            throw new ArgumentException("Cinema non trovato");
        }

        proiezione.CinemaId = dto.CinemaId;
        proiezione.FilmId = dto.FilmId;
        proiezione.Data = dto.Data;
        proiezione.Ora = dto.Ora;

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            throw new InvalidOperationException("Esiste già una proiezione per questo cinema, film, data e ora");
        }

        return new ProiezioneDTO
        {
            Id = proiezione.Id,
            CinemaId = proiezione.CinemaId,
            FilmId = proiezione.FilmId,
            Data = proiezione.Data,
            Ora = proiezione.Ora
        };
    }

    public async Task<bool> DeleteAsync(int id)
    {
        var proiezione = await _context.Proiezioni.FindAsync(id);
        if (proiezione is null) return false;

        _context.Proiezioni.Remove(proiezione);
        await _context.SaveChangesAsync();
        return true;
    }
}
