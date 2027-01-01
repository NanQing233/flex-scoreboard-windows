using System.Net;

namespace FlexScoreboard.Backend.Configuration;

/// <summary>Process-local outbound proxy, selected once at backend startup.</summary>
public sealed class BackendProxy : IWebProxy
{
    public const string ModeEnvironmentVariable = "FLEXSCOREBOARD_PROXY_MODE";
    public const string UrlEnvironmentVariable = "FLEXSCOREBOARD_PROXY_URL";

    private readonly IWebProxy? _upstream;

    private BackendProxy(IWebProxy? upstream) => _upstream = upstream;

    public static bool TryCreate(string? mode, string? url, IWebProxy systemProxy, out BackendProxy proxy)
    {
        switch (mode?.Trim().ToLowerInvariant())
        {
            case null:
            case "":
            case "system":
                proxy = new BackendProxy(systemProxy);
                return true;
            case "direct":
                proxy = new BackendProxy(null);
                return true;
            case "custom" when TryParseAddress(url, out var address):
                proxy = new BackendProxy(new WebProxy(address));
                return true;
            default:
                proxy = null!;
                return false;
        }
    }

    private static bool TryParseAddress(string? url, out Uri address)
    {
        address = null!;
        var value = url?.Trim();
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https" or "socks5")
            || uri.HostNameType is not (UriHostNameType.Dns or UriHostNameType.IPv4 or UriHostNameType.IPv6)
            || !uri.IsWellFormedOriginalString() || uri.Port is < 1 or > 65535)
            return false;

        // Check the original authority too: Uri normalizes default ports and dot segments.
        var authority = value.AsSpan(uri.Scheme.Length + 3);
        if (authority.EndsWith('/')) authority = authority[..^1];
        var separator = authority.LastIndexOf(':');
        if (separator <= 0 || authority.ContainsAny("@/?#\\".AsSpan())
            || !ushort.TryParse(authority[(separator + 1)..], out var port) || port != uri.Port)
            return false;

        address = uri;
        return true;
    }

    public ICredentials? Credentials
    {
        get => _upstream?.Credentials;
        set
        {
            if (_upstream is not null) _upstream.Credentials = value;
        }
    }

    public bool IsBypassed(Uri destination)
        => destination.IsLoopback || _upstream is null || _upstream.IsBypassed(destination);

    public Uri? GetProxy(Uri destination)
        => destination.IsLoopback || _upstream is null ? destination : _upstream.GetProxy(destination);
}
