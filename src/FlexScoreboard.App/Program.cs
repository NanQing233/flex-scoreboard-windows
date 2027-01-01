using FlexScoreboard.Widgets;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using WidgetHelper;

namespace FlexScoreboard;

/// <summary>
/// A single packaged executable serves both the WinUI 3 desktop window and the headless
/// out-of-process widget provider. The widget host passes -RegisterProcessAsComServer (-Embedding).
/// </summary>
public static class Program
{
    public const string ComServerSwitch = "-RegisterProcessAsComServer";
    private const string ShowEventName = "FlexScoreboard.ShowWindow";
    private const string InstanceMutexName = "FlexScoreboard.MainWindow";
    private static Mutex? _instanceMutex;
    private static EventWaitHandle? _showEvent;

    [STAThread]
    public static void Main(string[] args)
    {
        if (args.Contains(ComServerSwitch, StringComparer.OrdinalIgnoreCase))
        {
            RunWidgetProviderHost();
            return;
        }

        if (!TryAcquireSingleInstance()) return;
        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(_ =>
        {
            var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            new App();
        });
    }

    /// <summary>
    /// Keeps one UI process per session. A second launch just brings the existing window or
    /// tray icon to the front; the widget COM host uses its own processes and is not affected.
    /// </summary>
    private static bool TryAcquireSingleInstance()
    {
        try
        {
            _instanceMutex = new Mutex(true, InstanceMutexName, out var createdNew);
            if (!createdNew)
            {
                _instanceMutex.Dispose();
                _instanceMutex = null;
                try
                {
                    using var signal = EventWaitHandle.OpenExisting(ShowEventName);
                    signal.Set();
                }
                catch
                {
                }

                return false;
            }

            _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
            var watcher = new Thread(() =>
            {
                try
                {
                    while (true)
                    {
                        _showEvent.WaitOne();
                        App.Window?.DispatcherQueue.TryEnqueue(() => App.Window?.ShowFromTray("overview"));
                    }
                }
                catch (ThreadInterruptedException)
                {
                }
                catch
                {
                }
            })
            {
                IsBackground = true,
        Name = "Flex Scoreboard show-window watcher",
            };
            watcher.Start();
            return true;
        }
        catch
        {
            return true;
        }
    }

    private static void RunWidgetProviderHost()
    {
        Exception? startupFailure = null;
        var hostThread = new Thread(() =>
        {
            try
            {
                WinRT.ComWrappersSupport.InitializeComWrappers();
                using var refreshEvent = new EventWaitHandle(
                    false,
                    EventResetMode.AutoReset,
                    WidgetRefreshSignal.EventName);
                using var registration = RegistrationManager<B15WidgetProvider>.RegisterProvider();
                WidgetHostLog.Write("widget provider registered");

                var refreshWatcher = new Thread(() =>
                {
                    try
                    {
                        while (true)
                        {
                            refreshEvent.WaitOne();
                            WidgetHostLog.Write("RefreshSignal received");
                            B15WidgetProvider.RefreshAll();
                        }
                    }
                    catch (ThreadInterruptedException)
                    {
                    }
                    catch (Exception ex)
                    {
                        WidgetHostLog.Write("Refresh watcher stopped: " + ex.GetType().Name);
                    }
                })
                {
        Name = "Flex Scoreboard Widget refresh watcher",
                    IsBackground = true,
                };
                refreshWatcher.SetApartmentState(ApartmentState.MTA);
                refreshWatcher.Start();

                // The COM host owns this process; keep the class factory registered until it exits.
                Thread.Sleep(Timeout.Infinite);
            }
            catch (ThreadInterruptedException)
            {
            }
            catch (Exception ex)
            {
                startupFailure = ex;
            }
        })
        {
        Name = "Flex Scoreboard Widget COM host",
            IsBackground = false,
        };
        hostThread.SetApartmentState(ApartmentState.MTA);
        hostThread.Start();
        hostThread.Join();

        if (startupFailure is not null)
        {
            try
            {
                WidgetHostLog.Write("widget host fatal: " + startupFailure);
            }
            catch
            {
            }
        }
    }
}
