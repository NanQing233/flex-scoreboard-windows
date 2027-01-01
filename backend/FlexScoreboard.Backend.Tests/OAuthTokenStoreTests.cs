using System.Text;
using FlexScoreboard.Backend.OAuth;

namespace FlexScoreboard.Backend.Tests;

public class OAuthTokenStoreTests
{
    private static OAuthTokenState NewState() => new()
    {
        AccessToken = "access-token-value-1",
        RefreshToken = "refresh-token-value-1",
        ExpiresAt = new DateTimeOffset(2026, 12, 20, 1, 0, 0, TimeSpan.Zero),
        Scope = "read_player read_user_profile openid profile",
        TokenType = "Bearer",
        User = new OAuthUserInfo("123", "测试用户", "user@example.test", true, "user"),
    };

    [Fact]
    public void Save_encrypts_through_the_protector_and_Load_round_trips()
    {
        using var env = new OAuthTestEnv();
        var protector = new FakeTokenProtector();
        var store = new OAuthTokenStore(env.Config, protector);
        var state = NewState();

        store.Save(state);

        Assert.True(File.Exists(env.TokenFile));
        Assert.Equal(1, protector.ProtectCalls);
        Assert.DoesNotContain("access-token-value-1", Encoding.UTF8.GetString(File.ReadAllBytes(env.TokenFile)));
        Assert.DoesNotContain("refresh-token-value-1", Encoding.UTF8.GetString(File.ReadAllBytes(env.TokenFile)));
        Assert.Empty(Directory.GetFiles(env.Directory, "*.tmp-*"));

        var loaded = store.Load();

        Assert.Equal(1, protector.UnprotectCalls);
        Assert.NotNull(loaded);
        Assert.Equal(state.AccessToken, loaded!.AccessToken);
        Assert.Equal(state.RefreshToken, loaded.RefreshToken);
        Assert.Equal(state.ExpiresAt, loaded.ExpiresAt);
        Assert.Equal(state.Scope, loaded.Scope);
        Assert.Equal(state.TokenType, loaded.TokenType);
        Assert.Equal(state.User, loaded.User);
    }

    [Fact]
    public void Missing_empty_and_corrupt_files_load_as_not_logged_in_without_throwing()
    {
        using var env = new OAuthTestEnv();
        var store = new OAuthTokenStore(env.Config, new FakeTokenProtector());

        Assert.Null(store.Load());

        File.WriteAllBytes(env.TokenFile, Array.Empty<byte>());
        Assert.Null(store.Load());

        File.WriteAllBytes(env.TokenFile, new byte[] { 1, 2, 3, 4, 5 });
        Assert.Null(store.Load());

        // Plain JSON without the protector transform is not valid ciphertext for this protector.
        File.WriteAllText(env.TokenFile, "{\"accessToken\":\"a\",\"refreshToken\":\"r\"}");
        Assert.Null(store.Load());
    }

    [Fact]
    public void Incomplete_token_state_is_not_accepted()
    {
        using var env = new OAuthTestEnv();
        var protector = new FakeTokenProtector();
        var store = new OAuthTokenStore(env.Config, protector);

        File.WriteAllBytes(env.TokenFile, protector.Protect(Encoding.UTF8.GetBytes("{\"accessToken\":\"\",\"refreshToken\":\"refresh-1\"}")));
        Assert.Null(store.Load());

        // Access token without a refresh token is still a usable (non-refreshable) session.
        File.WriteAllBytes(env.TokenFile, protector.Protect(Encoding.UTF8.GetBytes("{\"accessToken\":\"access-only\",\"refreshToken\":\"\",\"expiresAt\":\"2026-12-20T01:00:00+00:00\"}")));
        var loaded = store.Load();
        Assert.NotNull(loaded);
        Assert.Equal("access-only", loaded!.AccessToken);
        Assert.Equal(string.Empty, loaded.RefreshToken);
    }

    [Fact]
    public void Clear_deletes_the_file_and_is_idempotent()
    {
        using var env = new OAuthTestEnv();
        var store = new OAuthTokenStore(env.Config, new FakeTokenProtector());
        store.Save(NewState());
        Assert.True(File.Exists(env.TokenFile));

        store.Clear();
        store.Clear();

        Assert.False(File.Exists(env.TokenFile));
        Assert.Null(store.Load());
    }

    [Fact]
    public void Save_creates_the_token_directory_when_missing()
    {
        using var env = new OAuthTestEnv();
        var nested = Path.Combine(env.Directory, "a", "b", "tokens.bin");
        var config = new OAuthConfig
        {
            ClientId = env.Config.ClientId,
            ClientSecret = env.Config.ClientSecret,
            RedirectUri = env.Config.RedirectUri,
            BaseUrl = env.Config.BaseUrl,
            ConfigFile = env.Config.ConfigFile,
            TokenFile = nested,
            Scope = env.Config.Scope,
        };
        var store = new OAuthTokenStore(config, new FakeTokenProtector());

        store.Save(NewState());

        Assert.True(File.Exists(nested));
        Assert.NotNull(store.Load());
    }

    [Fact]
    public void Dpapi_protector_round_trips_and_produces_ciphertext_on_windows()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var protector = new DpapiTokenProtector();
        Assert.Equal("dpapi", protector.Name);
        var plaintext = Encoding.UTF8.GetBytes("dpapi-roundtrip-secret-marker");
        var ciphertext = protector.Protect(plaintext);

        Assert.NotEqual(plaintext, ciphertext);
        Assert.DoesNotContain("dpapi-roundtrip-secret-marker", Encoding.UTF8.GetString(ciphertext));
        Assert.Equal(plaintext, protector.Unprotect(ciphertext));

        using var env = new OAuthTestEnv();
        var store = new OAuthTokenStore(env.Config, protector);
        store.Save(NewState());
        var loaded = store.Load();
        Assert.NotNull(loaded);
        Assert.Equal("access-token-value-1", loaded!.AccessToken);
        Assert.Equal("refresh-token-value-1", loaded.RefreshToken);
        Assert.Equal("测试用户", loaded.User?.Name);
    }
}
