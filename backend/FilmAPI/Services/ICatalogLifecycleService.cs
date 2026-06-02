namespace FilmAPI.Services;

public interface ICatalogLifecycleService
{
    Task<int> PromoteReleasedFilmsAsync(CancellationToken cancellationToken = default);
    Task<int> PublishScheduledShowsAsync(CancellationToken cancellationToken = default);
}
