using System.Runtime.InteropServices;
using Microsoft.Windows.Widgets.Providers;

namespace FlexScoreboard.Widgets;

/// <summary>
/// Out-of-process COM server registered by Package.appxmanifest. The Windows widget host starts
    /// FlexScoreboard.exe with -RegisterProcessAsComServer and calls these methods; no WinUI window is created here.
/// </summary>
[ComVisible(true)]
[ComDefaultInterface(typeof(IWidgetProvider))]
[Guid(ProviderClsid)]
public sealed class B15WidgetProvider : IWidgetProvider
{
    public const string ProviderClsid = "9a7c0b2e-5f47-4d8b-a6e1-2c4f7b15a001";

    private readonly object _gate = new();
    private readonly Dictionary<string, string> _sizes = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, int> ScrollPages = new(StringComparer.Ordinal);
    private static readonly object ScrollGate = new();
    private static readonly object PushGate = new();

    public B15WidgetProvider()
    {
        RecoverRunningWidgets();
    }

    public void CreateWidget(WidgetContext widgetContext)
    {
        var id = widgetContext.Id;
        var size = SizeOf(widgetContext);
        lock (_gate)
        {
            _sizes[id] = size;
        }
        lock (ScrollGate) { ScrollPages[id] = 0; }

        WidgetHostLog.Write($"CreateWidget {id} definition={widgetContext.DefinitionId} size={size}");
        if (WidgetRegistry.Contains(widgetContext.DefinitionId))
        {
            Push(id, size, widgetContext.DefinitionId, 0);
        }
    }

    public void DeleteWidget(string widgetId, string customState)
    {
        lock (_gate)
        {
            _sizes.Remove(widgetId);
        }
        lock (ScrollGate) { ScrollPages.Remove(widgetId); }

        WidgetHostLog.Write($"DeleteWidget {widgetId}");
    }

    public void Activate(WidgetContext widgetContext)
    {
        var id = widgetContext.Id;
        var size = SizeOf(widgetContext);
        lock (_gate)
        {
            _sizes[id] = size;
        }

        WidgetHostLog.Write($"Activate {id} size={size}");
        if (WidgetRegistry.Contains(widgetContext.DefinitionId))
        {
            Push(id, size, widgetContext.DefinitionId);
        }
    }

    public void Deactivate(string widgetId)
    {
        WidgetHostLog.Write($"Deactivate {widgetId}");
    }

    public void OnActionInvoked(WidgetActionInvokedArgs actionInvokedArgs)
    {
        var id = actionInvokedArgs.WidgetContext.Id;
        var size = SizeOf(actionInvokedArgs.WidgetContext);
        WidgetHostLog.Write($"OnActionInvoked {id} verb={actionInvokedArgs.Verb}");
        lock (_gate)
        {
            _sizes[id] = size;
        }

        var verb = actionInvokedArgs.Verb ?? string.Empty;
        if (verb.StartsWith("scroll:", StringComparison.OrdinalIgnoreCase))
        {
            int nextPage;
            lock (_gate)
            {
                var current = 0;
                lock (ScrollGate) { ScrollPages.TryGetValue(id, out current); }
                nextPage = verb.EndsWith("up", StringComparison.OrdinalIgnoreCase)
                    ? Math.Max(0, current - 1)
                    : current + 1;
                lock (ScrollGate) { ScrollPages[id] = nextPage; }
            }

            Push(id, size, actionInvokedArgs.WidgetContext.DefinitionId, nextPage);
            return;
        }

        if (string.Equals(verb, "refresh", StringComparison.OrdinalIgnoreCase))
        {
            var page = 0;
            lock (ScrollGate) { ScrollPages.TryGetValue(id, out page); }
            Push(id, size, actionInvokedArgs.WidgetContext.DefinitionId, page);
        }
    }

    public void OnWidgetContextChanged(WidgetContextChangedArgs contextChangedArgs)
    {
        var id = contextChangedArgs.WidgetContext.Id;
        var size = SizeOf(contextChangedArgs.WidgetContext);
        lock (_gate)
        {
            _sizes[id] = size;
        }
        lock (ScrollGate) { ScrollPages[id] = 0; }

        WidgetHostLog.Write($"OnWidgetContextChanged {id} size={size}");
        Push(id, size, contextChangedArgs.WidgetContext.DefinitionId, 0);
    }

    private void RecoverRunningWidgets()
    {
        try
        {
            var manager = WidgetManager.GetDefault();
            foreach (var widgetInfo in manager.GetWidgetInfos())
            {
                var context = widgetInfo.WidgetContext;
                if (context.DefinitionId == B15WidgetCard.DefinitionId)
                {
                    lock (_gate)
                    {
                        _sizes[context.Id] = SizeOf(context);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            WidgetHostLog.Write("RecoverRunningWidgets: " + ex.Message);
        }
    }

    private static string SizeOf(WidgetContext context)
    {
        try
        {
            return B15WidgetCard.NormalizeSize(context.Size.ToString());
        }
        catch
        {
            return "medium";
        }
    }

    /// <summary>Called by the refresh-signal watcher after the main window publishes new B15 data.</summary>
    public static void RefreshAll()
    {
        try
        {
            var manager = WidgetManager.GetDefault();
            var infos = manager.GetWidgetInfos();
            var count = 0;
            foreach (var info in infos)
            {
                var context = info.WidgetContext;
                if (!WidgetRegistry.Contains(context.DefinitionId)) continue;
                var page = 0;
                lock (ScrollGate) { ScrollPages.TryGetValue(context.Id, out page); }
                Push(context.Id, SizeOf(context), context.DefinitionId, page);
                count++;
            }

            WidgetHostLog.Write($"RefreshAll ok count={count}");
        }
        catch (Exception ex)
        {
            WidgetHostLog.Write("RefreshAll failed: " + ex.GetType().Name);
        }
    }

    private static void Push(string widgetId, string size, string definitionId, int scrollPage = 0)
    {
        lock (PushGate)
        {
            try
            {
                var options = new WidgetUpdateRequestOptions(widgetId)
                {
                    Template = WidgetRegistry.Build(definitionId, size, scrollPage: scrollPage),
                    Data = "{}",
                    CustomState = size,
                };
                WidgetManager.GetDefault().UpdateWidget(options);
                WidgetHostLog.Write($"UpdateWidget ok {widgetId} def={definitionId} size={size} page={scrollPage} templateChars={options.Template?.Length}");
            }
            catch (Exception ex)
            {
                WidgetHostLog.Write($"UpdateWidget failed {widgetId} size={size}: {ex.GetType().Name}");
            }
        }
    }
}

internal static class WidgetHostLog
{
    private static readonly object Gate = new();

    public static void Write(string message)
    {
        try
        {
            string folder;
            try
            {
                folder = Path.Combine(Windows.Storage.ApplicationData.Current.LocalFolder.Path, "logs");
            }
            catch
            {
                folder = AppContext.BaseDirectory;
            }
            lock (Gate)
            {
                Directory.CreateDirectory(folder);
                File.AppendAllText(
                    Path.Combine(folder, "widget-host.log"),
                    $"[{DateTimeOffset.Now:HH:mm:ss}] {message}\n");
            }
        }
        catch
        {
            try
            {
                lock (Gate)
                {
                    File.AppendAllText(
                        Path.Combine(AppContext.BaseDirectory, "widget-host-error.log"),
                        $"[{DateTimeOffset.Now:O}] {message}\n");
                }
            }
            catch
            {
                // Logging must never interrupt widget hosting.
            }
        }
    }
}
