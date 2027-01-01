using FlexScoreboard.Plugins;

public class PluginInstallerRollbackTests
{
    [Fact]
    public void Failed_refresh_restores_old_plugin_and_preserves_new_files()
    {
        var root = Path.Combine(Path.GetTempPath(), "flexscoreboard-rollback-" + Guid.NewGuid().ToString("N"));
        var staging = Path.Combine(root, "staging");
        var final = Path.Combine(root, "installed");
        var prepared = Path.Combine(root, "prepared");
        Directory.CreateDirectory(staging);
        Directory.CreateDirectory(final);
        Directory.CreateDirectory(prepared);
        File.WriteAllText(Path.Combine(final, "version"), "old");
        File.WriteAllText(Path.Combine(prepared, "version"), "new");
        try
        {
            Assert.Throws<InvalidOperationException>(() => PluginInstaller.SwapInstalledPlugin(prepared, final, staging,
                () => throw new InvalidOperationException("refresh failed")));
            Assert.Equal("old", File.ReadAllText(Path.Combine(final, "version")));
            var failed = Assert.Single(Directory.GetDirectories(staging, "failed-install-*"));
            Assert.Equal("new", File.ReadAllText(Path.Combine(failed, "version")));
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public void Failed_restore_reports_and_preserves_old_backup()
    {
        var root = Path.Combine(Path.GetTempPath(), "flexscoreboard-rollback-" + Guid.NewGuid().ToString("N"));
        var staging = Path.Combine(root, "staging");
        var final = Path.Combine(root, "installed");
        var prepared = Path.Combine(root, "prepared");
        Directory.CreateDirectory(staging);
        Directory.CreateDirectory(final);
        Directory.CreateDirectory(prepared);
        File.WriteAllText(Path.Combine(final, "version"), "old");
        try
        {
            var error = Assert.Throws<PluginInstallException>(() => PluginInstaller.SwapInstalledPlugin(prepared, final, staging, () =>
            {
                Directory.Delete(final, recursive: true);
                File.WriteAllText(final, "blocks restore");
                throw new InvalidOperationException("refresh failed");
            }));
            var backup = Assert.Single(Directory.GetDirectories(staging, "backup-*"));
            Assert.Contains(backup, error.Message);
            Assert.Equal("old", File.ReadAllText(Path.Combine(backup, "version")));
        }
        finally { Directory.Delete(root, recursive: true); }
    }
}
