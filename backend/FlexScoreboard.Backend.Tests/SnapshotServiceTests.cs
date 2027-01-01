using System.Text.Json;
using FlexScoreboard.Backend.Lxns;
using FlexScoreboard.Backend.Services;
using FlexScoreboard.Core.Models;

namespace FlexScoreboard.Backend.Tests;

public class SnapshotServiceTests
{
    private static (SnapshotService Service, FakeLxnsApi Api, MutableTimeProvider Time, CapturingLogger<SnapshotService> Log) CreateService(
        IMetadataSource? metadataSource = null)
    {
        var api = new FakeLxnsApi();
        var time = new MutableTimeProvider(TestData.FetchedAt);
        var metadata = new MetadataProvider(metadataSource ?? FakeMetadataSource.Returning(TestData.FullCatalog), MetadataProvider.DefaultTtl, time);
        var log = new CapturingLogger<SnapshotService>();
        return (new SnapshotService(api, metadata, log, time), api, time, log);
    }

    [Theory]
    [InlineData("weibo")]
    [InlineData("friend")]
    [InlineData("qqq")]
    [InlineData("")]
    [InlineData(null)]
    public async Task Unknown_mode_is_rejected_with_400_before_any_upstream_call(string? mode)
    {
        var (service, api, _, _) = CreateService();

        var exception = await Assert.ThrowsAsync<ApiException>(() => service.GetSnapshotAsync(mode, "888888888888888", CancellationToken.None));

        Assert.Equal(400, exception.Error.StatusCode);
        Assert.Equal("invalid_mode", exception.Error.Code);
        Assert.Matches("[\u4e00-\u9fff]", exception.Error.Message);
        Assert.Empty(api.Calls);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("88888888888888a")]
    [InlineData("../888888888888888")]
    [InlineData("888888888888888/scores")]
    [InlineData("888 888")]
    [InlineData("１２３")]
    [InlineData("123456789012345678901")]
    [InlineData(null)]
    public async Task Invalid_values_are_rejected_with_400_before_any_upstream_call(string? value)
    {
        var (service, api, _, _) = CreateService();

        var exception = await Assert.ThrowsAsync<ApiException>(() => service.GetSnapshotAsync("friendCode", value, CancellationToken.None));

        Assert.Equal(400, exception.Error.StatusCode);
        Assert.Equal("invalid_value", exception.Error.Code);
        Assert.Matches("[\u4e00-\u9fff]", exception.Error.Message);
        Assert.Empty(api.Calls);
    }

    [Theory]
    [InlineData("friendCode")]
    [InlineData("friend_code")]
    [InlineData("FRIENDCODE")]
    [InlineData("Friend-Code")]
    [InlineData(" friend_code ")]
    public async Task Friend_code_mode_aliases_are_accepted_and_trimmed(string mode)
    {
        var (service, api, _, log) = CreateService();

        var snapshot = await service.GetSnapshotAsync(mode, " 888888888888888 ", CancellationToken.None);

        Assert.Equal("理论值", snapshot.Player.Name);
        Assert.Equal("player_friendCode:888888888888888", api.Calls[0]);
        Assert.DoesNotContain(api.Calls, call => call.StartsWith("player_qq", StringComparison.Ordinal));
        Assert.DoesNotContain("888888888888888", log.AllText);
    }

    [Fact]
    public async Task Qq_mode_resolves_the_bound_friend_code_and_uses_it_for_all_score_endpoints()
    {
        var (service, api, _, log) = CreateService();
        api.PlayerByQq = (_, _) => Task.FromResult(new LxnsPlayer
        {
            Name = "QQ 玩家",
            Rating = 15000,
            FriendCode = 777777777777777,
            CourseRank = 22,
            ClassRank = 20,
            Star = 0,
            Trophy = new LxnsTrophy { Name = "测试称号" },
            Icon = new LxnsIcon { Id = 2 },
        });

        var snapshot = await service.GetSnapshotAsync("QQ", " 123456789 ", CancellationToken.None);

        Assert.Equal("QQ 玩家", snapshot.Player.Name);
        Assert.Equal(777777777777777L, snapshot.Player.FriendCode);
        Assert.Equal("SSS5", snapshot.Player.ClassRankName);
        Assert.Contains("player_qq:123456789", api.Calls);
        Assert.Contains("bests:777777777777777", api.Calls);
        Assert.Contains("bests_ap:777777777777777", api.Calls);
        Assert.Contains("recents:777777777777777", api.Calls);
        Assert.Contains("scores:777777777777777", api.Calls);
        Assert.DoesNotContain(api.Calls, call => call.Contains("123456789", StringComparison.Ordinal) && !call.StartsWith("player_qq:", StringComparison.Ordinal));
        Assert.DoesNotContain("123456789", log.AllText);
        Assert.DoesNotContain("777777777777777", log.AllText);
    }

    [Fact]
    public async Task Qq_lookup_without_a_bound_friend_code_returns_404_and_skips_score_endpoints()
    {
        var (service, api, _, log) = CreateService();
        api.PlayerByQq = (_, _) => Task.FromResult(new LxnsPlayer { Name = "QQ 玩家", FriendCode = 0 });

        var exception = await Assert.ThrowsAsync<ApiException>(() => service.GetSnapshotAsync("qq", "123456789", CancellationToken.None));

        Assert.Equal(404, exception.Error.StatusCode);
        Assert.Equal("player_not_found", exception.Error.Code);
        Assert.Equal(new[] { "player_qq:123456789" }, api.Calls);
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
    public async Task Player_failure_maps_to_contract_error_and_does_not_call_score_endpoints(
        UpstreamFailureKind kind,
        int expectedStatus,
        string expectedCode)
    {
        var (service, api, _, log) = CreateService();
        api.PlayerByFriendCode = (_, _) => Task.FromException<LxnsPlayer>(new UpstreamException(kind, 500));

        var exception = await Assert.ThrowsAsync<ApiException>(() => service.GetSnapshotAsync("friendCode", "888888888888888", CancellationToken.None));

        Assert.Equal(expectedStatus, exception.Error.StatusCode);
        Assert.Equal(expectedCode, exception.Error.Code);
        Assert.Matches("[\u4e00-\u9fff]", exception.Error.Message);
        Assert.Equal(new[] { "player_friendCode:888888888888888" }, api.Calls);
        Assert.Contains("mode=friendCode", log.AllText);
        Assert.Contains($"error={expectedCode}", log.AllText);
        Assert.DoesNotContain("888888888888888", log.AllText);
        Assert.DoesNotContain("Upstream request failed", log.AllText);
    }

    [Fact]
    public async Task Optional_404s_degrade_to_warnings_and_return_a_complete_sample_like_snapshot()
    {
        var (service, api, time, log) = CreateService();

        var snapshot = await service.GetSnapshotAsync("friendCode", "888888888888888", CancellationToken.None);

        Assert.Equal(15, snapshot.Best15.Count);
        Assert.Equal(35, snapshot.Best35.Count);
        Assert.Equal(4921, snapshot.Best15.Sum(s => s.DxRating));
        Assert.Equal(11712, snapshot.Best35.Sum(s => s.DxRating));
        Assert.Equal(50, snapshot.ApScores.Count);
        Assert.Equal(50, snapshot.FcScores.Count);
        Assert.Equal(50, snapshot.SearchScores.Count);
        Assert.Empty(snapshot.Recents);
        Assert.Equal(3, snapshot.Warnings.Count);
        Assert.Contains(snapshot.Warnings, w => w.Contains("AP 50 缓存接口不可用") && w.Contains("详细最佳成绩"));
        Assert.Contains(snapshot.Warnings, w => w.Contains("Recent 缓存不可用"));
        Assert.Contains(snapshot.Warnings, w => w.Contains("简化成绩接口不可用"));
        Assert.All(snapshot.ApScores, s => Assert.Equal(FcType.ApPlus, s.Fc));
        Assert.All(snapshot.ApScores, s => Assert.True(s.MetricsAvailable));
        Assert.All(snapshot.FcScores, s => Assert.True(s.IsFullCombo));
        Assert.Equal("理论值", snapshot.Player.Name);
        Assert.Equal(16633, snapshot.Player.Rating);
        Assert.Equal("里皆传", snapshot.Player.CourseRankName);
        Assert.Equal("LEGEND", snapshot.Player.ClassRankName);
        Assert.Equal("avatar.png", snapshot.Player.AvatarAssetName);
        Assert.Equal("https://assets2.lxns.net/maimai/icon/1.png", snapshot.Player.AvatarUrl);
        Assert.Equal(time.GetUtcNow(), snapshot.FetchedAt);
        Assert.Contains("bests:888888888888888", api.Calls);
        Assert.Contains("bests_ap:888888888888888", api.Calls);
        Assert.Contains("recents:888888888888888", api.Calls);
        Assert.Contains("scores:888888888888888", api.Calls);
        Assert.Contains("Snapshot lookup succeeded", log.AllText);
        Assert.DoesNotContain("888888888888888", log.AllText);
    }

    [Fact]
    public async Task All_optional_score_sources_forbidden_still_returns_snapshot_with_authorization_warning()
    {
        var (service, api, _, log) = CreateService();
        api.Bests = (_, _) => Task.FromException<LxnsBestScores>(new UpstreamException(UpstreamFailureKind.Forbidden, 403));
        api.ApBests = (_, _) => Task.FromException<LxnsBestScores>(new UpstreamException(UpstreamFailureKind.Forbidden, 403));
        api.Recents = (_, _) => Task.FromException<List<LxnsScore>>(new UpstreamException(UpstreamFailureKind.Forbidden, 403));
        api.SimpleScores = (_, _) => Task.FromException<List<LxnsSimpleScore>>(new UpstreamException(UpstreamFailureKind.Forbidden, 403));

        var snapshot = await service.GetSnapshotAsync("friendCode", "888888888888888", CancellationToken.None);

        var warning = Assert.Single(snapshot.Warnings);
        Assert.Contains("玩家未开启成绩读取授权", warning);
        Assert.Equal("理论值", snapshot.Player.Name);
        Assert.Empty(snapshot.Best15);
        Assert.Empty(snapshot.Best35);
        Assert.Empty(snapshot.ApScores);
        Assert.Empty(snapshot.FcScores);
        Assert.Empty(snapshot.SearchScores);
        Assert.Empty(snapshot.Recents);
        Assert.Contains("Snapshot lookup succeeded", log.AllText);
        Assert.DoesNotContain("888888888888888", log.AllText);
    }

    [Fact]
    public async Task Optional_timeouts_network_and_rate_limit_errors_degrade_individually()
    {
        var (service, api, _, _) = CreateService();
        api.ApBests = (_, _) => Task.FromException<LxnsBestScores>(new UpstreamException(UpstreamFailureKind.Timeout, null));
        api.Recents = (_, _) => Task.FromException<List<LxnsScore>>(new UpstreamException(UpstreamFailureKind.Network, null));
        api.SimpleScores = (_, _) => Task.FromException<List<LxnsSimpleScore>>(new UpstreamException(UpstreamFailureKind.RateLimited, 429));

        var snapshot = await service.GetSnapshotAsync("friendCode", "888888888888888", CancellationToken.None);

        Assert.Equal(15, snapshot.Best15.Count);
        Assert.Equal(35, snapshot.Best35.Count);
        Assert.Equal(50, snapshot.ApScores.Count);
        Assert.Equal(50, snapshot.FcScores.Count);
        Assert.Equal(50, snapshot.SearchScores.Count);
        Assert.Empty(snapshot.Recents);
        Assert.Equal(3, snapshot.Warnings.Count);
        Assert.Contains(snapshot.Warnings, w => w.Contains("AP 50 缓存接口不可用"));
        Assert.Contains(snapshot.Warnings, w => w.Contains("Recent 缓存不可用"));
        Assert.Contains(snapshot.Warnings, w => w.Contains("简化成绩接口不可用"));
        Assert.DoesNotContain(snapshot.Warnings, w => w.Contains("未开启"));
    }

    [Fact]
    public async Task Bests_failure_still_returns_a_snapshot_with_a_b50_warning()
    {
        var (service, api, _, log) = CreateService();
        api.Bests = (_, _) => Task.FromException<LxnsBestScores>(new UpstreamException(UpstreamFailureKind.ServerError, 500));

        var snapshot = await service.GetSnapshotAsync("friendCode", "888888888888888", CancellationToken.None);

        Assert.Empty(snapshot.Best15);
        Assert.Empty(snapshot.Best35);
        Assert.Empty(snapshot.ApScores);
        Assert.Empty(snapshot.FcScores);
        Assert.Empty(snapshot.SearchScores);
        Assert.Contains(snapshot.Warnings, w => w.Contains("最佳成绩（B50）接口暂不可用"));
        Assert.Equal("理论值", snapshot.Player.Name);
        Assert.Contains("Snapshot lookup succeeded", log.AllText);
    }

    [Fact]
    public async Task Unexpected_optional_exception_degrades_without_logging_its_raw_message()
    {
        var (service, api, _, log) = CreateService();
        api.Recents = (_, _) => Task.FromException<List<LxnsScore>>(new InvalidOperationException("raw-secret-optional-detail"));

        var snapshot = await service.GetSnapshotAsync("friendCode", "888888888888888", CancellationToken.None);

        Assert.Empty(snapshot.Recents);
        Assert.Contains(snapshot.Warnings, w => w.Contains("Recent 缓存不可用"));
        Assert.Equal(50, snapshot.ApScores.Count);
        Assert.DoesNotContain("raw-secret-optional-detail", log.AllText);
        Assert.Contains("InvalidOperationException", log.AllText);
        Assert.Contains("Snapshot lookup succeeded", log.AllText);
    }

    [Fact]
    public async Task Metadata_failure_still_returns_snapshot_with_catalog_warning_and_fallbacks()
    {
        var metadataSource = FakeMetadataSource.Throwing(new UpstreamException(UpstreamFailureKind.Timeout, null));
        var (service, _, _, log) = CreateService(metadataSource);

        var snapshot = await service.GetSnapshotAsync("friendCode", "888888888888888", CancellationToken.None);

        Assert.Equal(15, snapshot.Best15.Count);
        Assert.Equal(35, snapshot.Best35.Count);
        Assert.Contains(snapshot.Warnings, w => w.Contains("曲目与段位目录暂不可用"));
        Assert.Equal("Raw Song 1", snapshot.Best15[0].Title);
        Assert.Equal(string.Empty, snapshot.Best15[0].Artist);
        Assert.Equal(0d, snapshot.Best15[0].Constant);
        Assert.Equal("段位 23", snapshot.Player.CourseRankName);
        Assert.Contains("Snapshot lookup succeeded", log.AllText);
        Assert.DoesNotContain("Upstream request failed", log.AllText);
    }

    [Fact]
    public async Task Snapshot_round_trips_with_client_web_options_and_uses_camel_case_numeric_enums()
    {
        var (service, _, _, _) = CreateService();

        var snapshot = await service.GetSnapshotAsync("friendCode", "888888888888888", CancellationToken.None);
        var json = JsonSerializer.Serialize(snapshot, BackendJson.Options);

        using (var document = JsonDocument.Parse(json))
        {
            var root = document.RootElement;
            Assert.True(root.TryGetProperty("best15", out var best15));
            Assert.True(root.TryGetProperty("apScores", out _));
            Assert.True(root.TryGetProperty("fetchedAt", out _));
            Assert.True(root.TryGetProperty("warnings", out _));
            var first = best15[0];
            Assert.True(first.TryGetProperty("songId", out _));
            Assert.True(first.TryGetProperty("dxRating", out var dxRating));
            Assert.Equal(339, dxRating.GetInt32());
            Assert.True(first.TryGetProperty("metricsAvailable", out var metricsAvailable));
            Assert.True(metricsAvailable.GetBoolean());
            Assert.True(first.TryGetProperty("fc", out var fc));
            Assert.Equal((int)FcType.ApPlus, fc.GetInt32());
            Assert.True(first.TryGetProperty("difficulty", out var difficulty));
            Assert.Equal((int)ChartDifficulty.ReMaster, difficulty.GetInt32());
        }

        var clientOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };
        var restored = JsonSerializer.Deserialize<PlayerSnapshot>(json, clientOptions);

        Assert.NotNull(restored);
        Assert.Equal("理论值", restored!.Player.Name);
        Assert.Equal(16633, restored.Player.Rating);
        Assert.Equal("里皆传", restored.Player.CourseRankName);
        Assert.Equal("LEGEND", restored.Player.ClassRankName);
        Assert.Equal(15, restored.Best15.Count);
        Assert.Equal(35, restored.Best35.Count);
        Assert.Equal(50, restored.ApScores.Count);
        Assert.Equal(50, restored.FcScores.Count);
        Assert.Equal(50, restored.SearchScores.Count);
        Assert.Empty(restored.Recents);
        Assert.Equal(3, restored.Warnings.Count);
        Assert.All(restored.ApScores, s => Assert.Equal(FcType.ApPlus, s.Fc));
        Assert.Equal(TestData.FetchedAt, restored.FetchedAt);
    }

    [Fact]
    public async Task Logs_never_contain_player_identifier_headers_or_upstream_urls()
    {
        var (service, _, _, log) = CreateService();

        await service.GetSnapshotAsync("friendCode", "888888888888888", CancellationToken.None);

        var text = log.AllText;
        Assert.Contains("Snapshot lookup started", text);
        Assert.Contains("Snapshot lookup succeeded", text);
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
            return TestData.Player();
        };
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.GetSnapshotAsync("friendCode", "888888888888888", cts.Token));
    }
}
