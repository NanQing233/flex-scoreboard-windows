using FlexScoreboard.Backend.OAuth;

namespace FlexScoreboard.Backend.Tests;

public class OAuthConfigTests
{
    private static string NewTempDir()
    {
        var directory = Path.Combine(Path.GetTempPath(), "flexscoreboard-oauth-config-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }

    [Fact]
    public void Resolve_without_env_or_file_is_not_configured_and_uses_defaults()
    {
        var directory = NewTempDir();
        try
        {
            var missing = Path.Combine(directory, "missing.json");

            var config = OAuthConfig.Resolve(null, null, null, missing, null, null);

            Assert.False(config.IsConfigured);
            Assert.Equal(string.Empty, config.ClientId);
            Assert.Null(config.ClientSecret);
            Assert.False(config.HasClientSecret);
            Assert.Equal(OAuthConfig.DefaultRedirectUri, config.RedirectUri);
            Assert.Equal(OAuthConfig.DefaultBaseUrl, config.BaseUrl);
            Assert.Equal(missing, config.ConfigFile);
            Assert.Equal(OAuthConfig.DefaultTokenFile, config.TokenFile);
            Assert.Null(config.LoadError);
            Assert.Equal("read_player read_user_profile openid profile", config.Scope);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Resolve_reads_client_id_secret_and_redirect_uri_from_json_config_file()
    {
        var directory = NewTempDir();
        try
        {
            var file = Path.Combine(directory, "lxns-oauth.json");
            File.WriteAllText(file, "{\"client_id\":\"file-client\",\"client_secret\":\"file-secret\",\"redirect_uri\":\"http://127.0.0.1:6000/cb\"}");

            var config = OAuthConfig.Resolve(null, null, null, file, null, null);

            Assert.True(config.IsConfigured);
            Assert.Equal("file-client", config.ClientId);
            Assert.Equal("file-secret", config.ClientSecret);
            Assert.True(config.HasClientSecret);
            Assert.Equal("http://127.0.0.1:6000/cb", config.RedirectUri);
            Assert.Equal(file, config.ConfigFile);
            Assert.Null(config.LoadError);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Environment_values_override_config_file_values()
    {
        var directory = NewTempDir();
        try
        {
            var file = Path.Combine(directory, "lxns-oauth.json");
            File.WriteAllText(file, "{\"client_id\":\"file-client\",\"client_secret\":\"file-secret\",\"redirect_uri\":\"http://127.0.0.1:6000/cb\"}");

            var config = OAuthConfig.Resolve(
                " env-client ",
                " env-secret ",
                " http://127.0.0.1:5199/oauth/callback ",
                file,
                "https://oauth.mock/",
                Path.Combine(directory, "custom-tokens.bin"));

            Assert.Equal("env-client", config.ClientId);
            Assert.Equal("env-secret", config.ClientSecret);
            Assert.Equal("http://127.0.0.1:5199/oauth/callback", config.RedirectUri);
            Assert.Equal("https://oauth.mock", config.BaseUrl);
            Assert.Equal(Path.Combine(directory, "custom-tokens.bin"), config.TokenFile);
            Assert.True(config.IsConfigured);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Environment_only_configuration_works_without_a_config_file()
    {
        var directory = NewTempDir();
        try
        {
            var config = OAuthConfig.Resolve("env-client", null, null, Path.Combine(directory, "missing.json"), null, null);

            Assert.True(config.IsConfigured);
            Assert.Equal("env-client", config.ClientId);
            Assert.Null(config.ClientSecret);
            Assert.Equal(OAuthConfig.DefaultRedirectUri, config.RedirectUri);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Theory]
    [InlineData("{\"client_id\":\"broken\",")]
    [InlineData("{\"client_secret\":\"super-secret-file-value\",}")]
    [InlineData("not json at all")]
    public void Malformed_config_file_sets_a_safe_load_error_without_echoing_content(string content)
    {
        var directory = NewTempDir();
        try
        {
            var file = Path.Combine(directory, "lxns-oauth.json");
            File.WriteAllText(file, content);

            var config = OAuthConfig.Resolve(null, null, null, file, null, null);

            Assert.False(config.IsConfigured);
            Assert.NotNull(config.LoadError);
            Assert.Contains("格式不正确", config.LoadError);
            Assert.DoesNotContain("super-secret-file-value", config.LoadError);
            Assert.DoesNotContain("broken", config.LoadError);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Invalid_base_url_or_redirect_uri_sets_a_safe_load_error()
    {
        var directory = NewTempDir();
        try
        {
            var missing = Path.Combine(directory, "missing.json");

            var badBase = OAuthConfig.Resolve("client", null, null, missing, "ftp://bad-host", null);
            Assert.False(badBase.IsConfigured);
            Assert.Contains("LXNS_OAUTH_BASE_URL", badBase.LoadError);

            var badRedirect = OAuthConfig.Resolve("client", null, "not-a-url", missing, "https://oauth.test", null);
            Assert.False(badRedirect.IsConfigured);
            Assert.Contains("回调地址", badRedirect.LoadError);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Constants_match_the_documented_oauth_endpoints_and_scopes()
    {
        Assert.Equal(@"C:\secrets\lxns-oauth.json", OAuthConfig.DefaultConfigFile);
        Assert.Equal("http://127.0.0.1:5188/oauth/callback", OAuthConfig.DefaultRedirectUri);
        Assert.Equal("https://maimai.lxns.net", OAuthConfig.DefaultBaseUrl);
        Assert.Equal("/api/v0/oauth/token", OAuthConfig.TokenPath);
        Assert.Equal("/oauth/authorize", OAuthConfig.AuthorizePath);
        Assert.Contains("read_player", OAuthConfig.DefaultScope);
        Assert.Contains("read_user_profile", OAuthConfig.DefaultScope);
        Assert.DoesNotContain("write_player", OAuthConfig.DefaultScope);
        Assert.DoesNotContain("read_user_token", OAuthConfig.DefaultScope);
        Assert.EndsWith(Path.Combine("FlexScoreboard", "oauth-tokens.bin"), OAuthConfig.DefaultTokenFile);

        Assert.Equal("LXNS_OAUTH_CLIENT_ID", OAuthConfig.ClientIdEnvironmentVariable);
        Assert.Equal("LXNS_OAUTH_CLIENT_SECRET", OAuthConfig.ClientSecretEnvironmentVariable);
        Assert.Equal("LXNS_OAUTH_REDIRECT_URI", OAuthConfig.RedirectUriEnvironmentVariable);
        Assert.Equal("LXNS_OAUTH_CONFIG_FILE", OAuthConfig.ConfigFileEnvironmentVariable);
        Assert.Equal("LXNS_OAUTH_BASE_URL", OAuthConfig.BaseUrlEnvironmentVariable);
        Assert.Equal("LXNS_OAUTH_TOKEN_FILE", OAuthConfig.TokenFileEnvironmentVariable);
    }

    [Fact]
    public void Error_shapes_have_expected_status_and_codes()
    {
        Assert.Equal((400, "oauth_not_configured"), (OAuthErrors.NotConfigured().StatusCode, OAuthErrors.NotConfigured().Code));
        Assert.Contains("C:\\secrets\\lxns-oauth.json", OAuthErrors.NotConfigured().Message);
        Assert.Contains("client_id", OAuthErrors.NotConfigured().Message);
        Assert.Contains("client_secret", OAuthErrors.NotConfigured().Message);
        Assert.Contains("http://127.0.0.1:5188/oauth/callback", OAuthErrors.NotConfigured().Message);
        Assert.Equal((401, "oauth_required"), (OAuthErrors.Required().StatusCode, OAuthErrors.Required().Code));
        Assert.Equal("登录已失效，请重新登录", OAuthErrors.Required().Message);
        Assert.Equal((403, "oauth_forbidden"), (OAuthErrors.Forbidden().StatusCode, OAuthErrors.Forbidden().Code));
        Assert.Equal((502, "oauth_upstream_error"), (OAuthErrors.Upstream().StatusCode, OAuthErrors.Upstream().Code));
        Assert.Equal((404, "oauth_player_not_bound"), (OAuthErrors.PlayerNotBound("maimai").StatusCode, OAuthErrors.PlayerNotBound("maimai").Code));
        Assert.Contains("舞萌 DX", OAuthErrors.PlayerNotBound("maimai").Message);
        Assert.Contains("中二节奏", OAuthErrors.PlayerNotBound("chunithm").Message);
        Assert.Equal((400, "oauth_state_missing"), (OAuthErrors.StateMissing().StatusCode, OAuthErrors.StateMissing().Code));
        Assert.Equal((400, "oauth_exchange_failed"), (OAuthErrors.ExchangeFailed().StatusCode, OAuthErrors.ExchangeFailed().Code));
        Assert.Equal((500, "oauth_storage_error"), (OAuthErrors.Storage().StatusCode, OAuthErrors.Storage().Code));
    }
}
