using System.Net;
using FlexScoreboard.Backend.Configuration;

namespace FlexScoreboard.Backend.Tests;

public class BackendProxyTests
{
    private static readonly WebProxy SystemProxy = new("http://system.invalid:3128", false,
        new[] { @"^https://bypass\.invalid($|/)" });

    [Fact]
    public void Launcher_environment_names_are_stable()
    {
        Assert.Equal("FLEXSCOREBOARD_PROXY_MODE", BackendProxy.ModeEnvironmentVariable);
        Assert.Equal("FLEXSCOREBOARD_PROXY_URL", BackendProxy.UrlEnvironmentVariable);
    }

    [Theory]
    [InlineData(null, null, "https://service.invalid", "system.invalid", 3128)]
    [InlineData("system", null, "https://bypass.invalid", "bypass.invalid", 443)]
    [InlineData("direct", "http://unused.invalid:8080", "https://service.invalid", "service.invalid", 443)]
    [InlineData("custom", "http://proxy.invalid:80", "https://service.invalid", "proxy.invalid", 80)]
    [InlineData("custom", "https://proxy.invalid:443/", "http://service.invalid", "proxy.invalid", 443)]
    [InlineData("custom", "socks5://127.0.0.1:1080", "https://service.invalid", "127.0.0.1", 1080)]
    [InlineData("custom", "http://proxy.invalid:8080", "http://localhost:5188", "localhost", 5188)]
    [InlineData("custom", "http://proxy.invalid:8080", "http://127.0.0.1:5188", "127.0.0.1", 5188)]
    [InlineData("system", null, "http://[::1]:5188", "::1", 5188)]
    public async Task Http_client_selects_the_expected_first_hop(
        string? mode, string? url, string destination, string host, int port)
    {
        Assert.True(BackendProxy.TryCreate(mode, url, SystemProxy, out var proxy));
        var target = new Uri(destination);
        if (mode == "custom" && !target.IsLoopback)
            Assert.Equal(new Uri(url!), proxy.GetProxy(target));

        // Let the real handler decide how to route the request, then stop before DNS or socket I/O.
        DnsEndPoint? firstHop = null;
        using var client = new HttpClient(new SocketsHttpHandler
        {
            Proxy = proxy,
            ConnectCallback = (context, _) =>
            {
                firstHop = context.DnsEndPoint;
                throw new HttpRequestException("Stopped before connecting");
            },
        });
        await Assert.ThrowsAnyAsync<HttpRequestException>(() => client.GetAsync(destination));
        Assert.NotNull(firstHop);
        Assert.Equal(host, firstHop.Host.Trim('[', ']'));
        Assert.Equal(port, firstHop.Port);
    }

    [Theory]
    [InlineData("unknown", "http://localhost:8080")]
    [InlineData("custom", null)]
    [InlineData("custom", "http://localhost")]
    [InlineData("custom", "http://localhost:0")]
    [InlineData("custom", "http://localhost:65536")]
    [InlineData("custom", "socks4://localhost:1080")]
    [InlineData("custom", "https://user:password@localhost:8080")]
    [InlineData("custom", "http://localhost:8080/..")]
    [InlineData("custom", "http://localhost:8080?key=value")]
    [InlineData("custom", "http://localhost:8080#fragment")]
    public void Invalid_configuration_is_rejected(string mode, string? url)
        => Assert.False(BackendProxy.TryCreate(mode, url, SystemProxy, out _));
}
