using FlexScoreboard.Backend.OAuth;

namespace FlexScoreboard.Backend.Tests;

public class OAuthHostGuardTests
{
    [Fact]
    public void Standalone_host_without_configured_token_remains_usable()
    {
        Assert.True(OAuthEndpoints.IsAuthorizedHostToken(null, null));
        Assert.True(OAuthEndpoints.IsAuthorizedHostToken(string.Empty, string.Empty));
    }

    [Fact]
    public void Configured_host_token_requires_exact_match()
    {
        const string expected = "host-only-secret";
        Assert.True(OAuthEndpoints.IsAuthorizedHostToken(expected, expected));
        Assert.False(OAuthEndpoints.IsAuthorizedHostToken(expected, null));
        Assert.False(OAuthEndpoints.IsAuthorizedHostToken(expected, "host-only-secre"));
        Assert.False(OAuthEndpoints.IsAuthorizedHostToken(expected, "HOST-ONLY-SECRET"));
    }
}
