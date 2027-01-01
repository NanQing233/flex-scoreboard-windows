using FlexScoreboard.Backend.Lxns;
using FlexScoreboard.Backend.Services;
using FlexScoreboard.Core.Models;

namespace FlexScoreboard.Backend.Tests;

public class ChuniSnapshotServiceTests
{
    private static (ChuniSnapshotService Service, FakeChuniApi Api, MutableTimeProvider Time, CapturingLogger<ChuniSnapshotService> Log) CreateService(
        IChuniMetadataSource? metadataSource = null)
    {
        var api = new FakeChuniApi();
        var time = new MutableTimeProvider(ChuniTestData.FetchedAt);
        var metadata = new ChuniMetadataProvider(
            metadataSource ?? FakeChuniMetadataSource.Returning(ChuniTestData.FullCatalog),
            ChuniMetadataProvider.DefaultTtl,
            time);
        var log = new CapturingLogger<ChuniSnapshotService>();
        return (new ChuniSnapshotService(api, metadata, log, time), api, time, log);
    }

    private static LxnsChuniRatingTrendPoint TrendPoint(string date, double rating, double bests, double selections, double? recents = null, double? newBests = null)
        => new()
        {
            Date = date,
            Rating = rating,
            BestsRating = bests,
            SelectionsRating = selections,
            RecentsRating = recents,
            NewBestsRating = newBests,
        };

    [Theory]
    [InlineData("weibo", "888888888888888", 400, "invalid_mode")]
    [InlineData("friend", "888888888888888", 400, "invalid_mode")]
    [InlineData("qqq", "888888888888888", 400, "invalid_mode")]
    [InlineData("", "888888888888888", 400, "invalid_mode")]
    [InlineData("friendCode", "", 400, "invalid_value")]
    [InlineData("friendCode", "abc", 400, "invalid_value")]
    [InlineData("friendCode", "../888888888888888", 400, "invalid_value")]
    [InlineData("friendCode", "888888888888888/scores", 400, "invalid_value")]
    [InlineData("friendCode", "123456789012345678901", 400, "invalid_value")]
    [InlineData("qq", "abc", 400, "invalid_value")]
    public async Task Invalid_mode_or_value_is_rejected_with_400_before_any_upstream_call(
        string mode,
        string value,
        int expectedStatus,
        string expectedCode)
    {
        var (service, api, _, log) = CreateService();

        var exception = await Assert.ThrowsAsync<ApiException>(() => service.GetSnapshotAsync(mode, value, CancellationToken.None));

        Assert.Equal(expectedStatus, exception.Error.StatusCode);
        Assert.Equal(expectedCode, exception.Error.Code);
        Assert.Matches("[\u4e00-\u9fff]", exception.Error.Message);
        Assert.Empty(api.Calls);
        Assert.DoesNotContain("888888888888888", log.AllText);
    }

    [Theory]
    [InlineData("friendCode")]
    [InlineData("friend_code")]
    [InlineData("FRIENDCODE")]
    [InlineData("Friend-Code")]
    [InlineData(" friend_code ")]
    public async Task Friend_code_aliases_are_accepted_and_trimmed(string mode)
    {
        var (service, api, _, log) = CreateService();

        var snapshot = await service.GetSnapshotAsync(mode, " 888888888888888 ", CancellationToken.None);

        Assert.Equal("理论值", snapshot.Player.Name);
        Assert.Equal("chuni_player:888888888888888", api.Calls[0]);
        Assert.DoesNotContain(api.Calls, call => call.StartsWith("chuni_player_qq", StringComparison.Ordinal));
        Assert.Contains("chuni_bests:888888888888888", api.Calls);
        Assert.DoesNotContain("888888888888888", log.AllText);
    }

    [Fact]
    public async Task Qq_mode_resolves_the_bound_friend_code_and_uses_it_for_all_chuni_endpoints()
    {
        var (service, api, _, log) = CreateService();
        api.Recents = (_, _) => Task.FromResult(new List<LxnsChuniScore>
        {
            ChuniTestData.WithTimes(ChuniTestData.Score(41, 0, 16.0), playTime: "2026-12-19T07:55:00Z"),
        });

        var snapshot = await service.GetSnapshotAsync("QQ", " 123456789 ", CancellationToken.None);

        Assert.Equal("QQ 中二玩家", snapshot.Player.Name);
        Assert.Equal(777777777777777L, snapshot.Player.FriendCode);
        Assert.Equal("https://assets2.lxns.net/chunithm/character/2.png", snapshot.Player.AvatarUrl);
        Assert.Contains("chuni_player_qq:123456789", api.Calls);
        Assert.Contains("chuni_bests:777777777777777", api.Calls);
        Assert.Contains("chuni_recents:777777777777777", api.Calls);
        Assert.Contains("chuni_scores:777777777777777", api.Calls);
        Assert.Contains("chuni_trend:777777777777777", api.Calls);
        Assert.Contains("chuni_heatmap:777777777777777", api.Calls);
        Assert.Contains("chuni_score_history:777777777777777:41:0", api.Calls);
        Assert.DoesNotContain(api.Calls, call => call.Contains("123456789", StringComparison.Ordinal) && !call.StartsWith("chuni_player_qq:", StringComparison.Ordinal));
        Assert.DoesNotContain("123456789", log.AllText);
        Assert.DoesNotContain("777777777777777", log.AllText);
    }

    [Fact]
    public async Task Qq_lookup_without_a_bound_friend_code_returns_404_and_skips_other_endpoints()
    {
        var (service, api, _, log) = CreateService();
        api.PlayerByQq = (_, _) => Task.FromResult(new LxnsChuniPlayer { Name = "QQ 中二玩家", FriendCode = 0 });

        var exception = await Assert.ThrowsAsync<ApiException>(() => service.GetSnapshotAsync("qq", "123456789", CancellationToken.None));

        Assert.Equal(404, exception.Error.StatusCode);
        Assert.Equal("player_not_found", exception.Error.Code);
        Assert.Equal(new[] { "chuni_player_qq:123456789" }, api.Calls);
        Assert.Contains("mode=qq", log.AllText);
        Assert.DoesNotContain("123456789", log.AllText);
    }

    [Theory]
    [InlineData(UpstreamFailureKind.Unauthorized, 502, "upstream_auth_failed")]
    [InlineData(UpstreamFailureKind.Forbidden, 403, "player_forbidden")]
    [InlineData(UpstreamFailureKind.BadRequest, 400, "invalid_player_id")]
    [InlineData(UpstreamFailureKind.NotFound, 404, "player_not_found")]
    [InlineData(UpstreamFailureKind.RateLimited, 429, "upstream_rate_limited")]
    [InlineData(UpstreamFailureKind.Timeout, 504, "upstream_timeout")]
    [InlineData(UpstreamFailureKind.Network, 502, "upstream_unreachable")]
    [InlineData(UpstreamFailureKind.ServerError, 502, "upstream_error")]
    [InlineData(UpstreamFailureKind.BadResponse, 502, "upstream_error")]
    public async Task Player_failure_maps_to_contract_error_and_does_not_call_other_endpoints(
        UpstreamFailureKind kind,
        int expectedStatus,
        string expectedCode)
    {
        var (service, api, _, log) = CreateService();
        api.PlayerByFriendCode = (_, _) => Task.FromException<LxnsChuniPlayer>(new UpstreamException(kind, 500));

        var exception = await Assert.ThrowsAsync<ApiException>(() => service.GetSnapshotAsync("friendCode", "888888888888888", CancellationToken.None));

        Assert.Equal(expectedStatus, exception.Error.StatusCode);
        Assert.Equal(expectedCode, exception.Error.Code);
        Assert.Matches("[\u4e00-\u9fff]", exception.Error.Message);
        Assert.Equal(new[] { "chuni_player:888888888888888" }, api.Calls);
        Assert.Contains("Chunithm snapshot lookup failed", log.AllText);
        Assert.Contains("mode=friendCode", log.AllText);
        Assert.Contains($"error={expectedCode}", log.AllText);
        Assert.DoesNotContain("888888888888888", log.AllText);
        Assert.DoesNotContain("Upstream request failed", log.AllText);
    }

    [Fact]
    public async Task Sample_like_player_degrades_recents_scores_and_history_with_warnings_and_pool_counts()
    {
        var (service, api, time, log) = CreateService();
        var bests = Enumerable.Range(0, 30)
            .Select(i => ChuniTestData.Score(1 + i, 3, 17.85 - i * 0.01))
            .ToList();
        var newBests = Enumerable.Range(0, 20)
            .Select(i => ChuniTestData.Score(101 + i, 3, 17.75 - i * 0.01))
            .ToList();
        api.Bests = (_, _) => Task.FromResult(ChuniTestData.Bests(bests, selections: Array.Empty<LxnsChuniScore>(), newBests: newBests));
        api.Recents = (_, _) => Task.FromException<List<LxnsChuniScore>>(new UpstreamException(UpstreamFailureKind.NotFound, 404));
        api.SimpleScores = (_, _) => Task.FromException<List<LxnsChuniSimpleScore>>(new UpstreamException(UpstreamFailureKind.NotFound, 404));
        api.Trend = (_, _) => Task.FromResult(new List<LxnsChuniRatingTrendPoint>());
        api.Heatmap = (_, _) => Task.FromResult(new Dictionary<string, int>());
        api.History = (_, _, _, _) => Task.FromException<List<LxnsChuniScore>>(new UpstreamException(UpstreamFailureKind.BadResponse, 200));

        var snapshot = await service.GetSnapshotAsync("friendCode", "888888888888888", CancellationToken.None);

        Assert.Equal(30, snapshot.Best30.Count);
        Assert.Equal(20, snapshot.New20.Count);
        Assert.Empty(snapshot.Selections);
        Assert.Empty(snapshot.Recents);
        Assert.Empty(snapshot.RatingTrend);
        Assert.Empty(snapshot.UploadHeatmap);
        Assert.Equal(3, snapshot.Warnings.Count);
        Assert.Contains(snapshot.Warnings, w => w == "Recent 缓存不可用，最近游玩记录暂无法显示");
        Assert.Contains(snapshot.Warnings, w => w.Contains("简化成绩接口不可用") && w.Contains("AJ/FC 统计仅包含详细缓存"));
        Assert.Contains(snapshot.Warnings, w => w == "单曲历史暂不可用");
        Assert.DoesNotContain(snapshot.Warnings, w => w.Contains("趋势") || w.Contains("热力图"));

        // 50 distinct detailed charts in the pool, all AJC + full chain in this fixture.
        Assert.Equal(50, snapshot.ScoresTotal);
        Assert.Equal(50, snapshot.AjcCount);
        Assert.Equal(0, snapshot.AjCount);
        Assert.Equal(0, snapshot.FcOnlyCount);
        Assert.Equal(50, snapshot.FcTotalCount);
        Assert.Equal(50, snapshot.FullChainCount);

        // Featured falls back to Best30[0]; history failure keeps the chart with an empty history.
        Assert.NotNull(snapshot.FeaturedSongProgress);
        Assert.Equal(1, snapshot.FeaturedSongProgress!.Chart.SongId);
        Assert.Equal("Master", snapshot.FeaturedSongProgress.Chart.DifficultyName);
        Assert.Empty(snapshot.FeaturedSongProgress.History);
        Assert.Contains("chuni_score_history:888888888888888:1:3", api.Calls);
        Assert.Contains("chuni_trend:888888888888888", api.Calls);
        Assert.Contains("chuni_heatmap:888888888888888", api.Calls);
        Assert.Equal(time.GetUtcNow(), snapshot.FetchedAt);
        Assert.Contains("Chunithm snapshot lookup succeeded", log.AllText);
        Assert.DoesNotContain("888888888888888", log.AllText);
    }

    [Fact]
    public async Task All_sources_succeed_yields_zero_warnings_and_all_fields()
    {
        var (service, api, _, log) = CreateService();
        api.Bests = (_, _) => Task.FromResult(ChuniTestData.Bests(
            bests: new[] { ChuniTestData.Score(1, 3, 17.8, fullCombo: "alljusticecritical", fullChain: "fullchain") },
            selections: new[] { ChuniTestData.Score(3, 4, 16.9, fullCombo: "fullcombo", fullChain: null) },
            newBests: new[] { ChuniTestData.Score(2, 3, 17.2, fullCombo: "alljustice", fullChain: "fullchain2") }));
        api.Recents = (_, _) => Task.FromResult(new List<LxnsChuniScore>
        {
            ChuniTestData.WithTimes(ChuniTestData.Score(41, 0, 16.10, 1002000, 40.0, fullCombo: "fullcombo", fullChain: "fullchain"), playTime: "2026-12-19T07:55:00Z", uploadTime: "2026-12-19T10:23:31Z"),
        });
        api.SimpleScores = (_, _) => Task.FromResult(new List<LxnsChuniSimpleScore>
        {
            ChuniTestData.Simple(1, fullCombo: "alljusticecritical", fullChain: "fullchain"),
            ChuniTestData.Simple(2, fullCombo: "alljustice", fullChain: null),
            ChuniTestData.Simple(3, fullCombo: "fullcombo", fullChain: "fullchain2"),
            ChuniTestData.Simple(4, fullCombo: null, fullChain: null),
        });
        api.Trend = (_, _) => Task.FromResult(new List<LxnsChuniRatingTrendPoint>
        {
            TrendPoint("2026-12-19", 17.41, 17.85, 17.20, 16.10, 17.70),
        });
        api.Heatmap = (_, _) => Task.FromResult(new Dictionary<string, int>
        {
            ["2026-01-03"] = 56,
            ["2025-07-29"] = 671,
        });
        api.History = (_, songId, levelIndex, _) =>
        {
            Assert.Equal(41, songId);
            Assert.Equal(0, levelIndex);
            return Task.FromResult(new List<LxnsChuniScore>
            {
                ChuniTestData.WithTimes(ChuniTestData.Score(41, 0, 16.30, 1005000, 45.0), playTime: "2026-12-19T07:55:00Z"),
                ChuniTestData.WithTimes(ChuniTestData.Score(41, 0, 15.90, 995000, 35.0), playTime: "2026-12-17T06:00:00Z"),
            });
        };

        var snapshot = await service.GetSnapshotAsync("friendCode", "888888888888888", CancellationToken.None);

        Assert.Empty(snapshot.Warnings);
        Assert.Equal(1, snapshot.Best30.Count);
        Assert.Equal(1, snapshot.New20.Count);
        Assert.Equal(1, snapshot.Selections.Count);
        Assert.Equal(1, snapshot.Recents.Count);
        Assert.Equal(1, snapshot.RatingTrend.Count);
        Assert.Equal(2, snapshot.UploadHeatmap.Count);
        Assert.Equal(1, snapshot.AjcCount);
        Assert.Equal(1, snapshot.AjCount);
        Assert.Equal(1, snapshot.FcOnlyCount);
        Assert.Equal(3, snapshot.FcTotalCount);
        Assert.Equal(2, snapshot.FullChainCount);
        Assert.Equal(4, snapshot.ScoresTotal);
        Assert.NotNull(snapshot.FeaturedSongProgress);
        Assert.Equal(41, snapshot.FeaturedSongProgress!.Chart.SongId);
        Assert.Equal("Basic", snapshot.FeaturedSongProgress.Chart.DifficultyName);
        Assert.Equal(2, snapshot.FeaturedSongProgress.History.Count);
        Assert.Equal(new[] { 15.90, 16.30 }, snapshot.FeaturedSongProgress.History.Select(h => h.Chart.Rating).ToArray());
        Assert.Equal(new DateTimeOffset(2026, 12, 17, 6, 0, 0, TimeSpan.Zero), snapshot.FeaturedSongProgress.History[0].PlayedAt);
        Assert.Equal(new DateTimeOffset(2026, 12, 19, 7, 55, 0, TimeSpan.Zero), snapshot.FeaturedSongProgress.History[1].PlayedAt);
        Assert.Contains("chuni_trend:888888888888888", api.Calls);
        Assert.Contains("chuni_heatmap:888888888888888", api.Calls);
        Assert.Contains("chuni_score_history:888888888888888:41:0", api.Calls);
        Assert.Contains("Chunithm snapshot lookup succeeded", log.AllText);
        Assert.Contains("best30=1", log.AllText);
        Assert.Contains("new20=1", log.AllText);
        Assert.Contains("selections=1", log.AllText);
        Assert.Contains("recents=1", log.AllText);
        Assert.Contains("trend=1", log.AllText);
        Assert.Contains("heatmap=2", log.AllText);
        Assert.Contains("history=2", log.AllText);
        Assert.Contains("ajc=1", log.AllText);
        Assert.Contains("aj=1", log.AllText);
        Assert.Contains("fcOnly=1", log.AllText);
        Assert.Contains("fcTotal=3", log.AllText);
        Assert.Contains("fullChain=2", log.AllText);
        Assert.Contains("scoresTotal=4", log.AllText);
        Assert.Contains("warnings=0", log.AllText);
        Assert.DoesNotContain("888888888888888", log.AllText);
    }

    [Theory]
    [InlineData(0, "Basic")]
    [InlineData(3, "Master")]
    [InlineData(5, "World's End")]
    public async Task History_request_uses_the_featured_charts_song_and_level_index_without_song_type(int levelIndex, string expectedDifficultyName)
    {
        var (service, api, _, _) = CreateService();
        api.Recents = (_, _) => Task.FromResult(new List<LxnsChuniScore>
        {
            ChuniTestData.WithTimes(ChuniTestData.Score(1911, levelIndex, 16.0), playTime: "2026-12-19T07:55:00Z"),
        });

        var snapshot = await service.GetSnapshotAsync("friendCode", "888888888888888", CancellationToken.None);

        Assert.Contains($"chuni_score_history:888888888888888:1911:{levelIndex}", api.Calls);
        Assert.DoesNotContain(api.Calls, call => call.StartsWith("chuni_score_history", StringComparison.Ordinal) && call.Contains(":dx", StringComparison.Ordinal));
        Assert.NotNull(snapshot.FeaturedSongProgress);
        Assert.Equal(1911, snapshot.FeaturedSongProgress!.Chart.SongId);
        Assert.Equal(levelIndex, snapshot.FeaturedSongProgress.Chart.DifficultyIndex);
        Assert.Equal(expectedDifficultyName, snapshot.FeaturedSongProgress.Chart.DifficultyName);
    }

    [Fact]
    public async Task No_featured_chart_skips_the_history_request_and_returns_null_progress()
    {
        var (service, api, _, _) = CreateService();
        api.Bests = (_, _) => Task.FromResult(new LxnsChuniBests());
        api.Recents = (_, _) => Task.FromException<List<LxnsChuniScore>>(new UpstreamException(UpstreamFailureKind.NotFound, 404));

        var snapshot = await service.GetSnapshotAsync("friendCode", "888888888888888", CancellationToken.None);

        Assert.Null(snapshot.FeaturedSongProgress);
        Assert.DoesNotContain(api.Calls, call => call.StartsWith("chuni_score_history", StringComparison.Ordinal));
        Assert.Contains("chuni_trend:888888888888888", api.Calls);
        Assert.Contains("chuni_heatmap:888888888888888", api.Calls);
        Assert.DoesNotContain(snapshot.Warnings, w => w.Contains("单曲历史"));
    }

    [Fact]
    public async Task Trend_heatmap_and_history_failures_degrade_with_warnings_and_keep_the_snapshot()
    {
        var (service, api, _, log) = CreateService();
        api.Recents = (_, _) => Task.FromResult(new List<LxnsChuniScore>
        {
            ChuniTestData.WithTimes(ChuniTestData.Score(41, 0, 16.0), playTime: "2026-12-19T07:55:00Z"),
        });
        api.Trend = (_, _) => Task.FromException<List<LxnsChuniRatingTrendPoint>>(new UpstreamException(UpstreamFailureKind.Forbidden, 403));
        api.Heatmap = (_, _) => Task.FromException<Dictionary<string, int>>(new UpstreamException(UpstreamFailureKind.Timeout, null));
        api.History = (_, _, _, _) => Task.FromException<List<LxnsChuniScore>>(new UpstreamException(UpstreamFailureKind.NotFound, 404));

        var snapshot = await service.GetSnapshotAsync("friendCode", "888888888888888", CancellationToken.None);

        Assert.Empty(snapshot.RatingTrend);
        Assert.Empty(snapshot.UploadHeatmap);
        Assert.NotNull(snapshot.FeaturedSongProgress);
        Assert.Equal(41, snapshot.FeaturedSongProgress!.Chart.SongId);
        Assert.Empty(snapshot.FeaturedSongProgress.History);
        Assert.Contains(snapshot.Warnings, w => w == "Rating 趋势需要玩家开启历史读取授权");
        Assert.Contains(snapshot.Warnings, w => w == "上传热力图暂不可用");
        Assert.Contains(snapshot.Warnings, w => w == "单曲历史暂不可用");
        Assert.Equal(1, snapshot.Best30.Count);
        Assert.Equal(1, snapshot.New20.Count);
        Assert.Contains("Chunithm snapshot lookup succeeded", log.AllText);
        Assert.DoesNotContain("888888888888888", log.AllText);
    }

    [Fact]
    public async Task Metadata_failure_still_returns_snapshot_with_catalog_warning_and_fallbacks()
    {
        var metadataSource = FakeChuniMetadataSource.Throwing(new UpstreamException(UpstreamFailureKind.Timeout, null));
        var (service, _, _, log) = CreateService(metadataSource);

        var snapshot = await service.GetSnapshotAsync("friendCode", "888888888888888", CancellationToken.None);

        Assert.Equal(1, snapshot.Best30.Count);
        Assert.Contains(snapshot.Warnings, w => w.Contains("曲目目录暂不可用"));
        Assert.Equal("Raw Chuni 1", snapshot.Best30[0].Title);
        Assert.Equal(string.Empty, snapshot.Best30[0].Artist);
        Assert.Equal(0d, snapshot.Best30[0].Constant);
        Assert.Equal("15+", snapshot.Best30[0].Level);
        Assert.Contains("Chunithm snapshot lookup succeeded", log.AllText);
        Assert.DoesNotContain("Upstream request failed", log.AllText);
        Assert.DoesNotContain("888888888888888", log.AllText);
    }

    [Fact]
    public async Task Unexpected_optional_exception_degrades_without_logging_raw_message()
    {
        var (service, api, _, log) = CreateService();
        api.Recents = (_, _) => Task.FromException<List<LxnsChuniScore>>(new InvalidOperationException("raw-chuni-optional-detail"));

        var snapshot = await service.GetSnapshotAsync("friendCode", "888888888888888", CancellationToken.None);

        Assert.Empty(snapshot.Recents);
        Assert.Contains(snapshot.Warnings, w => w == "Recent 缓存不可用，最近游玩记录暂无法显示");
        Assert.DoesNotContain("raw-chuni-optional-detail", log.AllText);
        Assert.Contains("InvalidOperationException", log.AllText);
        Assert.Contains("Chunithm snapshot lookup succeeded", log.AllText);
    }

    [Fact]
    public async Task Logs_never_contain_player_identifier_headers_or_upstream_urls()
    {
        var (service, _, _, log) = CreateService();

        await service.GetSnapshotAsync("friendCode", "888888888888888", CancellationToken.None);

        var text = log.AllText;
        Assert.Contains("Chunithm snapshot lookup started", text);
        Assert.Contains("Chunithm snapshot lookup succeeded", text);
        Assert.Contains("mode=friendCode", text);
        Assert.DoesNotContain("888888888888888", text);
        Assert.DoesNotContain("Authorization", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Bearer", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("maimai.lxns.net", text);
        Assert.DoesNotContain("/api/", text);
    }

    [Fact]
    public async Task Caller_cancellation_during_player_lookup_is_propagated()
    {
        var (service, api, _, _) = CreateService();
        api.PlayerByFriendCode = async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return ChuniTestData.Player();
        };
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.GetSnapshotAsync("friendCode", "888888888888888", cts.Token));
    }
}
