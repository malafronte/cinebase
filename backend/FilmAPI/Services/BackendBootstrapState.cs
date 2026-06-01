namespace FilmAPI.Services;

internal sealed class BackendBootstrapState
{
    private int _isReady;

    public BackendBootstrapState(bool initiallyReady)
    {
        if (initiallyReady)
        {
            _isReady = 1;
        }
    }

    public bool IsReady => System.Threading.Volatile.Read(ref _isReady) == 1;

    public void MarkReady()
    {
        System.Threading.Interlocked.Exchange(ref _isReady, 1);
    }
}
