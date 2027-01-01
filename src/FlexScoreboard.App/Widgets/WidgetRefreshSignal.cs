namespace FlexScoreboard.Widgets;

/// <summary>Session-local auto-reset event used to wake the widget COM host after the main window publishes new data.</summary>
internal static class WidgetRefreshSignal
{
    public const string EventName = "FlexScoreboard.Widget.Refresh";

    public static void Signal()
    {
        try
        {
            using var signal = EventWaitHandle.OpenExisting(EventName);
            signal.Set();
        }
        catch (WaitHandleCannotBeOpenedException)
        {
            // The widget host is not running. Its next Activate reads the state file directly.
        }
        catch (Exception ex)
        {
            WidgetHostLog.Write("RefreshSignal failed: " + ex.GetType().Name);
        }
    }
}
