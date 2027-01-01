using FlexScoreboard.Plugins;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace FlexScoreboard.Pages;

public sealed partial class PluginHostPage : Page
{
    private PluginPageRequest? _request;
    private bool _loaded;

    public PluginHostPage()
    {
        InitializeComponent();
        Loaded += async (_, _) =>
        {
            if (_loaded) return;
            _loaded = true;
            await AttachAsync();
        };
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _request = e.Parameter as PluginPageRequest;
        _loaded = false;
    }

    private async Task AttachAsync()
    {
        if (_request is null)
        {
            ShowMissing("没有指定插件页面。");
            return;
        }
        var plugin = PluginManager.Find(_request.PluginId);
        var page = plugin?.Manifest.Contributions.Pages.FirstOrDefault(p =>
            string.Equals(p.Id, _request.PageId, StringComparison.OrdinalIgnoreCase));
        if (plugin is null || page is null)
        {
            ShowMissing("这个插件页面不存在，插件可能已被卸载。");
            return;
        }
        TitleText.Text = $"{plugin.Manifest.DisplayName} · {page.Title}";
        try
        {
            await PluginWebHost.AttachAsync(Web, plugin, page.Entry, "page:" + page.Id);
        }
        catch (Exception ex)
        {
            App.LogError("PluginHostPage", ex);
            ShowMissing("插件页面无法加载：" + ex.Message);
        }
    }

    private void ShowMissing(string message)
    {
        Web.Visibility = Visibility.Collapsed;
        MissingText.Text = message;
        MissingText.Visibility = Visibility.Visible;
    }

    private void OnBackClick(object sender, RoutedEventArgs e) => App.Window?.NavigateTo("plugins");
}
