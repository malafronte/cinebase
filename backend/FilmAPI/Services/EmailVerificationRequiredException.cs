namespace FilmAPI.Services;

public sealed class EmailVerificationRequiredException : Exception
{
    public EmailVerificationRequiredException(string message)
        : base(message)
    {
    }
}
