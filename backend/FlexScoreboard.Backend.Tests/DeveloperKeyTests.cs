using FlexScoreboard.Backend.Configuration;

namespace FlexScoreboard.Backend.Tests;

public class DeveloperKeyTests
{
    private static string NewTempDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), "flexscoreboard-backend-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }

    [Fact]
    public void LoadDeveloperKey_trims_surrounding_whitespace_and_newlines()
    {
        var directory = NewTempDirectory();
        try
        {
            var path = Path.Combine(directory, "test.key");
            File.WriteAllText(path, "  dummy-key-for-tests-123  \r\n");

            Assert.Equal("dummy-key-for-tests-123", LxnsOptions.LoadDeveloperKey(path));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void LoadDeveloperKey_rejects_a_missing_file_with_a_safe_message()
    {
        var directory = NewTempDirectory();
        try
        {
            var path = Path.Combine(directory, "missing.key");

            var exception = Assert.Throws<DeveloperKeyException>(() => LxnsOptions.LoadDeveloperKey(path));

            Assert.Contains("无法读取", exception.Message);
            Assert.Contains("missing.key", exception.Message);
            Assert.DoesNotContain("dummy", exception.Message);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void LoadDeveloperKey_rejects_empty_or_whitespace_only_files()
    {
        var directory = NewTempDirectory();
        try
        {
            var path = Path.Combine(directory, "empty.key");
            File.WriteAllText(path, " \r\n\t ");

            var exception = Assert.Throws<DeveloperKeyException>(() => LxnsOptions.LoadDeveloperKey(path));

            Assert.Contains("为空", exception.Message);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Theory]
    [InlineData("first-line-secret\nsecond-line-secret\n")]
    [InlineData("key-with-inner space")]
    [InlineData("key\twith\ttab")]
    public void LoadDeveloperKey_rejects_multiline_or_embedded_whitespace_without_echoing_content(string content)
    {
        var directory = NewTempDirectory();
        try
        {
            var path = Path.Combine(directory, "bad.key");
            File.WriteAllText(path, content);

            var exception = Assert.Throws<DeveloperKeyException>(() => LxnsOptions.LoadDeveloperKey(path));

            Assert.Contains("格式无效", exception.Message);
            Assert.DoesNotContain("first-line-secret", exception.Message);
            Assert.DoesNotContain("second-line-secret", exception.Message);
            Assert.DoesNotContain("key-with-inner", exception.Message);
            Assert.DoesNotContain("with\ttab", exception.Message);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Key_file_path_prefers_the_configured_value_and_defaults_to_the_secret_file()
    {
        Assert.Equal(@"C:\secrets\lxns-developer.key", LxnsOptions.DefaultKeyFile);
        Assert.Equal(@"C:\secrets\lxns-developer.key", LxnsOptions.ResolveKeyFilePath(null));
        Assert.Equal(@"C:\secrets\lxns-developer.key", LxnsOptions.ResolveKeyFilePath("   "));
        Assert.Equal(@"D:\keys\lxns.key", LxnsOptions.ResolveKeyFilePath("  D:\\keys\\lxns.key  "));
        Assert.Equal("LXNS_API_KEY_FILE", LxnsOptions.KeyFileEnvironmentVariable);
    }

    [Fact]
    public void Listen_url_defaults_to_loopback_5188_and_can_be_overridden()
    {
        var defaultUri = new Uri(LxnsOptions.ResolveListenUrl(null));

        Assert.Equal("http://127.0.0.1:5188", LxnsOptions.DefaultListenUrl);
        Assert.Equal("http://127.0.0.1:5188", LxnsOptions.ResolveListenUrl("  "));
        Assert.Equal(Uri.UriSchemeHttp, defaultUri.Scheme);
        Assert.Equal("127.0.0.1", defaultUri.Host);
        Assert.Equal(5188, defaultUri.Port);
        Assert.True(defaultUri.IsLoopback);
        Assert.NotEqual("0.0.0.0", defaultUri.Host);

        Assert.Equal("http://127.0.0.1:5199", LxnsOptions.ResolveListenUrl(" http://127.0.0.1:5199 "));
        Assert.Equal("FLEXSCOREBOARD_BACKEND_URL", LxnsOptions.ListenUrlEnvironmentVariable);
    }
}
