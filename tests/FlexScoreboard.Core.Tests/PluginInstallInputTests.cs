using FlexScoreboard.Plugins;

public class PluginInstallInputTests
{
    [Theory]
    [InlineData("fsw-plugin-example")]
    [InlineData("@scope/pkg")]
    [InlineData("fsw-plugin-example@1.2.3")]
    [InlineData("@scope/pkg@1.2.0-beta.1")]
    [InlineData("fsw-plugin-example@latest")]
    [InlineData("npm:fsw-plugin-example")]
    [InlineData("npm:@scope/pkg@1.2.3")]
    public void Npm_package_names_are_recognized(string raw)
    {
        var result = PluginInstaller.ResolveInstallInput(raw, _ => false);
        Assert.Equal(PluginInstallSource.Npm, result.Source);
        Assert.Equal(raw.StartsWith("npm:") ? raw[4..] : raw, result.Value);
    }

    [Theory]
    [InlineData("owner/repo")]
    [InlineData("owner/repo.git")]
    [InlineData("owner/repo/")]
    [InlineData("github:owner/repo")]
    [InlineData("https://github.com/owner/repo")]
    [InlineData("http://github.com/owner/repo/")]
    [InlineData("https://www.github.com/owner/repo?tab=readme")]
    [InlineData("https://github.com/owner/repo.git")]
    [InlineData("git+https://github.com/owner/repo.git")]
    [InlineData("git@github.com:owner/repo.git")]
    [InlineData("ssh://git@github.com/owner/repo.git")]
    [InlineData("github.com/owner/repo")]
    public void GitHub_repository_addresses_are_recognized(string raw)
    {
        var result = PluginInstaller.ResolveInstallInput(raw, _ => false);
        Assert.Equal(PluginInstallSource.GitHub, result.Source);
        Assert.Equal(raw, result.Value);
        Assert.Equal(("owner", "repo"), PluginInstaller.ParseGitHubRepository(raw));
    }

    [Theory]
    [InlineData(@"C:\Plugins\my-plugin")]
    [InlineData("C:/Plugins/my-plugin")]
    [InlineData(@"\\server\share\my-plugin")]
    [InlineData(@".\my-plugin")]
    [InlineData(@"..\my-plugin")]
    [InlineData("./my-plugin")]
    [InlineData("../my-plugin")]
    [InlineData(@"folder\sub-plugin")]
    [InlineData(@"/rooted/plugin")]
    [InlineData(@"%USERPROFILE%\Plugins\my-plugin")]
    [InlineData(@"C:\Plugins\my@plugin")]
    public void Local_directory_shapes_are_recognized_before_npm_and_GitHub(string raw)
    {
        var result = PluginInstaller.ResolveInstallInput(raw, _ => false);
        Assert.Equal(PluginInstallSource.LocalFolder, result.Source);
        Assert.Equal(raw, result.Value);
    }

    [Fact]
    public void Quoted_local_path_from_copy_as_path_is_unquoted()
    {
        var result = PluginInstaller.ResolveInstallInput("\"C:\\Plugins\\my-plugin\"", _ => false);
        Assert.Equal(PluginInstallSource.LocalFolder, result.Source);
        Assert.Equal("C:\\Plugins\\my-plugin", result.Value);
    }

    [Theory]
    [InlineData("file:///C:/Plugins/my-plugin", @"C:\Plugins\my-plugin")]
    [InlineData("file:///C:/Program%20Files/Plugins/my-plugin", @"C:\Program Files\Plugins\my-plugin")]
    public void File_uris_are_converted_to_local_paths(string raw, string expected)
    {
        var result = PluginInstaller.ResolveInstallInput(raw, _ => false);
        Assert.Equal(PluginInstallSource.LocalFolder, result.Source);
        Assert.Equal(Path.GetFullPath(expected), Path.GetFullPath(result.Value));
    }

    [Fact]
    public void Existing_relative_directory_wins_over_npm_and_GitHub_shorthand()
    {
        var npmName = PluginInstaller.ResolveInstallInput("my-local-plugin", _ => true);
        Assert.Equal(PluginInstallSource.LocalFolder, npmName.Source);
        Assert.Equal("my-local-plugin", npmName.Value);

        var shorthand = PluginInstaller.ResolveInstallInput("owner/repo", _ => true);
        Assert.Equal(PluginInstallSource.LocalFolder, shorthand.Source);
        Assert.Equal("owner/repo", shorthand.Value);

        var notOnDisk = PluginInstaller.ResolveInstallInput("my-local-plugin", _ => false);
        Assert.Equal(PluginInstallSource.Npm, notOnDisk.Source);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("hello world")]
    [InlineData("@scope/")]
    [InlineData("owner/repo/extra")]
    [InlineData("https://gitlab.com/owner/repo")]
    [InlineData("ftp://example.com/plugin.tgz")]
    [InlineData("git@gitlab.com:owner/repo.git")]
    public void Unrecognized_input_is_rejected_without_guessing(string raw)
    {
        var error = Assert.Throws<PluginInstallException>(() => PluginInstaller.ResolveInstallInput(raw, _ => false));
        Assert.Contains("请输入插件的包名、GitHub 仓库地址或本地目录路径", error.Message);
    }

    [Fact]
    public void Broken_file_uri_and_incomplete_GitHub_address_report_specific_errors()
    {
        var uriError = Assert.Throws<PluginInstallException>(() => PluginInstaller.ResolveInstallInput("file://", _ => false));
        Assert.Equal("本地目录路径格式不正确。", uriError.Message);

        var githubError = Assert.Throws<PluginInstallException>(() => PluginInstaller.ResolveInstallInput("https://github.com/owner", _ => false));
        Assert.Contains("GitHub 仓库格式应为 owner/repo", githubError.Message);
    }
}
