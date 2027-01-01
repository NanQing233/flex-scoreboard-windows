using System.Diagnostics;
using System.Globalization;
using FlexScoreboard.Backend.Lxns;
using FlexScoreboard.Core.Models;

namespace FlexScoreboard.Backend.Services;

/// <summary>
/// Orchestrates one CHUNITHM snapshot: resolve the player (the only fatal upstream call), then
/// fetch bests / recents / simple scores / trend / heatmap / public catalog in parallel and, once
/// the featured chart is known, its single-chart history. Optional sources degrade to empty
/// lists (or empty history) with short Chinese warnings; the snapshot is still returned.
/// </summary>
public sealed class ChuniSnapshotService
{
    private readonly IChuniApi _api;
    private readonly ChuniMetadataProvider _metadata;
    private readonly ILogger<ChuniSnapshotService> _logger;
    private readonly TimeProvider _timeProvider;

    public ChuniSnapshotService(
        IChuniApi api,
        ChuniMetadataProvider metadata,
        ILogger<ChuniSnapshotService> logger,
        TimeProvider? timeProvider = null)
    {
        _api = api;
        _metadata = metadata;
        _logger = logger;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<ChuniSnapshot> GetSnapshotAsync(string? mode, string? value, CancellationToken ct)
    {
        var queryMode = SnapshotService.ParseMode(mode);
        var normalizedValue = SnapshotService.ParseValue(value);
        var modeName = queryMode == SnapshotQueryMode.Qq ? "qq" : "friendCode";
        var started = Stopwatch.StartNew();

        // Only the mode name is logged; the player identifier never is.
        _logger.LogInformation("Chunithm snapshot lookup started: mode={Mode}", modeName);

        LxnsChuniPlayer player;
        try
        {
            player = queryMode == SnapshotQueryMode.Qq
                ? await _api.GetChuniPlayerByQqAsync(normalizedValue, ct).ConfigureAwait(false)
                : await _api.GetChuniPlayerByFriendCodeAsync(normalizedValue, ct).ConfigureAwait(false);
        }
        catch (UpstreamException ex)
        {
            var error = ErrorMapper.MapPlayerFailure(ex, queryMode == SnapshotQueryMode.Qq);
            _logger.LogWarning(
                "Chunithm snapshot lookup failed: mode={Mode}, error={ErrorCode}, upstreamKind={UpstreamKind}, upstreamStatus={UpstreamStatus}, elapsedMs={ElapsedMs}",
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
                "Chunithm snapshot lookup failed: mode={Mode}, error={ErrorCode}, reason=missing_friend_code, elapsedMs={ElapsedMs}",
                modeName,
                error.Code,
                started.ElapsedMilliseconds);
            throw new ApiException(error);
        }

        var friendCodeText = friendCode.ToString(CultureInfo.InvariantCulture);

        var bestsTask = SafeFetchAsync("chuni_bests", () => _api.GetChuniBestsAsync(friendCodeText, ct), ct);
        var recentsTask = SafeFetchAsync("chuni_recents", () => _api.GetChuniRecentsAsync(friendCodeText, ct), ct);
        var scoresTask = SafeFetchAsync("chuni_scores", () => _api.GetChuniSimpleScoresAsync(friendCodeText, ct), ct);
        var trendTask = SafeFetchAsync("chuni_trend", () => _api.GetChuniRatingTrendAsync(friendCodeText, ct), ct);
        var heatmapTask = SafeFetchAsync("chuni_heatmap", () => _api.GetChuniUploadHeatmapAsync(friendCodeText, ct), ct);
        var metadataTask = _metadata.GetAsync(ct);

        await Task.WhenAll(new Task[] { bestsTask, recentsTask, scoresTask, trendTask, heatmapTask, metadataTask }).ConfigureAwait(false);

        var bestsResult = await bestsTask.ConfigureAwait(false);
        var recentsResult = await recentsTask.ConfigureAwait(false);
        var scoresResult = await scoresTask.ConfigureAwait(false);
        var trendResult = await trendTask.ConfigureAwait(false);
        var heatmapResult = await heatmapTask.ConfigureAwait(false);
        var catalog = await metadataTask.ConfigureAwait(false);

        // The single-chart history depends on the featured chart, so it is a short second phase.
        var featuredChart = ChuniSnapshotBuilder.ChooseFeaturedChart(recentsResult, bestsResult, catalog);
        FetchResult<List<LxnsChuniScore>>? historyResult = null;
        if (featuredChart is not null)
        {
            historyResult = await SafeFetchAsync(
                "chuni_score_history",
                () => _api.GetChuniScoreHistoryAsync(friendCodeText, featuredChart.SongId, featuredChart.DifficultyIndex, ct),
                ct).ConfigureAwait(false);
        }

        var snapshot = ChuniSnapshotBuilder.Build(
            player,
            friendCode,
            bestsResult,
            recentsResult,
            scoresResult,
            catalog,
            _timeProvider.GetUtcNow(),
            trendResult,
            heatmapResult,
            historyResult);

        _logger.LogInformation(
            "Chunithm snapshot lookup succeeded: mode={Mode}, best30={Best30Count}, new20={New20Count}, selections={SelectionCount}, recents={RecentsCount}, trend={TrendCount}, heatmap={HeatmapCount}, history={HistoryCount}, ajc={AjcCount}, aj={AjCount}, fcOnly={FcOnlyCount}, fcTotal={FcTotalCount}, fullChain={FullChainCount}, scoresTotal={ScoresTotal}, warnings={WarningCount}, elapsedMs={ElapsedMs}",
            modeName,
            snapshot.Best30.Count,
            snapshot.New20.Count,
            snapshot.Selections.Count,
            snapshot.Recents.Count,
            snapshot.RatingTrend.Count,
            snapshot.UploadHeatmap.Count,
            snapshot.FeaturedSongProgress?.History.Count ?? 0,
            snapshot.AjcCount,
            snapshot.AjCount,
            snapshot.FcOnlyCount,
            snapshot.FcTotalCount,
            snapshot.FullChainCount,
            snapshot.ScoresTotal,
            snapshot.Warnings.Count,
            started.ElapsedMilliseconds);

        return snapshot;
    }

    private static long ResolveFriendCode(LxnsChuniPlayer player, SnapshotQueryMode mode, string normalizedValue)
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
                "Chunithm snapshot source degraded: endpoint={Endpoint}, kind={Kind}, upstreamStatus={UpstreamStatus}",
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
                "Chunithm snapshot source degraded: endpoint={Endpoint}, kind={Kind}, errorType={ErrorType}",
                endpoint,
                nameof(UpstreamFailureKind.BadResponse),
                ex.GetType().Name);
            return FetchResult<T>.Failed(UpstreamFailureKind.BadResponse);
        }
    }
}
