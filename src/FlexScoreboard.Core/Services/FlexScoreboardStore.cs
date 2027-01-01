using FlexScoreboard.Core.Models;
using FlexScoreboard.Core.SampleData;

namespace FlexScoreboard.Core.Services;

/// <summary>
/// The single data source read by all pages. It starts with the bundled offline sample and
/// can be replaced in place by a real snapshot fetched through the local backend. Preferences
/// (such as RecentCount) survive switching data sources.
/// </summary>
public sealed class FlexScoreboardStore
{
    private readonly SampleScoreStore _sample;

    private FlexScoreboardStore(SampleScoreStore sample)
    {
        _sample = sample;
        Settings = new AppSettings();
        ApplySample();
    }

    public AppSettings Settings { get; }
    public PlayerProfile Player { get; private set; } = null!;
    public IReadOnlyList<ChartScore> AllScores { get; private set; } = Array.Empty<ChartScore>();
    public IReadOnlyList<ChartScore> Best15 { get; private set; } = Array.Empty<ChartScore>();
    public IReadOnlyList<ChartScore> Best35 { get; private set; } = Array.Empty<ChartScore>();
    public IReadOnlyList<ChartScore> AllPerfectScores { get; private set; } = Array.Empty<ChartScore>();
    public IReadOnlyList<ChartScore> FullComboScores { get; private set; } = Array.Empty<ChartScore>();
    public IReadOnlyList<PlayedChart> Recents { get; private set; } = Array.Empty<PlayedChart>();
    public IReadOnlyList<ChartScore> DxSelections { get; private set; } = Array.Empty<ChartScore>();
    public IReadOnlyList<ChartScore> StandardSelections { get; private set; } = Array.Empty<ChartScore>();
    public IReadOnlyList<RatingTrendPoint> RatingTrend { get; private set; } = Array.Empty<RatingTrendPoint>();
    public IReadOnlyList<UploadHeatmapDay> UploadHeatmap { get; private set; } = Array.Empty<UploadHeatmapDay>();
    public SongProgress? FeaturedSongProgress { get; private set; }

    public bool IsSampleData { get; private set; }
    public string DataSourceLabel { get; private set; } = string.Empty;
    public IReadOnlyList<string> Warnings { get; private set; } = Array.Empty<string>();
    public DateTimeOffset? LastFetchedAt { get; private set; }
    public long SnapshotVersion { get; private set; }

    public int Best15Total => Best15.Sum(score => score.DxRating);
    public int Best35Total => Best35.Sum(score => score.DxRating);
    public int TotalRating => Best15Total + Best35Total;

    public static FlexScoreboardStore CreateSample() => new(SampleScoreStore.Create());

    public IReadOnlyList<PlayedChart> GetVisibleRecents() =>
        Recents.Take(Settings.RecentCount).ToList();

    public IReadOnlyList<ChartScore> Search(ScoreQuery query) =>
        ScoreSearchService.Filter(AllScores, query);

    public void ApplySnapshot(PlayerSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        SnapshotVersion++;

        Player = snapshot.Player;
        Best15 = snapshot.Best15;
        Best35 = snapshot.Best35;
        AllPerfectScores = snapshot.ApScores;
        FullComboScores = snapshot.FcScores;
        Recents = snapshot.Recents;
        DxSelections = snapshot.DxSelections ?? Array.Empty<ChartScore>();
        StandardSelections = snapshot.StandardSelections ?? Array.Empty<ChartScore>();
        RatingTrend = snapshot.RatingTrend ?? Array.Empty<RatingTrendPoint>();
        UploadHeatmap = snapshot.UploadHeatmap ?? Array.Empty<UploadHeatmapDay>();
        FeaturedSongProgress = snapshot.FeaturedSongProgress;
        AllScores = snapshot.SearchScores.Count > 0
            ? snapshot.SearchScores
            : snapshot.Best15.Concat(snapshot.Best35).Concat(snapshot.ApScores).Concat(snapshot.Recents.Select(r => r.Chart))
                .GroupBy(ChartIdentity).Select(group => group.First()).ToList();
        Warnings = snapshot.Warnings;
        LastFetchedAt = snapshot.FetchedAt;
        IsSampleData = false;
        DataSourceLabel = $"落雪开发者 API · 玩家 {Player.FriendCode}";
    }

    public void ResetToSample() => ApplySample();

    /// <summary>
    /// Drops the current player's scores without restoring the bundled sample.
    /// Used while switching accounts so a failed load cannot keep showing the previous person.
    /// </summary>
    public void Clear()
    {
        SnapshotVersion++;
        Player = new PlayerProfile(
            string.Empty, 0, 0, 0, string.Empty, 0, string.Empty, 0, string.Empty, string.Empty, default);
        AllScores = Array.Empty<ChartScore>();
        Best15 = Array.Empty<ChartScore>();
        Best35 = Array.Empty<ChartScore>();
        AllPerfectScores = Array.Empty<ChartScore>();
        FullComboScores = Array.Empty<ChartScore>();
        Recents = Array.Empty<PlayedChart>();
        DxSelections = Array.Empty<ChartScore>();
        StandardSelections = Array.Empty<ChartScore>();
        RatingTrend = Array.Empty<RatingTrendPoint>();
        UploadHeatmap = Array.Empty<UploadHeatmapDay>();
        FeaturedSongProgress = null;
        Warnings = Array.Empty<string>();
        LastFetchedAt = null;
        IsSampleData = false;
        DataSourceLabel = string.Empty;
    }

    private void ApplySample()
    {
        SnapshotVersion++;
        Player = _sample.Player;
        AllScores = _sample.AllScores;
        Best15 = _sample.Best15;
        Best35 = _sample.Best35;
        AllPerfectScores = _sample.AllPerfectScores;
        FullComboScores = _sample.FullComboScores;
        Recents = _sample.Recents;
        DxSelections = _sample.Best15.Take(10).ToList();
        StandardSelections = _sample.Best35.Take(10).ToList();
        RatingTrend = BuildSampleTrend(_sample);
        UploadHeatmap = BuildSampleHeatmap();
        FeaturedSongProgress = BuildSampleSongProgress(_sample);
        Warnings = Array.Empty<string>();
        LastFetchedAt = null;
        IsSampleData = true;
        DataSourceLabel = "本地示例数据";
    }

    private static (int SongId, ChartType Type, ChartDifficulty Difficulty) ChartIdentity(ChartScore score) =>
        (score.SongId, score.Type, score.Difficulty);

    private static IReadOnlyList<RatingTrendPoint> BuildSampleTrend(SampleScoreStore sample)
    {
        var points = new List<RatingTrendPoint>();
        var today = DateTime.Today;
        for (var i = 0; i < 7; i++)
        {
            var stepsBack = 6 - i;
            var dx = Math.Max(0, sample.Best15Total - stepsBack * 41);
            var standard = Math.Max(0, sample.Best35Total - stepsBack * 79);
            points.Add(new RatingTrendPoint(
                today.AddDays(-stepsBack).ToString("yyyy-MM-dd"),
                dx + standard,
                standard,
                dx));
        }

        return points;
    }

    private static IReadOnlyList<UploadHeatmapDay> BuildSampleHeatmap()
    {
        var days = new List<UploadHeatmapDay>();
        var today = DateTime.Today;
        for (var i = 13; i >= 0; i--)
        {
            var count = i % 4 == 0 ? 3 : i % 3 == 0 ? 2 : i % 2 == 0 ? 1 : 0;
            if (count > 0)
            {
                days.Add(new UploadHeatmapDay(today.AddDays(-i).ToString("yyyy-MM-dd"), count));
            }
        }

        return days;
    }

    private static SongProgress? BuildSampleSongProgress(SampleScoreStore sample)
    {
        var recent = sample.Recents.FirstOrDefault();
        if (recent is null) return null;
        var chart = recent.Chart;
        var older = chart with
        {
            Achievements = Math.Max(0, chart.Achievements - 0.85),
            DxRating = Math.Max(0, chart.DxRating - 3),
            MetricsAvailable = true,
        };
        return new SongProgress(chart, new[]
        {
            new PlayedChart(older, recent.PlayedAt.AddDays(-4)),
            new PlayedChart(chart, recent.PlayedAt),
        });
    }
}
