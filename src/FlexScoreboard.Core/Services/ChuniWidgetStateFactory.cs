using FlexScoreboard.Core.Models;

namespace FlexScoreboard.Core.Services;

public static class ChuniWidgetStateFactory
{
    /// <summary>A neutral state shown when nobody is signed in; it deliberately contains no sample scores.</summary>
    public static ChuniWidgetState CreateLoggedOut(DateTimeOffset? updatedAt = null) => new(
        IsSampleData: false,
        PlayerName: "未登录",
        Rating: 0,
        UpdatedAt: updatedAt ?? DateTimeOffset.Now,
        Profile: null,
        Best30: Array.Empty<ChuniChartScore>(),
        New20: Array.Empty<ChuniChartScore>(),
        Selections: Array.Empty<ChuniChartScore>(),
        Recents: Array.Empty<ChuniPlayedChart>(),
        RatingTrend: Array.Empty<ChuniRatingTrendPoint>(),
        UploadHeatmap: Array.Empty<UploadHeatmapDay>(),
        FeaturedSongProgress: null,
        IsLoggedOut: true);

    public static ChuniWidgetState FromSnapshot(ChuniSnapshot snapshot, DateTimeOffset? updatedAt = null)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return new ChuniWidgetState(
            IsSampleData: false,
            PlayerName: snapshot.Player.Name,
            Rating: snapshot.Player.Rating,
            UpdatedAt: updatedAt ?? DateTimeOffset.Now,
            // The shared widget state is display-only; do not persist the player's friend code.
            Profile: snapshot.Player with { FriendCode = 0 },
            // App pages need the full lists (Best 30 / New 20 / Selection 10 / Recent 50).
            // Widget cards take only the rows they render from these lists.
            Best30: snapshot.Best30.ToList(),
            New20: snapshot.New20.ToList(),
            Selections: snapshot.Selections.ToList(),
            Recents: snapshot.Recents.ToList(),
            RatingTrend: snapshot.RatingTrend.TakeLast(60).ToList(),
            UploadHeatmap: snapshot.UploadHeatmap.TakeLast(120).ToList(),
            FeaturedSongProgress: snapshot.FeaturedSongProgress is { } progress
                ? progress with { History = progress.History.TakeLast(20).ToList() }
                : null,
            AjcCount: snapshot.AjcCount,
            AjCount: snapshot.AjCount,
            FcOnlyCount: snapshot.FcOnlyCount,
            FcTotalCount: snapshot.FcTotalCount,
            FullChainCount: snapshot.FullChainCount,
            Best30Total: snapshot.Best30.Count,
            New20Total: snapshot.New20.Count,
            SelectionTotal: snapshot.Selections.Count,
            RecentsTotal: snapshot.Recents.Count,
            ScoresTotal: snapshot.ScoresTotal,
            // Official averages are captured from the unprojected official lists. The native
            // score projection only rewrites display ratings in Best30/New20, never these fields.
            Best30Average: ChuniRating.FrameAverage(snapshot.Best30, ChuniRating.BestFrame),
            New20Average: ChuniRating.FrameAverage(snapshot.New20, ChuniRating.NewFrame));
    }

    public static ChuniWidgetState CreateSample()
    {
        var now = DateTimeOffset.Now;
        var profile = new ChuniPlayerProfile(
            "离线旅人",
            42,
            14.25,
            "gold",
            100000000000002,
            3,
            4,
            1,
            12345.6,
            0.62,
            3210,
            9876,
            321,
            "星海漫游者",
            1,
            50,
            "ms-appx:///Assets/AppMark.png",
            now.AddMinutes(-5));
        var best30 = Enumerable.Range(1, 8)
            .Select(i => SampleChart(9000 + i, $"示例中二旧曲 {i:00}", i - 1, 15.20 - (i - 1) * 0.08, 1010000 - (i - 1) * 3000, i % 3 == 0 ? "fullcombo" : i % 2 == 0 ? "alljustice" : "alljusticecritical"))
            .ToList();
        var new20 = Enumerable.Range(1, 8)
            .Select(i => SampleChart(9200 + i, $"示例中二新曲 {i:00}", i - 1, 15.00 - (i - 1) * 0.07, 1009500 - (i - 1) * 2500, i % 2 == 0 ? "alljustice" : "alljusticecritical"))
            .ToList();
        var selections = Enumerable.Range(1, 8)
            .Select(i => SampleChart(9400 + i, $"示例中二候选 {i:00}", i - 1, 14.80 - (i - 1) * 0.06, 1008000 - (i - 1) * 2000, i % 2 == 0 ? "fullcombo" : "alljustice"))
            .ToList();
        var recents = Enumerable.Range(0, 8)
            .Select(i => new ChuniPlayedChart(
                SampleChart(9600 + i, $"示例中二游玩 {i + 1:00}", i % 5, 14.90 - i * 0.05, 1009000 - i * 4000, i % 2 == 0 ? "alljusticecritical" : "alljustice"),
                now.AddHours(-i).AddMinutes(-12)))
            .ToList();
        var trend = Enumerable.Range(0, 7)
            .Select(i =>
            {
                var rating = 13.45 + i * 0.1333;
                return new ChuniRatingTrendPoint(
                    DateTime.Today.AddDays(i - 6).ToString("yyyy-MM-dd"),
                    Math.Round(rating, 2),
                    Math.Round(rating + 0.2, 2),
                    Math.Round(rating - 0.1, 2),
                    Math.Round(rating - 0.2, 2),
                    Math.Round(rating + 0.1, 2));
            })
            .ToList();
        var heatmap = Enumerable.Range(0, 14)
            .Select(i => new UploadHeatmapDay(
                DateTime.Today.AddDays(-i).ToString("yyyy-MM-dd"),
                i % 4 == 0 ? 4 : i % 3 == 0 ? 2 : i % 2 == 0 ? 1 : 0))
            .Where(day => day.Count > 0)
            .OrderBy(day => day.Date, StringComparer.Ordinal)
            .ToList();
        var featured = recents[0];
        var older = featured.Chart with { Score = featured.Chart.Score - 12000, Rating = Math.Round(featured.Chart.Rating - 0.18, 2) };
        var progress = new ChuniSongProgress(featured.Chart, new[]
        {
            new ChuniPlayedChart(older, featured.PlayedAt.AddDays(-3)),
            new ChuniPlayedChart(featured.Chart, featured.PlayedAt),
        });
        return new ChuniWidgetState(
            IsSampleData: true,
            PlayerName: profile.Name,
            Rating: profile.Rating,
            UpdatedAt: now,
            Profile: profile,
            Best30: best30,
            New20: new20,
            Selections: selections,
            Recents: recents,
            RatingTrend: trend,
            UploadHeatmap: heatmap,
            FeaturedSongProgress: progress,
            AjcCount: 6,
            AjCount: 5,
            FcOnlyCount: 4,
            FcTotalCount: 15,
            FullChainCount: 7,
            Best30Total: 30,
            New20Total: 20,
            SelectionTotal: 10,
            RecentsTotal: 50,
            ScoresTotal: 24,
            Best30Average: ChuniRating.FrameAverage(best30, ChuniRating.BestFrame),
            New20Average: ChuniRating.FrameAverage(new20, ChuniRating.NewFrame));
    }

    private static ChuniChartScore SampleChart(int id, string title, int index, double rating, int score, string fullCombo)
    {
        return new ChuniChartScore(
            SongId: id,
            Title: title,
            Artist: "示例曲师",
            DifficultyIndex: index % 2 == 0 ? 3 : 4,
            DifficultyName: index % 2 == 0 ? "Master" : "Ultima",
            Level: index % 2 == 0 ? "14+" : "15",
            Constant: 14.7,
            Score: score,
            Rating: Math.Round(rating, 2),
            OverPower: 42.5,
            Clear: "catastrophy",
            FullCombo: fullCombo,
            FullChain: "fullchain2",
            Rank: score >= 1009000 ? "sssp" : "sss",
            CoverUrl: null,
            MetricsAvailable: true);
    }
}
