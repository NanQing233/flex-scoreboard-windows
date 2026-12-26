using MaiBoard.Core.Models;
using MaiBoard.Core.Services;
using Microsoft.Windows.Widgets.Providers;

namespace MaiBoard.Widgets;

/// <summary>Publishes maimai/Chunithm widget state and asks all pinned widgets to redraw.</summary>
public static class WidgetSyncService
{
    private static readonly SemaphoreSlim PublishGate = new(1, 1);
    private static readonly object UpdateGate = new();

    public static Task PublishAndRefreshAsync()
    {
        var state = WidgetStateFactory.FromStore(App.Store);
        return PublishAndRefreshAsync(() => WidgetStateStore.Publish(state));
    }

    public static Task PublishChuniAndRefreshAsync()
    {
        var state = App.ChuniState;
        return PublishAndRefreshAsync(() => ChuniWidgetStateStore.Publish(state));
    }

    /// <summary>Used at app start so both game sections begin in their sample state.</summary>
    public static Task PublishAllAsync()
    {
        var mai = WidgetStateFactory.FromStore(App.Store);
        var chuni = App.ChuniState;
        return PublishAndRefreshAsync(() =>
        {
            WidgetStateStore.Publish(mai);
            ChuniWidgetStateStore.Publish(chuni);
        });
    }

    /// <summary>Replaces any previous player data with neutral "not signed in" cards.</summary>
    public static Task PublishLoggedOutAsync()
    {
        var mai = WidgetStateStore.CreateLoggedOut();
        var chuni = ChuniWidgetStateStore.CreateLoggedOut();
        return PublishAndRefreshAsync(() =>
        {
            WidgetStateStore.Publish(mai);
            ChuniWidgetStateStore.Publish(chuni);
        });
    }

    public static Task PublishMaimaiLoggedOutAsync()
    {
        var state = WidgetStateStore.CreateLoggedOut();
        return PublishAndRefreshAsync(() => WidgetStateStore.Publish(state));
    }

    public static Task PublishChuniLoggedOutAsync()
    {
        var state = ChuniWidgetStateStore.CreateLoggedOut();
        return PublishAndRefreshAsync(() => ChuniWidgetStateStore.Publish(state));
    }

    private static async Task PublishAndRefreshAsync(Action publish)
    {
        ArgumentNullException.ThrowIfNull(publish);
        await PublishGate.WaitAsync().ConfigureAwait(false);
        try
        {
            await Task.Run(() =>
            {
                var published = false;
                try
                {
                    publish();
                    published = true;
                }
                catch (Exception ex)
                {
                    WidgetHostLog.Write("MainApp state publish failed: " + ex.GetType().Name);
                }

                var updatedDirectly = false;
                if (published)
                {
                    try
                    {
                        updatedDirectly = TryDirectUpdate();
                    }
                    catch (Exception ex)
                    {
                        WidgetHostLog.Write("MainApp direct update unavailable: " + ex.GetType().Name);
                    }
                }

                if (!updatedDirectly)
                {
                    WidgetRefreshSignal.Signal();
                }
            }).ConfigureAwait(false);
        }
        finally
        {
            PublishGate.Release();
        }
    }

    private static bool TryDirectUpdate()
    {
        lock (UpdateGate)
        {
            var manager = WidgetManager.GetDefault();
            var infos = manager.GetWidgetInfos();
            if (infos is null) return false;

            var maiState = WidgetStateStore.TryRead() ?? WidgetStateStore.CreateLoggedOut();
            var chuniState = ChuniWidgetStateStore.TryRead() ?? ChuniWidgetStateStore.CreateLoggedOut();
            var updated = false;
            foreach (var info in infos)
            {
                var context = info.WidgetContext;
                var definition = WidgetRegistry.Find(context.DefinitionId);
                if (definition is null) continue;
                var size = B15WidgetCard.NormalizeSize(context.Size.ToString());
                var options = new WidgetUpdateRequestOptions(context.Id)
                {
                    Template = WidgetRegistry.Build(context.DefinitionId, size, maiState, chuniState),
                    Data = "{}",
                    CustomState = size,
                };
                manager.UpdateWidget(options);
                updated = true;
                var gameStateLoggedOut = definition.Game == WidgetGame.Chunithm ? chuniState.IsLoggedOut : maiState.IsLoggedOut;
                var mode = gameStateLoggedOut
                    ? "logged_out"
                    : (definition.Game == WidgetGame.Chunithm
                        ? (chuniState.IsSampleData ? "sample" : "real")
                        : (maiState.IsSampleData ? "sample" : "real"));
                var metric = definition.Game == WidgetGame.Chunithm
                    ? $"rating={chuniState.Rating:0.00}"
                    : $"total={maiState.Best15Total}";
                WidgetHostLog.Write(
                    $"MainApp UpdateWidget ok {context.Id} def={context.DefinitionId} size={size} mode={mode} {metric}");
            }

            return updated;
        }
    }
}
