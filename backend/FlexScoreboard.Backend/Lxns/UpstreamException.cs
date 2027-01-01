namespace FlexScoreboard.Backend.Lxns;

public enum UpstreamFailureKind
{
    Unauthorized,
    Forbidden,
    BadRequest,
    NotFound,
    RateLimited,
    Timeout,
    Network,
    ServerError,
    BadResponse,
}

/// <summary>
/// Sanitized upstream failure. It deliberately carries no raw response body, no URL and no
/// inner exception, so logging/ToString can never leak the developer key or player identifiers.
/// </summary>
public sealed class UpstreamException : Exception
{
    public UpstreamException(UpstreamFailureKind kind, int? statusCode)
        : base($"Upstream request failed: {kind}")
    {
        Kind = kind;
        StatusCode = statusCode;
    }

    public UpstreamFailureKind Kind { get; }

    public int? StatusCode { get; }
}
