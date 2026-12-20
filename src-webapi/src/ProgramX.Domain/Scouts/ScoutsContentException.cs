namespace ProgramX.Domain.Scouts;

public enum ScoutsFailureKind
{
    NotConfigured,
    RateLimited,
    Unavailable,
    Timeout,
    InvalidResponse
}

// Messages are fixed, safe strings: upstream payloads and exception text must never reach a response or a log.
public sealed class ScoutsContentException : Exception
{
    public ScoutsContentException(ScoutsFailureKind kind, TimeSpan? retryAfter = null, Exception? inner = null)
        : base(Describe(kind), inner)
    {
        Kind = kind;
        RetryAfter = retryAfter;
    }

    public ScoutsFailureKind Kind { get; }
    public TimeSpan? RetryAfter { get; }

    private static string Describe(ScoutsFailureKind kind) => kind switch
    {
        ScoutsFailureKind.NotConfigured => "The Scouts content source is not configured.",
        ScoutsFailureKind.RateLimited => "The Scouts content source is rate limiting requests.",
        ScoutsFailureKind.Unavailable => "The Scouts content source is unavailable.",
        ScoutsFailureKind.Timeout => "The Scouts content source did not respond in time.",
        _ => "The Scouts content source returned an invalid response."
    };
}

public sealed class ScoutsValidationException : Exception
{
    public ScoutsValidationException(string message) : base(message) { }
}
