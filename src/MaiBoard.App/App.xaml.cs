using System.Text;
using MaiBoard.Core.Models;
using MaiBoard.Core.Services;
using MaiBoard.Presentation;
using MaiBoard.Services;
using MaiBoard.Widgets;
using Microsoft.UI.Xaml;

namespace MaiBoard;

public enum GameKind
{
    Maimai,
    Chunithm,
}

public sealed class OAuthLoadResult
{
    public bool MaimaiLoaded { get; set; }
    public bool ChuniLoaded { get; set; }
    public string? MaimaiError { get; set; }
    public string? ChuniError { get; set; }
}

public partial class App : Application
{
    public App()
    {
        InitializeComponent();
        UnhandledException += OnUnhandledException;
    }

    /// <summary>Shared data source; starts with the bundled sample and can switch to a real snapshot.</summary>
    public static MaiBoardStore Store { get; } = MaiBoardStore.CreateSample();

    public static BackendClient Backend { get; } = new(GetBackendBaseAddress());

    /// <summary>Current Chunithm widget state (the main window pages stay maimai-focused).</summary>
    public static ChuniWidgetState ChuniState { get; private set; } = ChuniWidgetStateFactory.CreateSample();

    /// <summary>
    /// Signed-in CHUNITHM friend code for the main window only. The shared widget state strips the
    /// friend code on purpose, so pages must not read it from <see cref="ChuniState"/>.
    /// </summary>
    public static long ChuniFriendCode { get; private set; }

    public static GameKind CurrentGame { get; set; } = GameKind.Maimai;

    public static MainWindow? Window { get; private set; }

    /// <summary>Open a temporary single-song preview from any score-query page.</summary>
    public static void ShowSongPreview(
        GameKind game,
        int songId,
        int chartType,
        int difficulty,
        ChartScore? maimaiChart = null,
        ChuniChartScore? chuniChart = null)
    {
        var key = new SongKey(game, songId, chartType, difficulty);
        Window?.ShowSongPreview(new SongPreviewRequest(key, maimaiChart, chuniChart));
    }

    /// <summary>Convenience overload for card view models and raw chart models.</summary>
    public static void ShowSongPreview(object item)
    {
        switch (item)
        {
            case ScoreCardView view:
                ShowSongPreview(GameKind.Maimai, view.Model.SongId, (int)view.Model.Type, (int)view.Model.Difficulty, view.Model, null);
                break;
            case ChuniScoreCardView view:
                ShowSongPreview(GameKind.Chunithm, view.Model.SongId, 0, view.Model.DifficultyIndex, null, view.Model);
                break;
            case ChartScore chart:
                ShowSongPreview(GameKind.Maimai, chart.SongId, (int)chart.Type, (int)chart.Difficulty, chart, null);
                break;
            case ChuniChartScore chart:
                ShowSongPreview(GameKind.Chunithm, chart.SongId, 0, chart.DifficultyIndex, null, chart);
                break;
            case SongPreviewRequest request:
                Window?.ShowSongPreview(request);
                break;
        }
    }

    /// <summary>Leave a temporary preview and show the pinned focus song (or the empty state).</summary>
    public static void ShowPinnedSong() => Window?.ShowPinnedSong();

    /// <summary>True only after a real OAuth session has been confirmed (or an explicit dev sample session).</summary>
    public static bool IsAuthenticated { get; private set; }

    /// <summary>True while the splash is shown during backend startup and the first data load.</summary>
    public static bool IsInitializing { get; private set; } = true;

    public static bool MaimaiAvailable { get; private set; }

    public static bool ChuniAvailable { get; private set; }

    public static bool IsGameAvailable(GameKind game) =>
        IsAuthenticated && (game == GameKind.Chunithm ? ChuniAvailable : MaimaiAvailable);

    public static async Task<PlayerSnapshot> LoadPlayerAsync(
        string mode,
        string value,
        CancellationToken cancellationToken = default)
    {
        var snapshot = await Backend.GetSnapshotAsync(mode, value, cancellationToken);
        Store.ApplySnapshot(snapshot);
        Window?.OnDataChanged();
        await WidgetSyncService.PublishAndRefreshAsync();
        return snapshot;
    }

    public static void ResetToSample()
    {
        Store.ResetToSample();
        Window?.OnDataChanged();
        _ = WidgetSyncService.PublishAndRefreshAsync();
    }

    public static async Task<ChuniSnapshot> LoadChuniPlayerAsync(
        string mode,
        string value,
        CancellationToken cancellationToken = default)
    {
        var snapshot = await Backend.GetChuniSnapshotAsync(mode, value, cancellationToken);
        ChuniState = ChuniWidgetStateFactory.FromSnapshot(snapshot);
        ChuniFriendCode = snapshot.Player.FriendCode;
        Window?.OnDataChanged();
        await WidgetSyncService.PublishChuniAndRefreshAsync();
        return snapshot;
    }

    public static void ResetChuniToSample()
    {
        ChuniState = ChuniWidgetStateFactory.CreateSample();
        ChuniFriendCode = 0;
        Window?.OnDataChanged();
        _ = WidgetSyncService.PublishChuniAndRefreshAsync();
    }

    /// <summary>
    /// Loads the signed-in user's own maimai DX and CHUNITHM data through the OAuth API.
    /// A game that is not bound on the lxns account is reported per-game instead of failing the whole load.
    /// </summary>
    public static async Task<OAuthLoadResult> LoadOAuthDataAsync(CancellationToken cancellationToken = default)
    {
        await LocalBackendHost.EnsureStartedAsync(cancellationToken);
        var result = new OAuthLoadResult();
        PlayerSnapshot? maimai = null;
        ChuniSnapshot? chuni = null;
        try
        {
            maimai = await Backend.GetOAuthMaimaiSnapshotAsync(cancellationToken);
        }
        catch (BackendException ex)
        {
            result.MaimaiError = ex.Message;
            if (ex.StatusCode is 401 or 400 or 502 or 504) throw;
        }

        try
        {
            chuni = await Backend.GetOAuthChuniSnapshotAsync(cancellationToken);
        }
        catch (BackendException ex)
        {
            result.ChuniError = ex.Message;
            if (ex.StatusCode is 401 or 400 or 502 or 504) throw;
        }

        if (maimai is not null)
        {
            Store.ApplySnapshot(maimai);
            result.MaimaiLoaded = true;
        }

        if (chuni is not null)
        {
            ChuniState = ChuniWidgetStateFactory.FromSnapshot(chuni);
            ChuniFriendCode = chuni.Player.FriendCode;
            result.ChuniLoaded = true;
        }
        else
        {
            ChuniFriendCode = 0;
        }

        IsAuthenticated = true;
        MaimaiAvailable = result.MaimaiLoaded;
        ChuniAvailable = result.ChuniLoaded;
        if (!result.ChuniLoaded) ChuniState = ChuniWidgetStateFactory.CreateLoggedOut();

        Window?.OnDataChanged();
        if (result.MaimaiLoaded) await WidgetSyncService.PublishAndRefreshAsync();
        else await WidgetSyncService.PublishMaimaiLoggedOutAsync();
        if (result.ChuniLoaded) await WidgetSyncService.PublishChuniAndRefreshAsync();
        else await WidgetSyncService.PublishChuniLoggedOutAsync();
        Window?.OnAuthStateChanged();
        return result;
    }

    /// <summary>Clears the visible player state and replaces pinned widgets with neutral logged-out cards.</summary>
    public static async Task SetLoggedOutAsync()
    {
        IsAuthenticated = false;
        MaimaiAvailable = false;
        ChuniAvailable = false;
        ChuniState = ChuniWidgetStateFactory.CreateLoggedOut();
        ChuniFriendCode = 0;
        await WidgetSyncService.PublishLoggedOutAsync();
        Window?.OnAuthStateChanged();
    }

    /// <summary>Called after the account page has already cleared the OAuth session.</summary>
    public static async Task HandleLoggedOutAsync() => await SetLoggedOutAsync();

    private static bool StatusIsAuthenticated(System.Text.Json.JsonElement status)
    {
        if (status.ValueKind != System.Text.Json.JsonValueKind.Object) return false;
        foreach (var property in status.EnumerateObject())
        {
            if (!string.Equals(property.Name, "authenticated", StringComparison.OrdinalIgnoreCase)) continue;
            return property.Value.ValueKind == System.Text.Json.JsonValueKind.True ||
                   (property.Value.ValueKind == System.Text.Json.JsonValueKind.String &&
                    bool.TryParse(property.Value.GetString(), out var parsed) && parsed);
        }

        return false;
    }

    private static async Task InitializeAsync()
    {
        try
        {
            // Explicit opt-in for local UI development only; normal builds never show sample scores.
            if (string.Equals(Environment.GetEnvironmentVariable("MAIBOARD_SAMPLE_MODE"), "1", StringComparison.Ordinal))
            {
                IsAuthenticated = true;
                MaimaiAvailable = true;
                ChuniAvailable = true;
                await WidgetSyncService.PublishAllAsync();
                return;
            }

            try
            {
                await LocalBackendHost.EnsureStartedAsync();
                var status = await Backend.GetOAuthStatusAsync();
                if (StatusIsAuthenticated(status))
                {
                    IsAuthenticated = true;
                    var result = await LoadOAuthDataAsync();
                    if (!result.MaimaiLoaded && !result.ChuniLoaded) await SetLoggedOutAsync();
                }
                else
                {
                    await SetLoggedOutAsync();
                }
            }
            catch (Exception ex)
            {
                LogError("InitializeAuth", ex);
                await SetLoggedOutAsync();
            }
        }
        finally
        {
            IsInitializing = false;
            try
            {
                Window?.OnStartupCompleted();
            }
            catch (Exception ex)
            {
                LogError("StartupSplash", ex);
            }
        }
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        Window = new MainWindow();
        Window.Activate();
        Window.ApplyLaunchVisibility();
        _ = InitializeAsync();
    }

    private static Uri GetBackendBaseAddress()
    {
        var configured = Environment.GetEnvironmentVariable("MAIBOARD_BACKEND_URL");
        var value = string.IsNullOrWhiteSpace(configured) ? "http://127.0.0.1:5188/" : configured.Trim();
        if (!value.EndsWith('/')) value += "/";
        return Uri.TryCreate(value, UriKind.Absolute, out var uri)
            ? uri
            : new Uri("http://127.0.0.1:5188/");
    }

    private static void OnUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        LogError("UnhandledException", e.Exception);
    }

    internal static void LogError(string context, Exception exception)
    {
        try
        {
            var folder = Path.Combine(
                Windows.Storage.ApplicationData.Current.LocalFolder.Path,
                "logs");
            Directory.CreateDirectory(folder);
            File.AppendAllText(
                Path.Combine(folder, "prototype-errors.log"),
                $"[{DateTimeOffset.Now:O}] {context}: {exception}\n\n",
                Encoding.UTF8);
        }
        catch
        {
            // Error logging must never replace the original failure.
        }
    }
}
