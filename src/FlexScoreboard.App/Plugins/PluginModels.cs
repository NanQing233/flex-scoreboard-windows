using System.Text.Json;
using System.Text.Json.Serialization;

namespace FlexScoreboard.Plugins;

/// <summary>
/// Declarative plugin manifest. Plugin UI runs in WebView2; high-trust plugins can
/// explicitly opt into loading a native extension in the host process.
/// </summary>
public sealed class PluginManifest
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Author { get; set; } = string.Empty;
    public string Homepage { get; set; } = string.Empty;
    public string Icon { get; set; } = string.Empty;
    public string Entry { get; set; } = "index.html";
    public string Runtime { get; set; } = "sandbox";
    public PluginNativeContribution? Native { get; set; }
    public List<string> Scripts { get; set; } = new();
    public PluginContributions Contributions { get; set; } = new();

    [JsonIgnore]
    public string DisplayName => string.IsNullOrWhiteSpace(Name) ? Id : Name;

    public void Normalize()
    {
        Contributions ??= new PluginContributions();
        Contributions.Pages ??= new List<PluginPageContribution>();
        Contributions.OverviewCards ??= new List<PluginOverviewCardContribution>();
        Contributions.Settings ??= new List<PluginSettingContribution>();
        Contributions.Menus ??= new List<PluginMenuContribution>();
        Contributions.Ui ??= new List<PluginUiContribution>();
        Scripts ??= new List<string>();
        Entry = string.IsNullOrWhiteSpace(Entry) ? "index.html" : Entry.Trim();
        Runtime = string.IsNullOrWhiteSpace(Runtime) ? "sandbox" : Runtime.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(Name)) Name = Id;
    }
}

/// <summary>
/// Optional high-trust native hook. Managed assemblies expose a static method
/// (string hook, string payload); unmanaged libraries expose a UTF-8 export.
/// Loading either runs code in the host process, so the marketplace and installer
/// surface a visible warning before installation.
/// </summary>
public sealed class PluginNativeContribution
{
    public string Assembly { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Method { get; set; } = string.Empty;
    public string Library { get; set; } = string.Empty;
    public string Export { get; set; } = string.Empty;
}

public sealed class PluginContributions
{
    public List<PluginPageContribution> Pages { get; set; } = new();
    public List<PluginOverviewCardContribution> OverviewCards { get; set; } = new();
    public List<PluginSettingContribution> Settings { get; set; } = new();
    public List<PluginMenuContribution> Menus { get; set; } = new();
    public List<PluginUiContribution> Ui { get; set; } = new();

    // Preserve extensible contributions when an npm package.json is converted into
    // fsw-plugin.json; otherwise newer rules disappear during installation.
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? AdditionalContributions { get; set; }
}

public sealed class PluginPageContribution
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Entry { get; set; } = "index.html";
    public string Icon { get; set; } = string.Empty;
}

public sealed class PluginOverviewCardContribution
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Entry { get; set; } = "overview.html";
    public string Game { get; set; } = "maimai";
    public string DefaultSize { get; set; } = "medium";
    public bool DefaultVisible { get; set; } = true;
}

public sealed class PluginSettingContribution
{
    public string Key { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Type { get; set; } = "text";
    public JsonElement? DefaultValue { get; set; }
    public string Placeholder { get; set; } = string.Empty;
    public List<PluginSettingOption> Options { get; set; } = new();
}

public sealed class PluginSettingOption
{
    public string Value { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
}

public sealed class PluginMenuContribution
{
    public string Id { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string Location { get; set; } = "plugins";
}

public sealed class PluginUiContribution
{
    public string Id { get; set; } = string.Empty;
    public string Slot { get; set; } = "plugins";
    public string Entry { get; set; } = "ui.html";
}

public sealed record PluginPageRequest(string PluginId, string PageId);

public sealed class InstalledPlugin
{
    public required PluginManifest Manifest { get; init; }
    public required string RootPath { get; init; }
    public string InstallSource { get; init; } = string.Empty;

    [JsonIgnore]
    public string Id => Manifest.Id;
}

public sealed class MarketplacePlugin
{
    public string Source { get; set; } = "github";
    public string PackageName { get; set; } = string.Empty;
    public string RepositoryKey { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Owner { get; set; } = string.Empty;
    public bool IsOfficial { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string AvatarUrl { get; set; } = string.Empty;
    public string DefaultBranch { get; set; } = "main";
    public int Stars { get; set; }
    public string UpdatedAt { get; set; } = string.Empty;
    public List<string> Images { get; set; } = new();
    public bool Installed { get; set; }
    public string RiskLabel { get; set; } = string.Empty;
    public byte[]? IconBytes { get; set; }
}

public sealed class PluginInstallException : Exception
{
    public PluginInstallException(string message, Exception? inner = null) : base(message, inner) { }
}

public sealed class PluginInstallDeclinedException : Exception
{
    public PluginInstallDeclinedException() : base("用户取消安装。") { }
}
