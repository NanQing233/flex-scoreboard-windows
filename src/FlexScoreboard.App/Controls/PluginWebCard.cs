using FlexScoreboard.Plugins;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace FlexScoreboard.Controls;

/// <summary>An HTML overview-card contribution rendered in its own sandboxed WebView2.</summary>
public sealed class PluginWebCard : Grid
{
    private readonly WebView2 _web = new()
    {
        HorizontalAlignment = HorizontalAlignment.Stretch,
        VerticalAlignment = VerticalAlignment.Stretch,
    };

    public PluginWebCard(string pluginId, PluginOverviewCardContribution card)
    {
        Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        MinHeight = 96;
        Children.Add(_web);
        Loaded += async (_, _) =>
        {
            var plugin = PluginManager.Find(pluginId);
            if (plugin is null) return;
            try
            {
                await PluginWebHost.AttachAsync(_web, plugin, card.Entry, "overview:" + card.Id);
            }
            catch (Exception ex)
            {
                App.LogError("PluginOverviewCard", ex);
            }
        };
    }
}

/// <summary>An HTML UI-slot contribution (for example a banner above the plugin page).</summary>
public sealed class PluginWebBanner : Grid
{
    private readonly WebView2 _web = new()
    {
        HorizontalAlignment = HorizontalAlignment.Stretch,
        VerticalAlignment = VerticalAlignment.Stretch,
        MinHeight = 48,
    };

    public PluginWebBanner(string pluginId, PluginUiContribution contribution)
    {
        Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        MinHeight = 48;
        Children.Add(_web);
        Loaded += async (_, _) =>
        {
            var plugin = PluginManager.Find(pluginId);
            if (plugin is null) return;
            try
            {
                await PluginWebHost.AttachAsync(_web, plugin, contribution.Entry, "ui:" + contribution.Slot + ":" + contribution.Id);
            }
            catch (Exception ex)
            {
                App.LogError("PluginUiSlot", ex);
            }
        };
    }
}
