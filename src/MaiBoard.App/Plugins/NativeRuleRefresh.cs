using Microsoft.UI.Xaml;

namespace MaiBoard.Plugins;

internal static class NativeRuleRefresh
{
    public static void Attach(FrameworkElement page, Action render)
    {
        var loaded = false;
        void Changed() => page.DispatcherQueue.TryEnqueue(() =>
        {
            if (loaded) render();
        });
        page.Loaded += (_, _) =>
        {
            loaded = true;
            PluginManager.Changed -= Changed;
            PluginManager.Changed += Changed;
            render();
        };
        page.Unloaded += (_, _) =>
        {
            loaded = false;
            PluginManager.Changed -= Changed;
        };
    }
}
