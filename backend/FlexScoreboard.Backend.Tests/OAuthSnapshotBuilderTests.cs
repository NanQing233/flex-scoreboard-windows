using FlexScoreboard.Backend.Lxns;
using FlexScoreboard.Backend.OAuth;
using FlexScoreboard.Backend.Services;
using FlexScoreboard.Core.Models;

namespace FlexScoreboard.Backend.Tests;

public class OAuthSnapshotBuilderTests
{
    private static readonly string[] ForbiddenWarningWords = { "落雪", "API", "后端", "缓存", "接口", "授权" };

    private static PlayerSnapshot BuildMaimai(
        FetchResult<LxnsBestScores>? bests = null,
        FetchResult<List<LxnsScore>>? scores = null,
        FetchResult<Dictionary<string, int>>? heatmap = null,
        FetchResult<List<LxnsScore>>? history = null,
        SongCatalog? catalog = null)
    {
        return OAuthMaimaiSnapshotBuilder.Build(
            TestData.Player(),
            bests ?? FetchResult<LxnsBestScores>.Ok(new LxnsBestScores()),
            scores ?? FetchResult<List<LxnsScore>>.Ok(new List<LxnsScore>()),
            heatmap ?? FetchResult<Dictionary<string, int>>.Ok(new Dictionary<string, int>()),
            catalog ?? TestData.FullCatalog,
            TestData.FetchedAt,
            history);
    }

    private static ChuniSnapshot BuildChuni(
        FetchResult<LxnsChuniBests>? bests = null,
        FetchResult<List<LxnsChuniScore>>? scores = null,
        FetchResult<Dictionary<string, int>>? heatmap = null,
        FetchResult<List<LxnsChuniScore>>? history = null,
        ChuniSongCatalog? catalog = null)
    {
        return OAuthChuniSnapshotBuilder.Build(
            ChuniTestData.Player(),
            bests ?? FetchResult<LxnsChuniBests>.Ok(new LxnsChuniBests()),
            scores ?? FetchResult<List<LxnsChuniScore>>.Ok(new List<LxnsChuniScore>()),
            heatmap ?? FetchResult<Dictionary<string, int>>.Ok(new Dictionary<string, int>()),
            catalog ?? ChuniTestData.FullCatalog,
            ChuniTestData.FetchedAt,
            history);
    }

    private static LxnsScore Timed(LxnsScore score, string? playTime = null, string? uploadTime = null)
    {
        if (playTime is not null)
        {
            score.PlayTime = TestData.Json("\"" + playTime + "\"");
        }

        if (uploadTime is not null)
        {
            score.UploadTime = TestData.Json("\"" + uploadTime + "\"");
        }

        return score;
    }

    private static LxnsChuniScore ChuniTimed(LxnsChuniScore score, string? playTime = null, string? uploadTime = null)
    {
        if (playTime is not null)
        {
            score.PlayTime = TestData.Json("\"" + playTime + "\"");
        }

        if (uploadTime is not null)
        {
            score.UploadTime = TestData.Json("\"" + uploadTime + "\"");
        }

        return score;
    }

    [Fact]
    public void Maimai_full_data_maps_all_existing_snapshot_fields_derived_from_all_scores()
    {
        var bests = TestData.Bests(
            new[] { TestData.Score(1, dxRating: 330.9, fc: "app"), TestData.Score(2, dxRating: 320.4, fc: "fc") },
            new[] { TestData.Score(3, "standard", dxRating: 300.8, fc: "fcp"), TestData.Score(4, "standard", dxRating: 290.2, fc: null) });
        bests.DxSelections = new List<LxnsScore>
        {
            TestData.Score(11, dxRating: 280.5, fc: "fc", fs: "fsd", dxScore: 1500, dxStar: 2, achievements: 99.5),
            TestData.Score(12, dxRating: 300.2, fc: null),
        };
        bests.StandardSelections = new List<LxnsScore> { TestData.Score(13, "standard", dxRating: 260.9, fc: "fcp") };
        var scores = new List<LxnsScore>
        {
            Timed(TestData.Score(1, achievements: 101, dxRating: 330.9, fc: "app", fs: "fsdp", dxScore: 2600, dxStar: 5), playTime: "2026-12-19T07:00:00Z", uploadTime: "2026-12-19T09:00:00Z"),
            Timed(TestData.Score(2, achievements: 100.5, dxRating: 320.4, fc: "fc", fs: "fsd", dxScore: 2400, dxStar: 4), playTime: "2026-12-18T07:00:00Z"),
            Timed(TestData.Score(5, achievements: 100.2, dxRating: 310.1, fc: "ap", fs: "fs", dxScore: 2300, dxStar: 3), playTime: "2026-12-17T07:00:00Z"),
            Timed(TestData.Score(6, "standard", achievements: 99.5, dxRating: 300.8, fc: "fcp", fs: "sync", dxScore: 2200, dxStar: 2)),
            Timed(TestData.Score(7, "standard", achievements: 98.0, dxRating: 250.0, fc: null, fs: null), uploadTime: "2026-12-16T07:00:00Z"),
            // Duplicate identity: ignored in the detailed/derived lists.
            Timed(TestData.Score(1, achievements: 90.0, dxRating: 100.0, fc: "fc"), playTime: "2026-12-01T07:00:00Z"),
        };
        var heatmap = new Dictionary<string, int> { ["2026-01-03"] = 56, ["2025-07-29"] = 671, ["2025-08-04"] = 39 };
        var history = new List<LxnsScore>
        {
            Timed(TestData.Score(1, achievements: 101, dxRating: 330.9, fc: "app"), playTime: "2026-12-19T07:00:00Z"),
            Timed(TestData.Score(1, achievements: 100.2, dxRating: 300.1, fc: "fc"), playTime: "2026-12-17T07:00:00Z"),
        };

        var snapshot = BuildMaimai(
            FetchResult<LxnsBestScores>.Ok(bests),
            FetchResult<List<LxnsScore>>.Ok(scores),
            FetchResult<Dictionary<string, int>>.Ok(heatmap),
            FetchResult<List<LxnsScore>>.Ok(history));

        Assert.Empty(snapshot.Warnings);
        Assert.Equal("理论值", snapshot.Player.Name);
        Assert.Equal(16633, snapshot.Player.Rating);
        Assert.Equal(888888888888888L, snapshot.Player.FriendCode);
        Assert.Equal("里皆传", snapshot.Player.CourseRankName);
        Assert.Equal("LEGEND", snapshot.Player.ClassRankName);
        Assert.Equal("https://assets2.lxns.net/maimai/icon/1.png", snapshot.Player.AvatarUrl);
        Assert.Equal(TestData.FetchedAt, snapshot.FetchedAt);

        Assert.Equal(new[] { 1, 2 }, snapshot.Best15.Select(s => s.SongId).ToArray());
        Assert.Equal(new[] { 330, 320 }, snapshot.Best15.Select(s => s.DxRating).ToArray());
        Assert.Equal(new[] { 3, 4 }, snapshot.Best35.Select(s => s.SongId).ToArray());
        Assert.Equal(new[] { 12, 11 }, snapshot.DxSelections!.Select(s => s.SongId).ToArray());
        Assert.Equal(new[] { 13 }, snapshot.StandardSelections!.Select(s => s.SongId).ToArray());
        Assert.True(snapshot.DxSelections[0].MetricsAvailable);

        // AP includes AP and AP+; FC includes FC/FC+/AP/AP+.
        Assert.Equal(new[] { 1, 5 }, snapshot.ApScores.Select(s => s.SongId).ToArray());
        Assert.All(snapshot.ApScores, s => Assert.True(s.IsAllPerfect));
        Assert.Equal(new[] { 1, 2, 5, 6 }, snapshot.FcScores.Select(s => s.SongId).ToArray());
        Assert.All(snapshot.FcScores, s => Assert.True(s.IsFullCombo));
        Assert.Equal(new[] { 1, 2, 5, 6, 7 }, snapshot.SearchScores.Select(s => s.SongId).ToArray());
        Assert.All(snapshot.SearchScores, s => Assert.True(s.MetricsAvailable));
        Assert.Equal(5, snapshot.SearchScores.Count);
        Assert.Equal("Song 1", snapshot.SearchScores[0].Title);
        Assert.Equal("Artist 1", snapshot.SearchScores[0].Artist);
        Assert.Equal(13.7, snapshot.SearchScores[0].Constant);

        Assert.Empty(snapshot.Recents);

        Assert.Equal(new[] { "2025-07-29", "2025-08-04", "2026-01-03" }, snapshot.UploadHeatmap!.Select(d => d.Date).ToArray());
        Assert.Equal(new[] { 671, 39, 56 }, snapshot.UploadHeatmap.Select(d => d.Count).ToArray());
        Assert.NotNull(snapshot.RatingTrend);
        Assert.Empty(snapshot.RatingTrend!);

        var progress = snapshot.FeaturedSongProgress;
        Assert.NotNull(progress);
        Assert.Equal(1, progress!.Chart.SongId);
        Assert.Equal(100.5, progress.Chart.Achievements);
        Assert.Equal(330, progress.Chart.DxRating);
        Assert.Equal(ChartDifficulty.Master, progress.Chart.Difficulty);
        Assert.Equal("13+", progress.Chart.Level);
        Assert.Equal(13.7, progress.Chart.Constant);
        Assert.Equal("https://assets2.lxns.net/maimai/jacket/1.png", progress.Chart.CoverUrl);
        Assert.Equal(2, progress.History.Count);
        Assert.Equal(new[] { 100.2, 101.0 }, progress.History.Select(h => h.Chart.Achievements).ToArray());
        Assert.Equal(new DateTimeOffset(2026, 12, 17, 7, 0, 0, TimeSpan.Zero), progress.History[0].PlayedAt);
        Assert.Equal(new DateTimeOffset(2026, 12, 19, 7, 0, 0, TimeSpan.Zero), progress.History[1].PlayedAt);
        Assert.True(progress.History[0].Chart.MetricsAvailable);
    }

    [Fact]
    public void Maimai_best_scores_are_never_exposed_as_recents()
    {
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var scores = Enumerable.Range(1, 55)
            .Select(i => Timed(
                TestData.Score(i, dxRating: 300.0 - i * 0.1, fc: "app"),
                playTime: start.AddMinutes(i).ToString("yyyy-MM-ddTHH:mm:ssZ")))
            .ToList();
        var bests = TestData.Bests(new[] { TestData.Score(1, dxRating: 330) }, Array.Empty<LxnsScore>());

        var snapshot = BuildMaimai(FetchResult<LxnsBestScores>.Ok(bests), FetchResult<List<LxnsScore>>.Ok(scores));

        Assert.Empty(snapshot.Warnings);
        Assert.Empty(snapshot.Recents);
        Assert.Equal(55, snapshot.SearchScores.Count);
    }

    [Fact]
    public void Maimai_bests_failure_degrades_but_all_scores_still_fill_ap_fc_search_and_recents()
    {
        var scores = new List<LxnsScore>
        {
            Timed(TestData.Score(1, dxRating: 300.0, fc: "app"), playTime: "2026-12-18T07:00:00Z"),
            Timed(TestData.Score(2, dxRating: 280.0, fc: "fc"), playTime: "2026-12-19T07:00:00Z"),
        };

        var snapshot = BuildMaimai(
            FetchResult<LxnsBestScores>.Failed(UpstreamFailureKind.NotFound),
            FetchResult<List<LxnsScore>>.Ok(scores));

        Assert.Equal(new[] { "最佳成绩暂时无法获取" }, snapshot.Warnings.ToArray());
        Assert.Empty(snapshot.Best15);
        Assert.Empty(snapshot.Best35);
        Assert.NotNull(snapshot.DxSelections);
        Assert.Empty(snapshot.DxSelections!);
        Assert.NotNull(snapshot.StandardSelections);
        Assert.Empty(snapshot.StandardSelections!);
        Assert.Equal(new[] { 1 }, snapshot.ApScores.Select(s => s.SongId).ToArray());
        Assert.Equal(new[] { 1, 2 }, snapshot.FcScores.Select(s => s.SongId).ToArray());
        Assert.Equal(new[] { 1, 2 }, snapshot.SearchScores.Select(s => s.SongId).ToArray());
        Assert.Empty(snapshot.Recents);
        // With no Best 15/35 there is no featured chart; scores are not a recent-play log.
        Assert.Null(snapshot.FeaturedSongProgress);
    }

    [Fact]
    public void Maimai_scores_failure_degrades_and_featured_falls_back_to_best15()
    {
        var bests = TestData.Bests(new[] { TestData.Score(1, dxRating: 330, fc: "app") }, Array.Empty<LxnsScore>());

        var snapshot = BuildMaimai(
            FetchResult<LxnsBestScores>.Ok(bests),
            FetchResult<List<LxnsScore>>.Failed(UpstreamFailureKind.Timeout),
            history: FetchResult<List<LxnsScore>>.Ok(new List<LxnsScore>()));

        Assert.Contains(snapshot.Warnings, w => w == "全部成绩暂未同步，AP 与 FC 可能不完整");
        Assert.Contains(snapshot.Warnings, w => w == "单曲历史暂不可用");
        Assert.Equal(new[] { 1 }, snapshot.Best15.Select(s => s.SongId).ToArray());
        Assert.Empty(snapshot.ApScores);
        Assert.Empty(snapshot.FcScores);
        Assert.Empty(snapshot.SearchScores);
        Assert.Empty(snapshot.Recents);
        Assert.NotNull(snapshot.FeaturedSongProgress);
        Assert.Equal(1, snapshot.FeaturedSongProgress!.Chart.SongId);
        Assert.Empty(snapshot.FeaturedSongProgress.History);
    }

    [Fact]
    public void Maimai_heatmap_and_history_failures_add_natural_warnings_and_keep_featured_chart()
    {
        var bests = TestData.Bests(new[] { TestData.Score(1, dxRating: 330, fc: "app") }, Array.Empty<LxnsScore>());
        var scores = new List<LxnsScore> { Timed(TestData.Score(1, dxRating: 330, fc: "app"), playTime: "2026-12-19T07:00:00Z") };

        var failed = BuildMaimai(
            FetchResult<LxnsBestScores>.Ok(bests),
            FetchResult<List<LxnsScore>>.Ok(scores),
            FetchResult<Dictionary<string, int>>.Failed(UpstreamFailureKind.NotFound),
            FetchResult<List<LxnsScore>>.Failed(UpstreamFailureKind.Forbidden));
        Assert.Contains(failed.Warnings, w => w == "上传热力图暂不可用");
        Assert.Contains(failed.Warnings, w => w == "单曲历史暂不可用");
        Assert.NotNull(failed.FeaturedSongProgress);
        Assert.Equal(1, failed.FeaturedSongProgress!.Chart.SongId);
        Assert.Empty(failed.FeaturedSongProgress.History);

        var emptyHistory = BuildMaimai(
            FetchResult<LxnsBestScores>.Ok(bests),
            FetchResult<List<LxnsScore>>.Ok(scores),
            history: FetchResult<List<LxnsScore>>.Ok(new List<LxnsScore>()));
        Assert.Contains(emptyHistory.Warnings, w => w == "单曲历史暂不可用");
        Assert.NotNull(emptyHistory.FeaturedSongProgress);
        Assert.Empty(emptyHistory.FeaturedSongProgress!.History);

        var goodHistory = BuildMaimai(
            FetchResult<LxnsBestScores>.Ok(bests),
            FetchResult<List<LxnsScore>>.Ok(scores),
            history: FetchResult<List<LxnsScore>>.Ok(new List<LxnsScore> { Timed(TestData.Score(1, dxRating: 320, fc: "fc"), playTime: "2026-12-18T07:00:00Z") }));
        Assert.DoesNotContain(goodHistory.Warnings, w => w.Contains("单曲历史"));
        Assert.Single(goodHistory.FeaturedSongProgress!.History);
    }

    [Fact]
    public void Maimai_unavailable_catalog_falls_back_to_raw_score_text_and_warns()
    {
        var rawScore = TestData.Score(1, dxRating: 330, fc: "app");
        rawScore.SongName = "Raw Name";
        var bests = TestData.Bests(new[] { rawScore }, Array.Empty<LxnsScore>());

        var snapshot = BuildMaimai(
            FetchResult<LxnsBestScores>.Ok(bests),
            FetchResult<List<LxnsScore>>.Failed(UpstreamFailureKind.NotFound),
            catalog: SongCatalog.Empty);

        Assert.Contains(snapshot.Warnings, w => w == "曲目资料暂不可用，部分曲名与定数可能不完整");
        var chart = Assert.Single(snapshot.Best15);
        Assert.Equal("Raw Name", chart.Title);
        Assert.Equal(string.Empty, chart.Artist);
        Assert.Equal(0d, chart.Constant);
        Assert.Equal("raw", chart.Level);
        Assert.Equal("段位 23", snapshot.Player.CourseRankName);
    }

    [Fact]
    public void Maimai_ChooseFeaturedChart_picks_best15_then_best35_then_null()
    {
        var catalog = TestData.FullCatalog;
        var bests = FetchResult<LxnsBestScores>.Ok(TestData.Bests(new[] { TestData.Score(1, dxRating: 339.68, fc: "app") }, Array.Empty<LxnsScore>()));
        var scores = FetchResult<List<LxnsScore>>.Ok(new List<LxnsScore>
        {
            Timed(TestData.Score(2, dxRating: 200, fc: "fc"), playTime: "2026-12-17T07:00:00Z"),
            Timed(TestData.Score(3, dxRating: 100, fc: "fc"), uploadTime: "2026-12-19T07:00:00Z"),
        });

        var newest = OAuthMaimaiSnapshotBuilder.ChooseFeaturedChart(bests, scores, catalog);
        Assert.NotNull(newest);
        Assert.Equal(1, newest!.SongId);

        var fromBest = OAuthMaimaiSnapshotBuilder.ChooseFeaturedChart(bests, FetchResult<List<LxnsScore>>.Failed(UpstreamFailureKind.NotFound), catalog);
        Assert.Equal(1, fromBest!.SongId);

        var fromBestWhenScoresEmpty = OAuthMaimaiSnapshotBuilder.ChooseFeaturedChart(bests, FetchResult<List<LxnsScore>>.Ok(new List<LxnsScore>()), catalog);
        Assert.Equal(1, fromBestWhenScoresEmpty!.SongId);

        Assert.Null(OAuthMaimaiSnapshotBuilder.ChooseFeaturedChart(
            FetchResult<LxnsBestScores>.Failed(UpstreamFailureKind.NotFound),
            FetchResult<List<LxnsScore>>.Failed(UpstreamFailureKind.NotFound),
            catalog));
    }

    [Fact]
    public void Warning_texts_never_use_developer_terms_for_either_game()
    {
        var maimai = BuildMaimai(
            FetchResult<LxnsBestScores>.Failed(UpstreamFailureKind.NotFound),
            FetchResult<List<LxnsScore>>.Failed(UpstreamFailureKind.NotFound),
            FetchResult<Dictionary<string, int>>.Failed(UpstreamFailureKind.NotFound),
            FetchResult<List<LxnsScore>>.Failed(UpstreamFailureKind.NotFound),
            SongCatalog.Empty);
        var chuni = BuildChuni(
            FetchResult<LxnsChuniBests>.Failed(UpstreamFailureKind.NotFound),
            FetchResult<List<LxnsChuniScore>>.Failed(UpstreamFailureKind.NotFound),
            FetchResult<Dictionary<string, int>>.Failed(UpstreamFailureKind.NotFound),
            history: null,
            catalog: ChuniSongCatalog.Empty);

        Assert.NotEmpty(maimai.Warnings);
        Assert.NotEmpty(chuni.Warnings);
        foreach (var warning in maimai.Warnings.Concat(chuni.Warnings))
        {
            foreach (var word in ForbiddenWarningWords)
            {
                Assert.DoesNotContain(word, warning);
            }

            Assert.True(warning.Length < 50, warning);
        }
    }

    // ---------- CHUNITHM ----------

    [Fact]
    public void Chuni_full_data_derives_recents_counts_heatmap_and_history_with_zero_warnings()
    {
        var bests = ChuniTestData.Bests(
            bests: new[]
            {
                ChuniTestData.Score(11, 3, 17.1, fullCombo: "alljusticecritical", fullChain: "fullchain"),
                ChuniTestData.Score(12, 4, 17.8, fullCombo: "alljustice", fullChain: "fullchain2"),
                ChuniTestData.Score(13, 2, 17.5, fullCombo: "fullcombo", fullChain: null),
            },
            selections: new[] { ChuniTestData.Score(21, 3, 16.9, fullCombo: "alljusticecritical", fullChain: null) },
            newBests: new[]
            {
                ChuniTestData.Score(31, 3, 17.4, fullCombo: "alljusticecritical", fullChain: "fullchain"),
                ChuniTestData.Score(32, 3, 17.7, fullCombo: null, fullChain: null),
            });
        var scores = new List<LxnsChuniScore>
        {
            ChuniTimed(ChuniTestData.Score(101, 3, 17.9, 1010000, 90.0, fullCombo: "alljusticecritical", fullChain: "fullchain"), playTime: "2026-12-19T07:00:00Z", uploadTime: "2026-12-19T08:00:00Z"),
            ChuniTimed(ChuniTestData.Score(102, 4, 17.4, 1008000, 80.0, fullCombo: "alljustice", fullChain: "fullchain2"), playTime: "2026-12-18T07:00:00Z"),
            ChuniTimed(ChuniTestData.Score(103, 3, 17.0, 1005000, 70.0, fullCombo: "fullcombo", fullChain: null), uploadTime: "2026-12-17T08:00:00Z"),
            ChuniTimed(ChuniTestData.Score(104, 2, 15.0, 990000, 10.0, fullCombo: null, fullChain: "fullchain"), playTime: "2026-12-16T07:00:00Z"),
        };
        var heatmap = new Dictionary<string, int> { ["2026-01-03"] = 56, ["2025-07-29"] = 671, ["2025-08-04"] = 39 };
        var history = new List<LxnsChuniScore>
        {
            ChuniTimed(ChuniTestData.Score(12, 4, 17.2, 1005000, 60.0, fullCombo: "fullcombo", fullChain: null), playTime: "2026-12-18T07:00:00Z"),
            ChuniTimed(ChuniTestData.Score(12, 4, 17.9, 1010000, 90.0, fullCombo: "alljusticecritical", fullChain: "fullchain"), playTime: "2026-12-19T07:00:00Z"),
        };

        var snapshot = BuildChuni(
            FetchResult<LxnsChuniBests>.Ok(bests),
            FetchResult<List<LxnsChuniScore>>.Ok(scores),
            FetchResult<Dictionary<string, int>>.Ok(heatmap),
            FetchResult<List<LxnsChuniScore>>.Ok(history));

        Assert.Empty(snapshot.Warnings);
        Assert.Equal("理论值", snapshot.Player.Name);
        Assert.Equal(17.41, snapshot.Player.Rating, 6);
        Assert.Equal(888888888888888L, snapshot.Player.FriendCode);
        Assert.Equal("https://assets2.lxns.net/chunithm/character/1.png", snapshot.Player.AvatarUrl);
        Assert.Equal(TestData.FetchedAt, snapshot.FetchedAt);

        Assert.Equal(new[] { 12, 13, 11 }, snapshot.Best30.Select(c => c.SongId).ToArray());
        Assert.Equal(new[] { 17.8, 17.5, 17.1 }, snapshot.Best30.Select(c => c.Rating).ToArray());
        Assert.Equal(new[] { 32, 31 }, snapshot.New20.Select(c => c.SongId).ToArray());
        Assert.Equal(new[] { 21 }, snapshot.Selections.Select(c => c.SongId).ToArray());
        Assert.All(snapshot.Best30, c => Assert.True(c.MetricsAvailable));

        Assert.Empty(snapshot.Recents);

        Assert.Equal(1, snapshot.AjcCount);
        Assert.Equal(1, snapshot.AjCount);
        Assert.Equal(1, snapshot.FcOnlyCount);
        Assert.Equal(3, snapshot.FcTotalCount);
        Assert.Equal(3, snapshot.FullChainCount);
        Assert.Equal(4, snapshot.ScoresTotal);

        Assert.Equal(new[] { "2025-07-29", "2025-08-04", "2026-01-03" }, snapshot.UploadHeatmap.Select(d => d.Date).ToArray());
        Assert.Equal(new[] { 671, 39, 56 }, snapshot.UploadHeatmap.Select(d => d.Count).ToArray());
        Assert.Empty(snapshot.RatingTrend);

        var progress = snapshot.FeaturedSongProgress;
        Assert.NotNull(progress);
        Assert.Equal(12, progress!.Chart.SongId);
        Assert.Equal(4, progress.Chart.DifficultyIndex);
        Assert.Equal("Ultima", progress.Chart.DifficultyName);
        Assert.Equal("15+", progress.Chart.Level);
        Assert.Equal(16.0, progress.Chart.Constant, 6);
        Assert.Equal(17.8, progress.Chart.Rating, 6);
        Assert.Equal(1010000, progress.Chart.Score);
        Assert.Equal(93.5, progress.Chart.OverPower, 6);
        Assert.Equal("https://assets2.lxns.net/chunithm/jacket/12.png", progress.Chart.CoverUrl);
        Assert.Equal(2, progress.History.Count);
        Assert.Equal(new[] { 17.2, 17.9 }, progress.History.Select(h => h.Chart.Rating).ToArray());
        Assert.Equal(new DateTimeOffset(2026, 12, 18, 7, 0, 0, TimeSpan.Zero), progress.History[0].PlayedAt);
        Assert.Equal(new DateTimeOffset(2026, 12, 19, 7, 0, 0, TimeSpan.Zero), progress.History[1].PlayedAt);
        Assert.True(progress.History[0].Chart.MetricsAvailable);
    }

    [Fact]
    public void Chuni_scores_failure_falls_back_to_the_deduped_detailed_pool_for_counts()
    {
        var bests = ChuniTestData.Bests(
            bests: new[]
            {
                ChuniTestData.Score(11, 3, 17.1, fullCombo: "alljusticecritical", fullChain: "fullchain"),
                ChuniTestData.Score(12, 3, 17.2, fullCombo: "fullcombo", fullChain: null),
            },
            selections: new[]
            {
                ChuniTestData.Score(12, 3, 17.2, fullCombo: "alljustice", fullChain: "fullchain"), // duplicate identity: ignored in pool
                ChuniTestData.Score(21, 3, 16.9, fullCombo: "alljustice", fullChain: "fullchain2"),
            },
            newBests: new[]
            {
                ChuniTestData.Score(31, 3, 17.4, fullCombo: "fullcombo", fullChain: "fullchain"),
                ChuniTestData.Score(11, 3, 17.1, fullCombo: null, fullChain: null), // duplicate identity: ignored in pool
            });
        var history = new List<LxnsChuniScore>
        {
            ChuniTimed(ChuniTestData.Score(12, 3, 17.0, 1000000, 50.0), playTime: "2026-12-18T07:00:00Z"),
        };

        var snapshot = BuildChuni(
            FetchResult<LxnsChuniBests>.Ok(bests),
            FetchResult<List<LxnsChuniScore>>.Failed(UpstreamFailureKind.NotFound),
            history: FetchResult<List<LxnsChuniScore>>.Ok(history));

        Assert.Equal(new[] { "全部成绩暂未同步，AJ/FC 统计仅包含已同步成绩" }, snapshot.Warnings.ToArray());
        Assert.Empty(snapshot.Recents);
        Assert.Equal(1, snapshot.AjcCount);      // 11
        Assert.Equal(1, snapshot.AjCount);       // 21
        Assert.Equal(2, snapshot.FcOnlyCount);   // 12, 31
        Assert.Equal(4, snapshot.FcTotalCount);
        Assert.Equal(3, snapshot.FullChainCount); // 11, 21, 31
        Assert.Equal(4, snapshot.ScoresTotal);
        Assert.NotNull(snapshot.FeaturedSongProgress);
        Assert.Equal(12, snapshot.FeaturedSongProgress!.Chart.SongId);
        Assert.Single(snapshot.FeaturedSongProgress.History);
    }

    [Fact]
    public void Chuni_scores_success_with_empty_list_yields_zero_counts_without_scores_warning()
    {
        var bests = ChuniTestData.Bests(bests: new[]
        {
            ChuniTestData.Score(11, 3, 17.1, fullCombo: "alljusticecritical", fullChain: "fullchain"),
            ChuniTestData.Score(12, 3, 17.2, fullCombo: "fullcombo", fullChain: null),
        });

        var snapshot = BuildChuni(
            FetchResult<LxnsChuniBests>.Ok(bests),
            FetchResult<List<LxnsChuniScore>>.Ok(new List<LxnsChuniScore>()),
            history: FetchResult<List<LxnsChuniScore>>.Failed(UpstreamFailureKind.NotFound));

        Assert.Equal(0, snapshot.AjcCount);
        Assert.Equal(0, snapshot.AjCount);
        Assert.Equal(0, snapshot.FcOnlyCount);
        Assert.Equal(0, snapshot.FcTotalCount);
        Assert.Equal(0, snapshot.FullChainCount);
        Assert.Equal(0, snapshot.ScoresTotal);
        Assert.Empty(snapshot.Recents);
        Assert.DoesNotContain(snapshot.Warnings, w => w.Contains("全部成绩暂未同步"));
        Assert.Contains(snapshot.Warnings, w => w == "单曲历史暂不可用");
        Assert.Equal(12, snapshot.FeaturedSongProgress!.Chart.SongId); // Best30[0], New20 is empty
        Assert.Empty(snapshot.FeaturedSongProgress.History);
    }

    [Fact]
    public void Chuni_bests_failure_degrades_while_scores_still_provide_counts()
    {
        var scores = new List<LxnsChuniScore>
        {
            ChuniTimed(ChuniTestData.Score(101, 3, 17.9, fullCombo: "alljusticecritical", fullChain: "fullchain"), playTime: "2026-12-19T07:00:00Z"),
        };
        var history = new List<LxnsChuniScore>
        {
            ChuniTimed(ChuniTestData.Score(101, 3, 17.5, fullCombo: "fullcombo", fullChain: null), playTime: "2026-12-18T07:00:00Z"),
        };

        var snapshot = BuildChuni(
            FetchResult<LxnsChuniBests>.Failed(UpstreamFailureKind.Forbidden),
            FetchResult<List<LxnsChuniScore>>.Ok(scores),
            history: FetchResult<List<LxnsChuniScore>>.Ok(history));

        Assert.Equal(new[] { "最佳成绩暂时无法获取" }, snapshot.Warnings.ToArray());
        Assert.Empty(snapshot.Best30);
        Assert.Empty(snapshot.New20);
        Assert.Empty(snapshot.Selections);
        Assert.Empty(snapshot.Recents);
        Assert.Equal(1, snapshot.AjcCount);
        Assert.Equal(1, snapshot.FcTotalCount);
        Assert.Equal(1, snapshot.FullChainCount);
        Assert.Equal(1, snapshot.ScoresTotal);
        Assert.Null(snapshot.FeaturedSongProgress);
    }

    [Fact]
    public void Chuni_history_and_heatmap_failures_warn_and_keep_featured_chart()
    {
        var bests = ChuniTestData.Bests(bests: new[] { ChuniTestData.Score(11, 3, 17.1) });

        var failed = BuildChuni(
            FetchResult<LxnsChuniBests>.Ok(bests),
            FetchResult<List<LxnsChuniScore>>.Ok(new List<LxnsChuniScore>()),
            FetchResult<Dictionary<string, int>>.Failed(UpstreamFailureKind.Timeout),
            FetchResult<List<LxnsChuniScore>>.Failed(UpstreamFailureKind.NotFound));
        Assert.Contains(failed.Warnings, w => w == "上传热力图暂不可用");
        Assert.Contains(failed.Warnings, w => w == "单曲历史暂不可用");
        Assert.NotNull(failed.FeaturedSongProgress);
        Assert.Equal(11, failed.FeaturedSongProgress!.Chart.SongId);
        Assert.Empty(failed.FeaturedSongProgress.History);

        var empty = BuildChuni(
            FetchResult<LxnsChuniBests>.Ok(bests),
            FetchResult<List<LxnsChuniScore>>.Ok(new List<LxnsChuniScore>()),
            history: FetchResult<List<LxnsChuniScore>>.Ok(new List<LxnsChuniScore>()));
        Assert.Contains(empty.Warnings, w => w == "单曲历史暂不可用");
        Assert.Equal(11, empty.FeaturedSongProgress!.Chart.SongId);
        Assert.Empty(empty.FeaturedSongProgress.History);
    }

    [Fact]
    public void Chuni_unavailable_catalog_falls_back_to_raw_score_text_and_warns()
    {
        var raw = ChuniTestData.Score(101, 3, 17.9, songName: "Raw Chuni Name");

        var snapshot = BuildChuni(
            FetchResult<LxnsChuniBests>.Ok(ChuniTestData.Bests(bests: new[] { raw })),
            FetchResult<List<LxnsChuniScore>>.Failed(UpstreamFailureKind.NotFound),
            catalog: ChuniSongCatalog.Empty);

        Assert.Contains(snapshot.Warnings, w => w == "曲目资料暂不可用，部分曲名与定数可能不完整");
        var chart = Assert.Single(snapshot.Best30);
        Assert.Equal("Raw Chuni Name", chart.Title);
        Assert.Equal(string.Empty, chart.Artist);
        Assert.Equal(0d, chart.Constant);
    }

    [Fact]
    public void Chuni_ChooseFeaturedChart_picks_best30_then_new20_then_null()
    {
        var catalog = ChuniTestData.FullCatalog;
        var bests = FetchResult<LxnsChuniBests>.Ok(ChuniTestData.Bests(
            bests: new[] { ChuniTestData.Score(11, 3, 17.8) },
            newBests: new[] { ChuniTestData.Score(31, 3, 17.9) }));
        var scores = FetchResult<List<LxnsChuniScore>>.Ok(new List<LxnsChuniScore>
        {
            ChuniTimed(ChuniTestData.Score(101, 0, 16.0), playTime: "2026-12-19T07:00:00Z"),
            ChuniTimed(ChuniTestData.Score(102, 3, 17.5), playTime: "2026-12-18T07:00:00Z"),
        });

        var newest = OAuthChuniSnapshotBuilder.ChooseFeaturedChart(bests, scores, catalog);
        Assert.NotNull(newest);
        Assert.Equal(11, newest!.SongId);

        var fromBest = OAuthChuniSnapshotBuilder.ChooseFeaturedChart(bests, FetchResult<List<LxnsChuniScore>>.Ok(new List<LxnsChuniScore>()), catalog);
        Assert.Equal(11, fromBest!.SongId);

        var newOnly = FetchResult<LxnsChuniBests>.Ok(ChuniTestData.Bests(newBests: new[] { ChuniTestData.Score(31, 3, 17.9) }));
        var fromNew = OAuthChuniSnapshotBuilder.ChooseFeaturedChart(newOnly, FetchResult<List<LxnsChuniScore>>.Failed(UpstreamFailureKind.NotFound), catalog);
        Assert.Equal(31, fromNew!.SongId);

        Assert.Null(OAuthChuniSnapshotBuilder.ChooseFeaturedChart(
            FetchResult<LxnsChuniBests>.Failed(UpstreamFailureKind.NotFound),
            FetchResult<List<LxnsChuniScore>>.Failed(UpstreamFailureKind.NotFound),
            catalog));
    }
}
