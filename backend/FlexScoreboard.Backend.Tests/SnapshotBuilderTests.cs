using System.Text.Json;
using FlexScoreboard.Backend.Lxns;
using FlexScoreboard.Backend.Services;
using FlexScoreboard.Core.Models;

namespace FlexScoreboard.Backend.Tests;

public class SnapshotBuilderTests
{
    private static PlayerSnapshot Build(
        FetchResult<LxnsBestScores>? bests = null,
        FetchResult<LxnsBestScores>? ap = null,
        FetchResult<List<LxnsScore>>? recents = null,
        FetchResult<List<LxnsSimpleScore>>? simple = null,
        SongCatalog? catalog = null,
        long friendCode = 888888888888888,
        DateTimeOffset? fetchedAt = null)
    {
        return SnapshotBuilder.Build(
            TestData.Player(),
            friendCode,
            bests ?? FetchResult<LxnsBestScores>.Ok(new LxnsBestScores()),
            ap ?? FetchResult<LxnsBestScores>.Failed(UpstreamFailureKind.NotFound),
            recents ?? FetchResult<List<LxnsScore>>.Failed(UpstreamFailureKind.NotFound),
            simple ?? FetchResult<List<LxnsSimpleScore>>.Failed(UpstreamFailureKind.NotFound),
            catalog ?? TestData.FullCatalog,
            fetchedAt ?? TestData.FetchedAt);
    }

    private static FetchResult<LxnsBestScores> BestsOk(IEnumerable<LxnsScore> dx, IEnumerable<LxnsScore> standard)
        => FetchResult<LxnsBestScores>.Ok(TestData.Bests(dx, standard));

    [Fact]
    public void Build_maps_player_profile_and_fetched_at()
    {
        var snapshot = Build(bests: BestsOk(new[] { TestData.Score(1) }, new[] { TestData.Score(2, "standard") }));

        Assert.Equal("理论值", snapshot.Player.Name);
        Assert.Equal(16633, snapshot.Player.Rating);
        Assert.Equal(888888888888888L, snapshot.Player.FriendCode);
        Assert.Equal("里皆传", snapshot.Player.CourseRankName);
        Assert.Equal("LEGEND", snapshot.Player.ClassRankName);
        Assert.Equal("avatar.png", snapshot.Player.AvatarAssetName);
        Assert.Equal("https://assets2.lxns.net/maimai/icon/1.png", snapshot.Player.AvatarUrl);
        Assert.Equal(new DateTimeOffset(2026, 12, 19, 9, 57, 59, TimeSpan.Zero), snapshot.Player.UploadedAt);
        Assert.Equal(TestData.FetchedAt, snapshot.FetchedAt);
    }

    [Fact]
    public void Best15_and_best35_are_kept_in_their_buckets_sorted_by_dx_rating_descending()
    {
        var snapshot = Build(bests: BestsOk(
            new[]
            {
                TestData.Score(1, "dx", dxRating: 300.9),
                TestData.Score(2, "dx", dxRating: 320.1),
                TestData.Score(3, "dx", dxRating: 310.5),
            },
            new[]
            {
                TestData.Score(4, "standard", dxRating: 280.2, fc: "fc"),
                TestData.Score(5, "standard", dxRating: 290.7, fc: "fc"),
            }));

        Assert.Equal(new[] { 2, 3, 1 }, snapshot.Best15.Select(s => s.SongId).ToArray());
        Assert.Equal(new[] { 320, 310, 300 }, snapshot.Best15.Select(s => s.DxRating).ToArray());
        Assert.Equal(new[] { 5, 4 }, snapshot.Best35.Select(s => s.SongId).ToArray());
        Assert.Equal(new[] { 290, 280 }, snapshot.Best35.Select(s => s.DxRating).ToArray());
        Assert.All(snapshot.Best15, s => Assert.Equal(ChartType.Dx, s.Type));
        Assert.All(snapshot.Best35, s => Assert.Equal(ChartType.Standard, s.Type));
        Assert.Equal("Song 2", snapshot.Best15[0].Title);
        Assert.Equal("Artist 2", snapshot.Best15[0].Artist);
        Assert.Equal(13.7, snapshot.Best15[0].Constant);
        Assert.Equal("https://assets2.lxns.net/maimai/jacket/2.png", snapshot.Best15[0].CoverUrl);
    }

    [Fact]
    public void Detailed_pool_dedupes_with_b50_priority_over_ap_and_recents()
    {
        var snapshot = Build(
            bests: BestsOk(
                new[]
                {
                    TestData.Score(1, "dx", achievements: 101, dxRating: 320, fc: "app"),
                    TestData.Score(1, "dx", achievements: 99, dxRating: 300, fc: "app"),
                },
                new[] { TestData.Score(2, "standard", achievements: 100, dxRating: 290, fc: "fc") }),
            recents: FetchResult<List<LxnsScore>>.Ok(new List<LxnsScore>
            {
                TestData.Score(1, "dx", achievements: 90, dxRating: 100, fc: "fc"),
                TestData.Score(3, "dx", achievements: 98, dxRating: 200, fc: null),
            }));

        Assert.Equal(new[] { 1, 2, 3 }, snapshot.SearchScores.Select(s => s.SongId).ToArray());
        Assert.Equal(3, snapshot.SearchScores.Count);
        Assert.Equal(101, snapshot.SearchScores[0].Achievements);
        Assert.Equal(320, snapshot.SearchScores[0].DxRating);
        Assert.Equal(FcType.ApPlus, snapshot.SearchScores[0].Fc);
        Assert.True(snapshot.SearchScores[0].MetricsAvailable);

        Assert.Equal(new[] { 1, 2 }, snapshot.FcScores.Select(s => s.SongId).ToArray());
        Assert.Equal(new[] { 1 }, snapshot.ApScores.Select(s => s.SongId).ToArray());
        Assert.Equal(320, snapshot.ApScores[0].DxRating);

        // Recents keep API order and their own mapped entries; the pool is what dedupes.
        Assert.Equal(new[] { 1, 3 }, snapshot.Recents.Select(r => r.Chart.SongId).ToArray());
        Assert.Equal(100, snapshot.Recents[0].Chart.DxRating);
        Assert.Equal(90, snapshot.Recents[0].Chart.Achievements);
        Assert.Equal(FcType.Fc, snapshot.Recents[0].Chart.Fc);
        Assert.Equal(200, snapshot.Recents[1].Chart.DxRating);
    }

    [Fact]
    public void Ap_falls_back_to_detailed_pool_with_ap_and_ap_plus_only_sorted_descending()
    {
        var snapshot = Build(bests: BestsOk(
            new[]
            {
                TestData.Score(1, dxRating: 330, fc: "app"),
                TestData.Score(2, dxRating: 300, fc: "ap"),
                TestData.Score(3, dxRating: 290, fc: "fcp"),
                TestData.Score(4, dxRating: 280, fc: "fc"),
                TestData.Score(5, dxRating: 270, fc: null),
            },
            new[]
            {
                TestData.Score(6, "standard", dxRating: 260, fc: "ap"),
                TestData.Score(7, "standard", dxRating: 250, fc: "app"),
            }));

        Assert.Equal(new[] { 1, 2, 6, 7 }, snapshot.ApScores.Select(s => s.SongId).ToArray());
        Assert.All(snapshot.ApScores, s => Assert.True(s.IsAllPerfect));
        Assert.All(snapshot.ApScores, s => Assert.True(s.MetricsAvailable));
        Assert.Contains(snapshot.Warnings, w => w.Contains("AP 50 缓存接口不可用") && w.Contains("详细最佳成绩"));

        var fcIds = snapshot.FcScores.Select(s => s.SongId).ToHashSet();
        Assert.All(snapshot.ApScores, ap => Assert.Contains(ap.SongId, fcIds));
        Assert.DoesNotContain(snapshot.ApScores, s => s.SongId is 3 or 4 or 5);
    }

    [Fact]
    public void Ap_endpoint_result_is_preferred_over_the_pool_and_is_added_to_it()
    {
        var snapshot = Build(
            bests: BestsOk(new[] { TestData.Score(1, dxRating: 330, fc: "app") }, Array.Empty<LxnsScore>()),
            ap: BestsOk(
                new[]
                {
                    TestData.Score(9, dxRating: 310, fc: "app"),
                    TestData.Score(1, dxRating: 330, fc: "app"),
                    TestData.Score(9, dxRating: 100, fc: "app"),
                },
                new[] { TestData.Score(8, "standard", dxRating: 300, fc: "ap") }));

        Assert.Equal(new[] { 1, 9, 8 }, snapshot.ApScores.Select(s => s.SongId).ToArray());
        Assert.Equal(new[] { 330, 310, 300 }, snapshot.ApScores.Select(s => s.DxRating).ToArray());
        Assert.Equal(310, snapshot.ApScores[1].DxRating);

        // AP-only charts from the endpoint are detailed records, so they also reach FC and Search.
        Assert.Equal(new[] { 1, 9, 8 }, snapshot.SearchScores.Select(s => s.SongId).ToArray());
        Assert.Equal(new[] { 1, 9, 8 }, snapshot.FcScores.Select(s => s.SongId).ToArray());
        Assert.All(snapshot.FcScores, s => Assert.True(s.MetricsAvailable));
        Assert.DoesNotContain(snapshot.Warnings, w => w.Contains("AP 50"));
    }

    [Fact]
    public void Ap_endpoint_success_with_no_data_falls_back_and_warns()
    {
        var snapshot = Build(
            bests: BestsOk(new[] { TestData.Score(1, dxRating: 330, fc: "app") }, Array.Empty<LxnsScore>()),
            ap: FetchResult<LxnsBestScores>.Ok(new LxnsBestScores()));

        Assert.Equal(new[] { 1 }, snapshot.ApScores.Select(s => s.SongId).ToArray());
        Assert.Contains(snapshot.Warnings, w => w.Contains("AP 50 缓存暂无数据") && w.Contains("详细最佳成绩"));
    }

    [Fact]
    public void Fc_merges_simple_scores_with_detailed_records_winning_for_the_same_chart()
    {
        var snapshot = Build(
            bests: BestsOk(
                new[] { TestData.Score(1, "dx", achievements: 99.5, dxRating: 320, fc: "fc", fs: "fsd") },
                new[] { TestData.Score(2, "standard", achievements: 100, dxRating: 280, fc: null) }),
            simple: FetchResult<List<LxnsSimpleScore>>.Ok(new List<LxnsSimpleScore>
            {
                TestData.Simple(1, "dx", fc: "ap", fs: "fsd"),
                TestData.Simple(2, "standard", fc: "fc"),
                TestData.Simple(3, "dx", fc: "fcp", fs: "fsd"),
                TestData.Simple(4, "standard", fc: "app", fs: "fsd"),
                TestData.Simple(5, "dx", fc: null),
                TestData.Simple(6, "standard", fc: "fc", fs: "fsd"),
            }));

        // Detailed chart 1 (FC) wins over the simplified AP record; detailed non-FC chart 2
        // replaces its simplified FC record; simplified-only FC charts are appended.
        Assert.Equal(new[] { 1, 3, 4, 6 }, snapshot.FcScores.Select(s => s.SongId).ToArray());

        var detailed = snapshot.FcScores[0];
        Assert.Equal(FcType.Fc, detailed.Fc);
        Assert.Equal(FsType.Fdx, detailed.Fs);
        Assert.True(detailed.MetricsAvailable);
        Assert.Equal(99.5, detailed.Achievements);
        Assert.Equal(320, detailed.DxRating);

        var simplified = snapshot.FcScores[1];
        Assert.Equal(3, simplified.SongId);
        Assert.False(simplified.MetricsAvailable);
        Assert.Equal(0, simplified.DxRating);
        Assert.Equal(0d, simplified.Achievements);
        Assert.Equal(0, simplified.DxScore);
        Assert.Equal(0, simplified.DxStar);
        Assert.Equal(FcType.FcPlus, simplified.Fc);
        Assert.Equal("Song 3", simplified.Title);
        Assert.Equal("Artist 3", simplified.Artist);
        Assert.Equal("13+", simplified.Level);
        Assert.Equal(13.7, simplified.Constant);
        Assert.Equal("https://assets2.lxns.net/maimai/jacket/3.png", simplified.CoverUrl);

        Assert.Equal(FcType.ApPlus, snapshot.FcScores.Single(s => s.SongId == 4).Fc);
        Assert.False(snapshot.FcScores.Single(s => s.SongId == 4).MetricsAvailable);
        Assert.DoesNotContain(snapshot.FcScores, s => s.SongId is 2 or 5);

        // Search contains every detailed record plus every simplified record, with no duplicates.
        Assert.Equal(new[] { 1, 2, 3, 4, 5, 6 }, snapshot.SearchScores.Select(s => s.SongId).ToArray());
        Assert.True(snapshot.SearchScores.Single(s => s.SongId == 1).MetricsAvailable);
        Assert.Equal(99.5, snapshot.SearchScores.Single(s => s.SongId == 1).Achievements);
        Assert.Equal(FcType.None, snapshot.SearchScores.Single(s => s.SongId == 2).Fc);
        Assert.False(snapshot.SearchScores.Single(s => s.SongId == 5).MetricsAvailable);
        Assert.Equal(FcType.None, snapshot.SearchScores.Single(s => s.SongId == 5).Fc);
        Assert.DoesNotContain(snapshot.Warnings, w => w.Contains("简化成绩接口"));
    }

    [Fact]
    public void Fc_falls_back_to_detailed_pool_when_simple_scores_fail()
    {
        var snapshot = Build(bests: BestsOk(
            new[]
            {
                TestData.Score(1, dxRating: 330, fc: "app"),
                TestData.Score(2, dxRating: 300, fc: "fc"),
                TestData.Score(3, dxRating: 290, fc: "fcp"),
                TestData.Score(4, dxRating: 280, fc: null),
                TestData.Score(5, dxRating: 270, fc: "ap"),
            },
            new[] { TestData.Score(6, "standard", dxRating: 260, fc: "fc") }));

        Assert.Equal(new[] { 1, 2, 3, 5, 6 }, snapshot.FcScores.Select(s => s.SongId).ToArray());
        Assert.All(snapshot.FcScores, s => Assert.True(s.MetricsAvailable));
        Assert.Equal(new[] { 1, 2, 3, 4, 5, 6 }, snapshot.SearchScores.Select(s => s.SongId).ToArray());
        Assert.Equal(new[] { 1, 5 }, snapshot.ApScores.Select(s => s.SongId).ToArray());
        Assert.Contains(snapshot.Warnings, w => w.Contains("简化成绩接口不可用"));
    }

    [Fact]
    public void Ap_scores_are_always_included_in_fc_scores_including_simplified_ap()
    {
        var snapshot = Build(
            bests: BestsOk(
                new[]
                {
                    TestData.Score(1, dxRating: 330, fc: "app"),
                    TestData.Score(2, dxRating: 320, fc: "ap"),
                    TestData.Score(3, dxRating: 310, fc: "fc"),
                },
                Array.Empty<LxnsScore>()),
            simple: FetchResult<List<LxnsSimpleScore>>.Ok(new List<LxnsSimpleScore>
            {
                TestData.Simple(4, "dx", fc: "app"),
                TestData.Simple(5, "dx", fc: "fc"),
                TestData.Simple(1, "dx", fc: "fc"),
            }));

        Assert.Equal(new[] { 1, 2 }, snapshot.ApScores.Select(s => s.SongId).ToArray());

        var fcIds = snapshot.FcScores.Select(s => s.SongId).ToHashSet();
        Assert.All(snapshot.ApScores, ap => Assert.Contains(ap.SongId, fcIds));
        Assert.Equal(new[] { 1, 2, 3, 4, 5 }, snapshot.FcScores.Select(s => s.SongId).ToArray());

        var simpleAp = snapshot.FcScores.Single(s => s.SongId == 4);
        Assert.Equal(FcType.ApPlus, simpleAp.Fc);
        Assert.False(simpleAp.MetricsAvailable);
        Assert.DoesNotContain(snapshot.ApScores, s => s.SongId == 4);
        Assert.Equal(FcType.ApPlus, snapshot.FcScores.Single(s => s.SongId == 1).Fc);
        Assert.True(snapshot.FcScores.Single(s => s.SongId == 1).MetricsAvailable);
    }

    [Fact]
    public void Search_includes_all_simplified_scores_even_without_fc_while_fc_excludes_them()
    {
        var snapshot = Build(
            bests: BestsOk(new[] { TestData.Score(1, dxRating: 310, fc: null) }, Array.Empty<LxnsScore>()),
            simple: FetchResult<List<LxnsSimpleScore>>.Ok(new List<LxnsSimpleScore>
            {
                TestData.Simple(2, fc: null),
                TestData.Simple(3, fc: "fc"),
                TestData.Simple(4, fc: "app"),
            }));

        Assert.Equal(new[] { 1, 2, 3, 4 }, snapshot.SearchScores.Select(s => s.SongId).ToArray());
        Assert.All(snapshot.SearchScores.Skip(1), s => Assert.False(s.MetricsAvailable));
        Assert.Equal(FcType.None, snapshot.SearchScores.Single(s => s.SongId == 2).Fc);
        Assert.Equal(new[] { 3, 4 }, snapshot.FcScores.Select(s => s.SongId).ToArray());
        Assert.Empty(snapshot.ApScores);
    }

    [Fact]
    public void Recents_preserve_api_order_and_pick_played_at_with_documented_precedence()
    {
        var all = TestData.Score(11, fc: "app");
        all.PlayTime = TestData.Json("\"2026-12-19T10:00:00Z\"");
        all.UploadTime = TestData.Json("\"2026-12-18T00:00:00Z\"");
        all.LastPlayedTime = TestData.Json("\"2026-12-17T00:00:00Z\"");

        var uploadOnly = TestData.Score(12, fc: "fc");
        uploadOnly.UploadTime = TestData.Json("\"2026-12-18T12:00:00Z\"");
        uploadOnly.LastPlayedTime = TestData.Json("\"2026-12-17T00:00:00Z\"");

        var lastOnly = TestData.Score(13, fc: null);
        lastOnly.LastPlayedTime = TestData.Json("\"2026-12-17T08:00:00Z\"");

        var none = TestData.Score(14, fc: null);

        var unix = TestData.Score(15, fc: "app");
        unix.PlayTime = TestData.Json("1797679200");

        var snapshot = Build(recents: FetchResult<List<LxnsScore>>.Ok(new List<LxnsScore> { all, uploadOnly, lastOnly, none, unix }));

        Assert.Equal(new[] { 11, 12, 13, 14, 15 }, snapshot.Recents.Select(r => r.Chart.SongId).ToArray());
        Assert.Equal(new DateTimeOffset(2026, 12, 19, 10, 0, 0, TimeSpan.Zero), snapshot.Recents[0].PlayedAt);
        Assert.Equal(new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero), snapshot.Recents[1].PlayedAt);
        Assert.Equal(new DateTimeOffset(2026, 12, 17, 8, 0, 0, TimeSpan.Zero), snapshot.Recents[2].PlayedAt);
        Assert.Equal(DateTimeOffset.MinValue, snapshot.Recents[3].PlayedAt);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1797679200), snapshot.Recents[4].PlayedAt);
        Assert.Equal("Song 11", snapshot.Recents[0].Chart.Title);
        Assert.All(snapshot.Recents, r => Assert.True(r.Chart.MetricsAvailable));

        Assert.Equal(new[] { 11, 12, 13, 14, 15 }, snapshot.SearchScores.Select(s => s.SongId).ToArray());
        Assert.Equal(new[] { 11, 12, 15 }, snapshot.FcScores.Select(s => s.SongId).ToArray());
        Assert.Equal(new[] { 11, 15 }, snapshot.ApScores.Select(s => s.SongId).ToArray());
    }

    [Fact]
    public void Recents_failure_yields_empty_list_and_a_recent_warning()
    {
        var snapshot = Build(recents: FetchResult<List<LxnsScore>>.Failed(UpstreamFailureKind.Timeout));

        Assert.Empty(snapshot.Recents);
        Assert.Contains(snapshot.Warnings, w => w.Contains("Recent 缓存不可用"));
        Assert.DoesNotContain(snapshot.Warnings, w => w.Contains("未开启"));
    }

    [Fact]
    public void All_four_score_sources_forbidden_produces_a_single_authorization_warning()
    {
        var snapshot = Build(
            bests: FetchResult<LxnsBestScores>.Failed(UpstreamFailureKind.Forbidden),
            ap: FetchResult<LxnsBestScores>.Failed(UpstreamFailureKind.Forbidden),
            recents: FetchResult<List<LxnsScore>>.Failed(UpstreamFailureKind.Forbidden),
            simple: FetchResult<List<LxnsSimpleScore>>.Failed(UpstreamFailureKind.Forbidden));

        var warning = Assert.Single(snapshot.Warnings);
        Assert.Contains("玩家未开启成绩读取授权", warning);
        Assert.Equal("理论值", snapshot.Player.Name);
        Assert.Empty(snapshot.Best15);
        Assert.Empty(snapshot.Best35);
        Assert.Empty(snapshot.ApScores);
        Assert.Empty(snapshot.FcScores);
        Assert.Empty(snapshot.SearchScores);
        Assert.Empty(snapshot.Recents);
    }

    [Fact]
    public void Partial_forbidden_warns_about_authorization_only_for_the_affected_sources()
    {
        var snapshot = Build(
            bests: BestsOk(new[] { TestData.Score(1, dxRating: 330, fc: "app") }, Array.Empty<LxnsScore>()),
            ap: FetchResult<LxnsBestScores>.Failed(UpstreamFailureKind.Forbidden),
            recents: FetchResult<List<LxnsScore>>.Failed(UpstreamFailureKind.NotFound),
            simple: FetchResult<List<LxnsSimpleScore>>.Failed(UpstreamFailureKind.Forbidden));

        Assert.Equal(3, snapshot.Warnings.Count);
        Assert.Contains(snapshot.Warnings, w => w.Contains("玩家未开启 AP 成绩读取授权"));
        Assert.Contains(snapshot.Warnings, w => w.Contains("Recent 缓存不可用"));
        Assert.Contains(snapshot.Warnings, w => w.Contains("玩家未开启完整成绩读取授权"));
        Assert.DoesNotContain(snapshot.Warnings, w => w.Contains("暂时无法读取最佳成绩"));
        Assert.Equal(new[] { 1 }, snapshot.ApScores.Select(s => s.SongId).ToArray());
        Assert.Equal(new[] { 1 }, snapshot.FcScores.Select(s => s.SongId).ToArray());
    }

    [Fact]
    public void Bests_failure_degrades_to_empty_best_lists_with_a_warning_and_keeps_other_sources()
    {
        var snapshot = Build(
            bests: FetchResult<LxnsBestScores>.Failed(UpstreamFailureKind.NotFound),
            recents: FetchResult<List<LxnsScore>>.Ok(new List<LxnsScore> { TestData.Score(21, dxRating: 200, fc: "app") }));

        Assert.Empty(snapshot.Best15);
        Assert.Empty(snapshot.Best35);
        Assert.Equal(new[] { 21 }, snapshot.SearchScores.Select(s => s.SongId).ToArray());
        Assert.Equal(new[] { 21 }, snapshot.ApScores.Select(s => s.SongId).ToArray());
        Assert.Equal(new[] { 21 }, snapshot.FcScores.Select(s => s.SongId).ToArray());
        Assert.Contains(snapshot.Warnings, w => w.Contains("最佳成绩（B50）接口暂不可用"));
        Assert.DoesNotContain(snapshot.Warnings, w => w.Contains("未开启"));
    }

    [Fact]
    public void Timeouts_rate_limits_and_server_errors_degrade_individually_without_authorization_wording()
    {
        var snapshot = Build(
            bests: BestsOk(new[] { TestData.Score(1, dxRating: 330, fc: "app") }, Array.Empty<LxnsScore>()),
            ap: FetchResult<LxnsBestScores>.Failed(UpstreamFailureKind.Timeout),
            recents: FetchResult<List<LxnsScore>>.Failed(UpstreamFailureKind.RateLimited),
            simple: FetchResult<List<LxnsSimpleScore>>.Failed(UpstreamFailureKind.ServerError));

        Assert.Equal(new[] { 1 }, snapshot.Best15.Select(s => s.SongId).ToArray());
        Assert.Equal(new[] { 1 }, snapshot.ApScores.Select(s => s.SongId).ToArray());
        Assert.Equal(new[] { 1 }, snapshot.FcScores.Select(s => s.SongId).ToArray());
        Assert.Equal(3, snapshot.Warnings.Count);
        Assert.Contains(snapshot.Warnings, w => w.Contains("AP 50 缓存接口不可用"));
        Assert.Contains(snapshot.Warnings, w => w.Contains("Recent 缓存不可用"));
        Assert.Contains(snapshot.Warnings, w => w.Contains("简化成绩接口不可用"));
        Assert.DoesNotContain(snapshot.Warnings, w => w.Contains("未开启"));
    }

    [Fact]
    public void Empty_b50_success_adds_a_helpful_warning()
    {
        var snapshot = Build(bests: BestsOk(Array.Empty<LxnsScore>(), Array.Empty<LxnsScore>()));

        Assert.Empty(snapshot.Best15);
        Assert.Empty(snapshot.Best35);
        Assert.Contains(snapshot.Warnings, w => w.Contains("未获取到最佳成绩（B50）"));
    }

    [Fact]
    public void Unavailable_catalog_adds_a_warning_and_falls_back_to_score_text()
    {
        var snapshot = Build(
            bests: BestsOk(new[] { TestData.Score(1, dxRating: 300, fc: "app") }, Array.Empty<LxnsScore>()),
            catalog: SongCatalog.Empty);

        var chart = Assert.Single(snapshot.SearchScores);
        Assert.Equal("Raw Song 1", chart.Title);
        Assert.Equal(string.Empty, chart.Artist);
        Assert.Equal("raw", chart.Level);
        Assert.Equal(0d, chart.Constant);
        Assert.Equal("段位 23", snapshot.Player.CourseRankName);
        Assert.Contains(snapshot.Warnings, w => w.Contains("曲目与段位目录暂不可用"));
    }

    [Fact]
    public void Warnings_are_short_fixed_chinese_strings_without_identifiers_or_upstream_text()
    {
        var snapshot = Build();
        var text = string.Join("\n", snapshot.Warnings);

        Assert.NotEmpty(snapshot.Warnings);
        Assert.DoesNotContain("888888888888888", text);
        Assert.DoesNotContain("http", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("score not found", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("invalid friend code", text, StringComparison.OrdinalIgnoreCase);
        Assert.All(snapshot.Warnings, warning => Assert.True(warning.Length < 80, warning));
    }

    [Fact]
    public void Snapshot_serializes_camel_case_numeric_enums_and_round_trips_with_client_web_options()
    {
        var snapshot = Build(bests: FetchResult<LxnsBestScores>.Ok(TestData.SampleBests()));

        Assert.Equal(15, snapshot.Best15.Count);
        Assert.Equal(35, snapshot.Best35.Count);
        Assert.Equal(4921, snapshot.Best15.Sum(s => s.DxRating));
        Assert.Equal(11712, snapshot.Best35.Sum(s => s.DxRating));
        Assert.Equal(50, snapshot.ApScores.Count);
        Assert.Equal(50, snapshot.FcScores.Count);
        Assert.Equal(50, snapshot.SearchScores.Count);
        Assert.Equal(3, snapshot.Warnings.Count);
        Assert.All(snapshot.ApScores, s => Assert.Equal(FcType.ApPlus, s.Fc));

        var json = JsonSerializer.Serialize(snapshot, BackendJson.Options);
        using (var document = JsonDocument.Parse(json))
        {
            var root = document.RootElement;
            Assert.True(root.TryGetProperty("player", out var player));
            Assert.True(root.TryGetProperty("best15", out var best15));
            Assert.True(root.TryGetProperty("best35", out _));
            Assert.True(root.TryGetProperty("apScores", out _));
            Assert.True(root.TryGetProperty("fcScores", out _));
            Assert.True(root.TryGetProperty("searchScores", out _));
            Assert.True(root.TryGetProperty("recents", out _));
            Assert.True(root.TryGetProperty("warnings", out _));
            Assert.True(root.TryGetProperty("fetchedAt", out _));
            Assert.False(root.TryGetProperty("Best15", out _));

            Assert.True(player.TryGetProperty("friendCode", out var friendCode));
            Assert.Equal(888888888888888L, friendCode.GetInt64());
            Assert.True(player.TryGetProperty("courseRankName", out var courseRankName));
            Assert.Equal("里皆传", courseRankName.GetString());
            Assert.True(player.TryGetProperty("classRankName", out var classRankName));
        Assert.Equal("LEGEND", classRankName.GetString());
            Assert.True(player.TryGetProperty("avatarUrl", out var avatarUrl));
            Assert.Equal("https://assets2.lxns.net/maimai/icon/1.png", avatarUrl.GetString());

            var first = best15[0];
            Assert.True(first.TryGetProperty("songId", out _));
            Assert.True(first.TryGetProperty("dxRating", out var dxRating));
            Assert.Equal(JsonValueKind.Number, dxRating.ValueKind);
            Assert.Equal(339, dxRating.GetInt32());
            Assert.True(first.TryGetProperty("metricsAvailable", out var metricsAvailable));
            Assert.True(metricsAvailable.GetBoolean());
            Assert.True(first.TryGetProperty("coverUrl", out var coverUrl));
            Assert.Equal("https://assets2.lxns.net/maimai/jacket/1.png", coverUrl.GetString());
            Assert.True(first.TryGetProperty("type", out var type));
            Assert.Equal(JsonValueKind.Number, type.ValueKind);
            Assert.Equal((int)ChartType.Dx, type.GetInt32());
            Assert.True(first.TryGetProperty("fc", out var fc));
            Assert.Equal((int)FcType.ApPlus, fc.GetInt32());
            Assert.False(first.TryGetProperty("uploadTime", out _));
        }

        // Same options as BackendClient in the WinUI app.
        var clientOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };
        var restored = JsonSerializer.Deserialize<PlayerSnapshot>(json, clientOptions);

        Assert.NotNull(restored);
        Assert.Equal("理论值", restored!.Player.Name);
        Assert.Equal(16633, restored.Player.Rating);
        Assert.Equal(15, restored.Best15.Count);
        Assert.Equal(35, restored.Best35.Count);
        Assert.Equal(50, restored.ApScores.Count);
        Assert.Equal(50, restored.FcScores.Count);
        Assert.Equal(50, restored.SearchScores.Count);
        Assert.Empty(restored.Recents);
        Assert.Equal(3, restored.Warnings.Count);
        Assert.Equal(FcType.ApPlus, restored.Best15[0].Fc);
        Assert.Equal(ChartType.Dx, restored.Best15[0].Type);
        Assert.Equal(ChartDifficulty.ReMaster, restored.Best15[0].Difficulty);
        Assert.True(restored.Best15[0].MetricsAvailable);
        Assert.Equal(TestData.FetchedAt, restored.FetchedAt);
    }
}
