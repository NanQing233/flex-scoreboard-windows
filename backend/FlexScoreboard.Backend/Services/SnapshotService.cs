using System.Diagnostics;
using System.Globalization;
using FlexScoreboard.Backend.Lxns;
using FlexScoreboard.Core.Models;

namespace FlexScoreboard.Backend.Services;

public enum SnapshotQueryMode
{
    FriendCode,
    Qq,
}

/// <summary>
/// Orchestrates one snapshot: resolve the player (the only fatal upstream call), then fetch
/// B50 / AP / recents / simple scores / public catalog in parallel. Optional sources degrade
/// to empty lists with warnings; the snapshot is still returned.
/// </summary>
public sealed class SnapshotService
{
    private readonly ILxnsApi _api;
    private readonly MetadataProvider _metadata;
    private readonly ILogger<SnapshotService> _logger;
    private readonly TimeProvider _timeProvider;

    public SnapshotService(
        ILxnsApi api,
        MetadataProvider metadata,
        ILogger<SnapshotService> logger,
        TimeProvider? timeProvider = null)
    {
        _api = api;
        _metadata = metadata;
        _logger = logger;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<PlayerSnapshot> GetSnapshotAsync(string? mode, string? value, CancellationToken ct)
    {
        var queryMode = ParseMode(mode);
        var normalizedValue = ParseValue(value);
        var modeName = ModeName(queryMode);
        var started = Stopwatch.StartNew();

        // Only the mode name is logged; the player identifier never is.
        _logger.LogInformation("Snapshot lookup started: mode={Mode}", modeName);

        LxnsPlayer player;
        try
        {
            player = queryMode == SnapshotQueryMode.Qq
                ? await _api.GetPlayerByQqAsync(normalizedValue, ct).ConfigureAwait(false)
                : await _api.GetPlayerByFriendCodeAsync(normalizedValue, ct).ConfigureAwait(false);
        }
        catch (UpstreamException ex)
        {
            var error = ErrorMapper.MapPlayerFailure(ex, queryMode == SnapshotQueryMode.Qq);
            _logger.LogWarning(
                "Snapshot lookup failed: mode={Mode}, error={ErrorCode}, upstreamKind={UpstreamKind}, upstreamStatus={UpstreamStatus}, elapsedMs={ElapsedMs}",
                modeName,
                error.Code,
                ex.Kind,
                ex.StatusCode ?? 0,
                started.ElapsedMilliseconds);
            throw new ApiException(error);
        }

        var friendCode = ResolveFriendCode(player, queryMode, normalizedValue);
        if (friendCode <= 0)
        {
            var error = ErrorMapper.PlayerNotFound();
            _logger.LogWarning(
                "Snapshot lookup failed: mode={Mode}, error={ErrorCode}, reason=missing_friend_code, elapsedMs={ElapsedMs}",
                modeName,
                error.Code,
                started.ElapsedMilliseconds);
            throw new ApiException(error);
        }

        var friendCodeText = friendCode.ToString(CultureInfo.InvariantCulture);

        var bestsTask = SafeFetchAsync("bests", () => _api.GetBestsAsync(friendCodeText, ct), ct);
        var apTask = SafeFetchAsync("bests_ap", () => _api.GetApBestsAsync(friendCodeText, ct), ct);
        var recentsTask = SafeFetchAsync("recents", () => _api.GetRecentsAsync(friendCodeText, ct), ct);
        var scoresTask = SafeFetchAsync("scores", () => _api.GetSimpleScoresAsync(friendCodeText, ct), ct);
        var trendTask = SafeFetchAsync("trend", () => _api.GetRatingTrendAsync(friendCodeText, null, ct), ct);
        var heatmapTask = SafeFetchAsync("heatmap", () => _api.GetUploadHeatmapAsync(friendCodeText, ct), ct);
        var metadataTask = _metadata.GetAsync(ct);

        await Task.WhenAll(new Task[] { bestsTask, apTask, recentsTask, scoresTask, trendTask, heatmapTask, metadataTask }).ConfigureAwait(false);

        var bestsResult = await bestsTask.ConfigureAwait(false);
        var apResult = await apTask.ConfigureAwait(false);
        var recentsResult = await recentsTask.ConfigureAwait(false);
        var scoresResult = await scoresTask.ConfigureAwait(false);
        var trendResult = await trendTask.ConfigureAwait(false);
        var heatmapResult = await heatmapTask.ConfigureAwait(false);
        var catalog = await metadataTask.ConfigureAwait(false);

        // The single-chart history depends on the featured chart, so it is a short second phase.
        var featuredChart = SnapshotBuilder.ChooseFeaturedChart(recentsResult, bestsResult, catalog);
        FetchResult<List<LxnsScore>>? historyResult = null;
        if (featuredChart is not null)
        {
            historyResult = await SafeFetchAsync(
                "score_history",
                () => _api.GetScoreHistoryAsync(
                    friendCodeText,
                    featuredChart.SongId,
                    LxnsMapper.TypeToApiString(featuredChart.Type),
                    (int)featuredChart.Difficulty,
                    ct),
                ct).ConfigureAwait(false);
        }

        var snapshot = SnapshotBuilder.Build(
            player,
            friendCode,
            bestsResult,
            apResult,
            recentsResult,
            scoresResult,
            catalog,
            _timeProvider.GetUtcNow(),
            trendResult,
            heatmapResult,
            historyResult);

        _logger.LogInformation(
            "Snapshot lookup succeeded: mode={Mode}, best15={Best15Count}, best35={Best35Count}, ap={ApCount}, fc={FcCount}, search={SearchCount}, recents={RecentsCount}, dxSelections={DxSelectionCount}, standardSelections={StandardSelectionCount}, trend={TrendCount}, heatmap={HeatmapCount}, history={HistoryCount}, warnings={WarningCount}, elapsedMs={ElapsedMs}",
            modeName,
            snapshot.Best15.Count,
            snapshot.Best35.Count,
            snapshot.ApScores.Count,
            snapshot.FcScores.Count,
            snapshot.SearchScores.Count,
            snapshot.Recents.Count,
            snapshot.DxSelections?.Count ?? 0,
            snapshot.StandardSelections?.Count ?? 0,
            snapshot.RatingTrend?.Count ?? 0,
            snapshot.UploadHeatmap?.Count ?? 0,
            snapshot.FeaturedSongProgress?.History.Count ?? 0,
            snapshot.Warnings.Count,
            started.ElapsedMilliseconds);

        return snapshot;
    }

    public static SnapshotQueryMode ParseMode(string? mode)
    {
        var compact = (mode ?? string.Empty).Trim().Replace("_", string.Empty).Replace("-", string.Empty).ToLowerInvariant();
        return compact switch
        {
            "friendcode" => SnapshotQueryMode.FriendCode,
            "qq" => SnapshotQueryMode.Qq,
            _ => throw new ApiException(ErrorMapper.InvalidMode()),
        };
    }

    /// <summary>Identifiers must be plain ASCII digits (also prevents path tricks in upstream URLs).</summary>
    public static string ParseValue(string? value)
    {
        var trimmed = (value ?? string.Empty).Trim();
        if (trimmed.Length is 0 or > 20 || !trimmed.All(char.IsAsciiDigit))
        {
            throw new ApiException(ErrorMapper.InvalidValue());
        }

        return trimmed;
    }

    private static string ModeName(SnapshotQueryMode mode)
        => mode == SnapshotQueryMode.Qq ? "qq" : "friendCode";

    private static long ResolveFriendCode(LxnsPlayer player, SnapshotQueryMode mode, string normalizedValue)
    {
        if (player.FriendCode > 0)
        {
            return player.FriendCode;
        }

        if (mode == SnapshotQueryMode.FriendCode
            && long.TryParse(normalizedValue, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
            && parsed > 0)
        {
            return parsed;
        }

        return 0;
    }

    private async Task<FetchResult<T>> SafeFetchAsync<T>(string endpoint, Func<Task<T>> call, CancellationToken ct)
    {
        try
        {
            var data = await call().ConfigureAwait(false);
            return FetchResult<T>.Ok(data);
        }
        catch (UpstreamException ex)
        {
            _logger.LogWarning(
                "Snapshot source degraded: endpoint={Endpoint}, kind={Kind}, upstreamStatus={UpstreamStatus}",
                endpoint,
                ex.Kind,
                ex.StatusCode ?? 0);
            return FetchResult<T>.Failed(ex.Kind);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Recoverable/unexpected failure of an optional source: degrade, log only the type.
            _logger.LogWarning(
                "Snapshot source degraded: endpoint={Endpoint}, kind={Kind}, errorType={ErrorType}",
                endpoint,
                nameof(UpstreamFailureKind.BadResponse),
                ex.GetType().Name);
            return FetchResult<T>.Failed(UpstreamFailureKind.BadResponse);
        }
    }
}
