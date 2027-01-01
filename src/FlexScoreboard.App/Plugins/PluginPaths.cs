namespace FlexScoreboard.Plugins;

/// <summary>
/// Plugin files live in user data, not under the MSIX install folder. Host updates therefore
/// replace the app payload without touching installed plugins or their saved settings.
/// </summary>
public static class PluginPaths
{
    public static string DataRoot
    {
        get
        {
            var overridden = Environment.GetEnvironmentVariable("FLEXSCOREBOARD_PLUGIN_DATA");
            if (!string.IsNullOrWhiteSpace(overridden)) return overridden;
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "FlexScoreboard");
        }
    }

    public static string PluginsRoot => Path.Combine(DataRoot, "Plugins");
    public static string SettingsFile => Path.Combine(DataRoot, "plugin-settings.json");
    public static string StagingRoot => Path.Combine(DataRoot, "PluginStaging");

    public static string EnsurePluginsRoot()
    {
        Directory.CreateDirectory(PluginsRoot);
        return PluginsRoot;
    }
}
