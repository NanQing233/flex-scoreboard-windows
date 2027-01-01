using System.Diagnostics;
using System.Text.Json;
using FlexScoreboard.Backend.Lxns;
using FlexScoreboard.Backend.Services;
using FlexScoreboard.Core.Models;

namespace FlexScoreboard.Backend.OAuth;

/// <summary>
/// OAuth-authorized data: maimai / CHUNITHM snapshots (mapped onto the existing Core models)
/// plus the "all scores", friends, friend ranking and collection endpoints. Upstream errors are
/// mapped to fixed Chinese ApiErrors; tokens, usernames, user ids and player identifiers are
/// never logged.
/// </summary>
public sealed class OAuthDataService
{
    private static readonly string[] AllowedCollectionTypes = { "trophies", "icons", "plates", "frames", "characters" };

    private readonly OAuthSessionService _session;
    private readonly LxnsOAuthApiClient _api;
    private readonly MetadataProvider _maimaiMetadata;
    private readonly ChuniMetadataProvider _chuniMetadata;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<OAuthDataService> _logger;

    public OAuthDataService(
        OAuthSessionService session,
        LxnsOAuthApiClient api,
        MetadataProvider maimaiMetadata,
        ChuniMetadataProvider chuniMetadata,
        ILogger<OAuthDataService> logger,
        TimeProvider? timeProvider = null)
    {
        _session = session;
        _api = api;
        _maimaiMetadata = maimaiMetadata;
        _chuniMetadata = chuniMetadata;
        _logger = logger;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    // ---------- snapshots ----------

    public async Task<PlayerSnapshot> GetMaimaiSnapshotAsync(CancellationToken ct)
    {
        var started = Stopwatch.StartNew();
        _logger.LogInformation("OAuth maimai snapshot started");

        var token = await _session.GetGrantAsync(ct).ConfigureAwait(false);
        var player = await FetchRequiredPlayerAsync("maimai", token, t => _api.GetMaimaiPlayerAsync(t, ct), ct).ConfigureAwait(false);
        var playerProfileName = player.Name;

        var bestsTask = FetchOptionalAsync("maimai_bests", token, t => _api.GetMaimaiBestsAsync(t, ct), ct);
        var scoresTask = FetchOptionalAsync("maimai_scores", token, t => _api.GetMaimaiScoresAsync(t, ct), ct);
        var heatmapTask = FetchOptionalAsync("maimai_heatmap", token, t => _api.GetMaimaiHeatmapAsync(t, ct), ct);
        var metadataTask = _maimaiMetadata.GetAsync(ct);

        await Task.WhenAll(new Task[] { bestsTask, scoresTask, heatmapTask, metadataTask }).ConfigureAwait(false);

        var bests = await bestsTask.ConfigureAwait(false);
        var scores = await scoresTask.ConfigureAwait(false);
        var heatmap = await heatmapTask.ConfigureAwait(false);
        var catalog = await metadataTask.ConfigureAwait(false);

        var featured = OAuthMaimaiSnapshotBuilder.ChooseFeaturedChart(bests, scores, catalog);
        FetchResult<List<LxnsScore>>? history = null;
        if (featured is not null)
        {
            history = await FetchOptionalAsync(
                "maimai_history",
                token,
                t => _api.GetMaimaiScoreHistoryAsync(t, featured.SongId, (int)featured.Difficulty, LxnsMapper.TypeToApiString(featured.Type), ct),
                ct).ConfigureAwait(false);
        }

        var snapshot = OAuthMaimaiSnapshotBuilder.Build(
            player,
            bests,
            scores,
            heatmap,
            catalog,
            _timeProvider.GetUtcNow(),
            history);

        _logger.LogInformation(
            "OAuth maimai snapshot ok: best15={Best15}, best35={Best35}, ap={Ap}, fc={Fc}, search={Search}, recents={Recents}, heatmap={Heatmap}, history={History}, warnings={Warnings}, elapsedMs={ElapsedMs}",
            snapshot.Best15.Count,
            snapshot.Best35.Count,
            snapshot.ApScores.Count,
            snapshot.FcScores.Count,
            snapshot.SearchScores.Count,
            snapshot.Recents.Count,
            snapshot.UploadHeatmap?.Count ?? 0,
            snapshot.FeaturedSongProgress?.History.Count ?? 0,
            snapshot.Warnings.Count,
            started.ElapsedMilliseconds);
        _ = playerProfileName;
        return ForCurrentAccount(token, snapshot);
    }

    public async Task<ChuniSnapshot> GetChunithmSnapshotAsync(CancellationToken ct)
    {
        var started = Stopwatch.StartNew();
        _logger.LogInformation("OAuth chunithm snapshot started");

        var token = await _session.GetGrantAsync(ct).ConfigureAwait(false);
        var player = await FetchRequiredPlayerAsync("chunithm", token, t => _api.GetChuniPlayerAsync(t, ct), ct).ConfigureAwait(false);

        var bestsTask = FetchOptionalAsync("chuni_bests", token, t => _api.GetChuniBestsAsync(t, ct), ct);
        var scoresTask = FetchOptionalAsync("chuni_scores", token, t => _api.GetChuniScoresAsync(t, ct), ct);
        var heatmapTask = FetchOptionalAsync("chuni_heatmap", token, t => _api.GetChuniHeatmapAsync(t, ct), ct);
        var metadataTask = _chuniMetadata.GetAsync(ct);

        await Task.WhenAll(new Task[] { bestsTask, scoresTask, heatmapTask, metadataTask }).ConfigureAwait(false);

        var bests = await bestsTask.ConfigureAwait(false);
        var scores = await scoresTask.ConfigureAwait(false);
        var heatmap = await heatmapTask.ConfigureAwait(false);
        var catalog = await metadataTask.ConfigureAwait(false);

        var featured = OAuthChuniSnapshotBuilder.ChooseFeaturedChart(bests, scores, catalog);
        FetchResult<List<LxnsChuniScore>>? history = null;
        if (featured is not null)
        {
            history = await FetchOptionalAsync(
                "chuni_history",
                token,
                t => _api.GetChuniScoreHistoryAsync(t, featured.SongId, featured.DifficultyIndex, ct),
                ct).ConfigureAwait(false);
        }

        var snapshot = OAuthChuniSnapshotBuilder.Build(
            player,
            bests,
            scores,
            heatmap,
            catalog,
            _timeProvider.GetUtcNow(),
            history);

        _logger.LogInformation(
            "OAuth chunithm snapshot ok: best30={Best30}, new20={New20}, selections={Selections}, recents={Recents}, heatmap={Heatmap}, history={History}, ajc={Ajc}, aj={Aj}, fcOnly={FcOnly}, fcTotal={FcTotal}, fullChain={FullChain}, scoresTotal={ScoresTotal}, warnings={Warnings}, elapsedMs={ElapsedMs}",
            snapshot.Best30.Count,
            snapshot.New20.Count,
            snapshot.Selections.Count,
            snapshot.Recents.Count,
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
        return ForCurrentAccount(token, snapshot);
    }

    // ---------- all scores ----------

    public async Task<OAuthScoresResponse> GetScoresAsync(string? game, CancellationToken ct)
    {
        var normalizedGame = NormalizeGame(game);
        var started = Stopwatch.StartNew();
        var token = await _session.GetGrantAsync(ct).ConfigureAwait(false);

        if (normalizedGame == "maimai")
        {
            var player = await FetchRequiredPlayerAsync("maimai", token, t => _api.GetMaimaiPlayerAsync(t, ct), ct).ConfigureAwait(false);
            var rawScores = await FetchScoresListAsync(token, t => _api.GetMaimaiScoresAsync(t, ct), ct).ConfigureAwait(false);
            var catalog = await _maimaiMetadata.GetAsync(ct).ConfigureAwait(false);

            var mapped = new List<(LxnsScore Raw, ChartScore Chart)>();
            foreach (var raw in rawScores)
            {
                if (raw is not null)
                {
                    mapped.Add((raw, LxnsMapper.MapScore(raw, catalog)));
                }
            }

            var apPlus = 0;
            var ap = 0;
            var fcPlus = 0;
            var fcOnly = 0;
            var fcCount = 0;
            foreach (var (_, chart) in mapped)
            {
                fcCount += chart.Fc.IsFullCombo() ? 1 : 0;
                switch (chart.Fc)
                {
                    case FcType.ApPlus:
                        apPlus++;
                        break;
                    case FcType.Ap:
                        ap++;
                        break;
                    case FcType.FcPlus:
                        fcPlus++;
                        break;
                    case FcType.Fc:
                        fcOnly++;
                        break;
                }
            }

            var scores = mapped
                .OrderByDescending(item => item.Chart.DxRating)
                .ThenByDescending(item => item.Chart.Achievements)
                .Select(item => MapMaimaiNormalized(item.Raw, item.Chart))
                .ToList();
            var summary = new OAuthScoresSummary
            {
                Total = scores.Count,
                ApPlusCount = apPlus,
                ApCount = ap,
                FcPlusCount = fcPlus,
                FcOnlyCount = fcOnly,
                FcCount = fcCount,
            };

            _logger.LogInformation("OAuth scores ok: game=maimai, total={Total}, elapsedMs={ElapsedMs}", scores.Count, started.ElapsedMilliseconds);
            return ForCurrentAccount(token, new OAuthScoresResponse("maimai", player.Name ?? string.Empty, scores.Count, scores, summary));
        }

        {
            var player = await FetchRequiredPlayerAsync("chunithm", token, t => _api.GetChuniPlayerAsync(t, ct), ct).ConfigureAwait(false);
            var rawScores = await FetchScoresListAsync(token, t => _api.GetChuniScoresAsync(t, ct), ct).ConfigureAwait(false);
            var catalog = await _chuniMetadata.GetAsync(ct).ConfigureAwait(false);

            var mapped = new List<(LxnsChuniScore Raw, ChuniChartScore Chart)>();
            foreach (var raw in rawScores)
            {
                if (raw is not null)
                {
                    mapped.Add((raw, ChuniMapper.MapScore(raw, catalog)));
                }
            }

            var ajc = 0;
            var aj = 0;
            var fcOnly = 0;
            var fullChain = 0;
            foreach (var (_, chart) in mapped)
            {
                switch ((chart.FullCombo ?? string.Empty).Trim().ToLowerInvariant())
                {
                    case "alljusticecritical":
                        ajc++;
                        break;
                    case "alljustice":
                        aj++;
                        break;
                    case "fullcombo":
                        fcOnly++;
                        break;
                }

                if (!string.IsNullOrWhiteSpace(chart.FullChain))
                {
                    fullChain++;
                }
            }

            var scores = mapped
                .OrderByDescending(item => item.Chart.Rating)
                .ThenByDescending(item => item.Chart.Score)
                .Select(item => MapChuniNormalized(item.Raw, item.Chart))
                .ToList();
            var summary = new OAuthScoresSummary
            {
                Total = scores.Count,
                AjcCount = ajc,
                AjCount = aj,
                FcOnlyCount = fcOnly,
                FcTotalCount = ajc + aj + fcOnly,
                FullChainCount = fullChain,
            };

            _logger.LogInformation("OAuth scores ok: game=chunithm, total={Total}, elapsedMs={ElapsedMs}", scores.Count, started.ElapsedMilliseconds);
            return ForCurrentAccount(token, new OAuthScoresResponse("chunithm", player.Name ?? string.Empty, scores.Count, scores, summary));
        }
    }

    // ---------- friends / ranking / collections ----------

    public async Task<OAuthFriendsResponse> GetFriendsAsync(CancellationToken ct)
    {
        var token = await _session.GetGrantAsync(ct).ConfigureAwait(false);
        try
        {
            var response = await CallWithRefreshAsync(token, t => _api.GetFriendsAsync(t, ct), ct).ConfigureAwait(false);
            var mapped = OAuthMapper.MapFriends(response);
            _logger.LogInformation("OAuth friends ok: count={Count}", mapped.Friends.Count);
            return ForCurrentAccount(token, mapped);
        }
        catch (ApiException)
        {
            throw;
        }
        catch (OAuthUpstreamException ex) when (ex.Kind == OAuthUpstreamKind.NotFound)
        {
            // The public lxns OAuth API documents no friends endpoint; /api/v0/user/friends
            // answers 404 for every account. Report it as unavailable rather than "no friends".
            _logger.LogInformation("OAuth friends endpoint is not provided by upstream");
            throw new ApiException(OAuthErrors.FriendsUnavailable());
        }
        catch (OAuthUpstreamException ex)
        {
            throw await MapDataFailureAsync("friends", token, ex).ConfigureAwait(false);
        }
    }

    public async Task<OAuthRankingResponse> GetFriendRankingAsync(
        string? game,
        int songId,
        int levelIndex,
        string? songType,
        CancellationToken ct)
    {
        var normalizedGame = NormalizeGame(game);
        if (songId <= 0)
        {
            throw new ApiException(OAuthErrors.InvalidRequest("song_id 必须是正整数"));
        }

        if (levelIndex is < 0 or > 5)
        {
            throw new ApiException(OAuthErrors.InvalidRequest("level_index 必须在 0 到 5 之间"));
        }

        var normalizedSongType = NormalizeSongType(songType);
        var token = await _session.GetGrantAsync(ct).ConfigureAwait(false);

        var entries = await FetchCollectionListAsync(
            "ranking",
            token,
            t => _api.GetFriendRankingAsync(
                t,
                normalizedGame,
                songId,
                levelIndex,
                normalizedGame == "maimai" ? normalizedSongType : null,
                ct),
            ct,
            notFoundUnavailable: true).ConfigureAwait(false);

        var ranking = entries
            .Where(entry => entry is not null)
            .Select(OAuthMapper.MapRankingEntry)
            .ToList();
        _logger.LogInformation("OAuth ranking ok: game={Game}, count={Count}", normalizedGame, ranking.Count);
        return ForCurrentAccount(token, new OAuthRankingResponse(normalizedGame, songId, levelIndex, ranking));
    }

    // ---------- single-chart history ----------

    public async Task<IReadOnlyList<PlayedChart>> GetMaimaiHistoryAsync(
        int songId,
        int difficultyIndex,
        string? songType,
        CancellationToken ct)
    {
        if (songId <= 0)
        {
            throw new ApiException(OAuthErrors.InvalidRequest("song_id 必须是正整数"));
        }

        if (difficultyIndex is < 0 or > 5)
        {
            throw new ApiException(OAuthErrors.InvalidRequest("level_index 必须在 0 到 5 之间"));
        }

        var normalizedSongType = NormalizeSongType(songType);
        var token = await _session.GetGrantAsync(ct).ConfigureAwait(false);
        var raw = await FetchRequiredAsync(
            "maimai_history",
            token,
            t => _api.GetMaimaiScoreHistoryAsync(t, songId, difficultyIndex, normalizedSongType, ct),
            ct).ConfigureAwait(false);
        var catalog = await _maimaiMetadata.GetAsync(ct).ConfigureAwait(false);
        var history = LxnsMapper.MapHistory(raw, catalog);
        _logger.LogInformation("OAuth maimai history ok: songId={SongId}, levelIndex={LevelIndex}, count={Count}", songId, difficultyIndex, history.Count);
        return ForCurrentAccount(token, history);
    }

    public async Task<IReadOnlyList<ChuniPlayedChart>> GetChuniHistoryAsync(
        int songId,
        int difficultyIndex,
        CancellationToken ct)
    {
        if (songId <= 0)
        {
            throw new ApiException(OAuthErrors.InvalidRequest("song_id 必须是正整数"));
        }

        if (difficultyIndex is < 0 or > 5)
        {
            throw new ApiException(OAuthErrors.InvalidRequest("level_index 必须在 0 到 5 之间"));
        }

        var token = await _session.GetGrantAsync(ct).ConfigureAwait(false);
        var raw = await FetchRequiredAsync(
            "chuni_history",
            token,
            t => _api.GetChuniScoreHistoryAsync(t, songId, difficultyIndex, ct),
            ct).ConfigureAwait(false);
        var catalog = await _chuniMetadata.GetAsync(ct).ConfigureAwait(false);
        var history = ChuniMapper.MapHistory(raw, catalog);
        _logger.LogInformation("OAuth chuni history ok: songId={SongId}, levelIndex={LevelIndex}, count={Count}", songId, difficultyIndex, history.Count);
        return ForCurrentAccount(token, history);
    }

    public async Task<OAuthCollectionsResponse> GetCollectionsAsync(string? game, string? type, CancellationToken ct)
    {
        var normalizedGame = NormalizeGame(game);
        var normalizedType = (type ?? string.Empty).Trim().ToLowerInvariant();
        // Upstream OAuth collection endpoints that actually exist:
        //   maimai   -> trophies, icons, plates, frames
        //   chunithm -> trophies, icons, plates, characters
        // maimai characters and chunithm frames answer 404/500 upstream, so never call them.
        var allowedTypes = normalizedGame == "chunithm"
            ? new[] { "trophies", "icons", "plates", "characters" }
            : new[] { "trophies", "icons", "plates", "frames" };
        if (!allowedTypes.Contains(normalizedType, StringComparer.Ordinal))
        {
            throw new ApiException(OAuthErrors.InvalidRequest(
                normalizedGame == "chunithm"
                    ? "chunithm 的 type 仅支持 trophies、icons、plates、characters"
                    : "maimai 的 type 仅支持 trophies、icons、plates、frames"));
        }

        var token = await _session.GetGrantAsync(ct).ConfigureAwait(false);
        var items = await FetchCollectionListAsync(
            "collections",
            token,
            t => _api.GetCollectionsAsync(t, normalizedGame, normalizedType, ct),
            ct).ConfigureAwait(false);

        var mapped = items
            .Where(item => item is not null)
            .Select(OAuthMapper.MapCollectionItem)
            .ToList();
        _logger.LogInformation("OAuth collections ok: game={Game}, type={Type}, count={Count}", normalizedGame, normalizedType, mapped.Count);
        return ForCurrentAccount(token, new OAuthCollectionsResponse(normalizedGame, normalizedType, mapped));
    }

    // ---------- upstream call helpers ----------

    // A switch or logout bumps the selection. Discard a payload captured for the previous one
    // instead of handing the caller's new account another account's scores.
    private T ForCurrentAccount<T>(OAuthSessionService.Grant token, T value)
    {
        _session.CheckSelection(token.Selection);
        return value;
    }

    /// <summary>
    /// Performs one authorized resource call. If the upstream answers 401 (e.g. the access token
    /// was revoked or the local clock is behind), a single-flight refresh is forced and the
    /// original request is retried once with the new access token. Only a refresh failure, or a
    /// second 401 after a successful refresh, ends the session with 401 oauth_required.
    /// </summary>
    private async Task<T> CallWithRefreshAsync<T>(OAuthSessionService.Grant token, Func<string, Task<T>> call, CancellationToken ct)
    {
        try
        {
            return await call(token.State.AccessToken).ConfigureAwait(false);
        }
        catch (OAuthUpstreamException ex) when (ex.Kind == OAuthUpstreamKind.Unauthorized)
        {
            _logger.LogWarning("OAuth upstream rejected access token; refreshing once and retrying");
            var refreshed = await _session.RefreshAsync(token, ct).ConfigureAwait(false);
            try
            {
                return await call(refreshed.State.AccessToken).ConfigureAwait(false);
            }
            catch (OAuthUpstreamException retry) when (retry.Kind == OAuthUpstreamKind.Unauthorized)
            {
                await _session.InvalidateTokenAsync(refreshed).ConfigureAwait(false);
                _logger.LogWarning("OAuth upstream rejected the refreshed access token");
                throw new ApiException(OAuthErrors.Required());
            }
        }
    }

    private async Task<T> FetchRequiredPlayerAsync<T>(string game, OAuthSessionService.Grant token, Func<string, Task<T>> call, CancellationToken ct)
    {
        try
        {
            return await CallWithRefreshAsync(token, call, ct).ConfigureAwait(false);
        }
        catch (ApiException)
        {
            throw;
        }
        catch (OAuthUpstreamException ex) when (ex.Kind == OAuthUpstreamKind.Forbidden)
        {
            throw new ApiException(OAuthErrors.Forbidden());
        }
        catch (OAuthUpstreamException ex) when (ex.Kind == OAuthUpstreamKind.NotFound)
        {
            throw new ApiException(OAuthErrors.PlayerNotBound(game));
        }
        catch (OAuthUpstreamException)
        {
            throw new ApiException(OAuthErrors.Upstream());
        }
    }

    private async Task<T> FetchRequiredAsync<T>(string endpoint, OAuthSessionService.Grant token, Func<string, Task<T>> call, CancellationToken ct)
    {
        try
        {
            return await CallWithRefreshAsync(token, call, ct).ConfigureAwait(false);
        }
        catch (ApiException)
        {
            throw;
        }
        catch (OAuthUpstreamException ex)
        {
            throw await MapDataFailureAsync(endpoint, token, ex).ConfigureAwait(false);
        }
    }

    private async Task<List<T>> FetchScoresListAsync<T>(OAuthSessionService.Grant token, Func<string, Task<List<T>>> call, CancellationToken ct)
    {
        try
        {
            return await CallWithRefreshAsync(token, call, ct).ConfigureAwait(false) ?? new List<T>();
        }
        catch (ApiException)
        {
            throw;
        }
        catch (OAuthUpstreamException ex) when (ex.Kind == OAuthUpstreamKind.NotFound)
        {
            // A player may simply have no uploaded scores yet.
            return new List<T>();
        }
        catch (OAuthUpstreamException ex)
        {
            throw await MapDataFailureAsync("scores", token, ex).ConfigureAwait(false);
        }
    }

    private async Task<List<T>> FetchCollectionListAsync<T>(string endpoint, OAuthSessionService.Grant token, Func<string, Task<List<T>>> call, CancellationToken ct, bool notFoundUnavailable = false)
    {
        try
        {
            return await CallWithRefreshAsync(token, call, ct).ConfigureAwait(false) ?? new List<T>();
        }
        catch (ApiException)
        {
            throw;
        }
        catch (OAuthUpstreamException ex) when (ex.Kind == OAuthUpstreamKind.NotFound)
        {
            if (notFoundUnavailable) throw new ApiException(OAuthErrors.FriendsUnavailable());
            return new List<T>();
        }
        catch (OAuthUpstreamException ex)
        {
            throw await MapDataFailureAsync(endpoint, token, ex).ConfigureAwait(false);
        }
    }

    private async Task<ApiException> MapDataFailureAsync(string endpoint, OAuthSessionService.Grant token, OAuthUpstreamException ex)
    {
        if (ex.Kind == OAuthUpstreamKind.Unauthorized)
        {
            await _session.InvalidateTokenAsync(token).ConfigureAwait(false);
            _logger.LogWarning("OAuth data unauthorized: endpoint={Endpoint}", endpoint);
            return new ApiException(OAuthErrors.Required());
        }

        if (ex.Kind == OAuthUpstreamKind.Forbidden)
        {
            _logger.LogWarning("OAuth data forbidden: endpoint={Endpoint}", endpoint);
            return new ApiException(OAuthErrors.Forbidden());
        }

        _logger.LogWarning("OAuth data failed: endpoint={Endpoint}, kind={Kind}, status={Status}", endpoint, ex.Kind, ex.StatusCode ?? 0);
        return new ApiException(OAuthErrors.Upstream());
    }

    private async Task<FetchResult<T>> FetchOptionalAsync<T>(string endpoint, OAuthSessionService.Grant token, Func<string, Task<T>> call, CancellationToken ct)
    {
        try
        {
            return FetchResult<T>.Ok(await CallWithRefreshAsync(token, call, ct).ConfigureAwait(false));
        }
        catch (ApiException)
        {
            throw;
        }
        catch (OAuthUpstreamException ex)
        {
            _logger.LogWarning("OAuth snapshot source degraded: endpoint={Endpoint}, kind={Kind}, status={Status}", endpoint, ex.Kind, ex.StatusCode ?? 0);
            return FetchResult<T>.Failed(MapFailureKind(ex.Kind));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning("OAuth snapshot source degraded: endpoint={Endpoint}, errorType={ErrorType}", endpoint, ex.GetType().Name);
            return FetchResult<T>.Failed(UpstreamFailureKind.BadResponse);
        }
    }

    private static UpstreamFailureKind MapFailureKind(OAuthUpstreamKind kind) => kind switch
    {
        OAuthUpstreamKind.Unauthorized => UpstreamFailureKind.Unauthorized,
        OAuthUpstreamKind.Forbidden => UpstreamFailureKind.Forbidden,
        OAuthUpstreamKind.NotFound => UpstreamFailureKind.NotFound,
        OAuthUpstreamKind.BadRequest => UpstreamFailureKind.BadRequest,
        OAuthUpstreamKind.RateLimited => UpstreamFailureKind.RateLimited,
        OAuthUpstreamKind.Timeout => UpstreamFailureKind.Timeout,
        OAuthUpstreamKind.Network => UpstreamFailureKind.Network,
        OAuthUpstreamKind.ServerError => UpstreamFailureKind.ServerError,
        _ => UpstreamFailureKind.BadResponse,
    };

    // ---------- normalization helpers ----------

    private static string NormalizeGame(string? game)
    {
        var normalized = (game ?? string.Empty).Trim().ToLowerInvariant();
        return normalized is "maimai" or "chunithm"
            ? normalized
            : throw new ApiException(OAuthErrors.InvalidRequest("game 仅支持 maimai 或 chunithm"));
    }

    private static string? NormalizeSongType(string? songType)
    {
        var trimmed = (songType ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return null;
        }

        if (trimmed.Length > 16 || !trimmed.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '_' or '-'))
        {
            throw new ApiException(OAuthErrors.InvalidRequest("song_type 参数无效"));
        }

        return trimmed;
    }

    private static OAuthNormalizedScore MapMaimaiNormalized(LxnsScore raw, ChartScore chart) => new()
    {
        Lxns = raw.RawScore,
        SongId = chart.SongId,
        Title = chart.Title,
        Artist = chart.Artist,
        ChartType = LxnsMapper.TypeToApiString(chart.Type),
        DifficultyIndex = (int)chart.Difficulty,
        DifficultyName = chart.Difficulty.ToDisplayName(),
        Level = chart.Level,
        Constant = chart.Constant,
        Achievements = chart.Achievements,
        DxScore = chart.DxScore,
        DxStar = chart.DxStar,
        DxRating = chart.DxRating,
        Fc = FcToApiString(chart.Fc),
        Fs = FsToApiString(chart.Fs),
        CoverUrl = chart.CoverUrl,
        PlayTime = TimeParser.Parse(raw.PlayTime),
        UploadTime = TimeParser.Parse(raw.UploadTime),
    };

    private static OAuthNormalizedScore MapChuniNormalized(LxnsChuniScore raw, ChuniChartScore chart) => new()
    {
        Lxns = raw.RawScore,
        SongId = chart.SongId,
        Title = chart.Title,
        Artist = chart.Artist,
        ChartType = string.Empty,
        DifficultyIndex = chart.DifficultyIndex,
        DifficultyName = chart.DifficultyName,
        Level = chart.Level,
        Constant = chart.Constant,
        Score = chart.Score,
        Rating = chart.Rating,
        OverPower = chart.OverPower,
        Clear = chart.Clear,
        FullCombo = chart.FullCombo,
        FullChain = chart.FullChain,
        Rank = chart.Rank,
        CoverUrl = chart.CoverUrl,
        PlayTime = TimeParser.Parse(raw.PlayTime),
        UploadTime = TimeParser.Parse(raw.UploadTime),
    };

    private static string? FcToApiString(FcType fc) => fc switch
    {
        FcType.ApPlus => "app",
        FcType.Ap => "ap",
        FcType.FcPlus => "fcp",
        FcType.Fc => "fc",
        _ => null,
    };

    private static string? FsToApiString(FsType fs) => fs switch
    {
        FsType.FdxPlus => "fsdp",
        FsType.Fdx => "fsd",
        FsType.FsPlus => "fsp",
        FsType.Fs => "fs",
        FsType.Sync => "sync",
        _ => null,
    };
}
