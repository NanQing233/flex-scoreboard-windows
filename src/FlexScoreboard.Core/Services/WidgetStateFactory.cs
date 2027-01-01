using FlexScoreboard.Core.Models;

namespace FlexScoreboard.Core.Services;

/// <summary>Builds the complete shared widget payload from the current store.</summary>
public static class WidgetStateFactory
{
    /// <summary>A neutral state shown when nobody is signed in; it deliberately contains no sample scores.</summary>
    public static B15WidgetState CreateLoggedOut(DateTimeOffset? updatedAt = null) => new(
        IsSampleData: false,
        PlayerName: "未登录",
        Rating: 0,
        Best15Total: 0,
        Best15: Array.Empty<ChartScore>(),
        UpdatedAt: updatedAt ?? DateTimeOffset.Now,
        Best35: Array.Empty<ChartScore>(),
        Best35Total: 0,
        ApScores: Array.Empty<ChartScore>(),
        FcScores: Array.Empty<ChartScore>(),
        DxSelections: Array.Empty<ChartScore>(),
        StandardSelections: Array.Empty<ChartScore>(),
        Recents: Array.Empty<PlayedChart>(),
        RatingTrend: Array.Empty<RatingTrendPoint>(),
        UploadHeatmap: Array.Empty<UploadHeatmapDay>(),
        FeaturedSongProgress: null,
        Profile: null,
        IsLoggedOut: true);

    public static B15WidgetState FromStore(FlexScoreboardStore store, DateTimeOffset? updatedAt = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        var player = store.Player;
        return new B15WidgetState(
            IsSampleData: store.IsSampleData,
            PlayerName: player.Name,
            Rating: player.Rating,
            Best15Total: store.Best15Total,
            // Keep the complete lists here. Native-score rules can promote any row, so the
            // projection must see the whole list before widget cards paginate it. Official
            // totals are stored separately and are never recomputed from display ratings.
            Best15: store.Best15.ToList(),
            UpdatedAt: updatedAt ?? DateTimeOffset.Now,
            Best35: store.Best35.ToList(),
            Best35Total: store.Best35Total,
            ApScores: store.AllPerfectScores.ToList(),
            FcScores: store.FullComboScores.ToList(),
            DxSelections: store.DxSelections.ToList(),
            StandardSelections: store.StandardSelections.ToList(),
            Recents: store.Recents.ToList(),
            RatingTrend: store.RatingTrend.TakeLast(60).ToList(),
            UploadHeatmap: store.UploadHeatmap.TakeLast(120).ToList(),
            FeaturedSongProgress: store.FeaturedSongProgress is { } progress
                ? progress with { History = progress.History.TakeLast(20).ToList() }
                : null,
            Profile: new WidgetProfile(
                player.Name,
                player.Rating,
                player.CourseRank,
                player.CourseRankName,
                player.ClassRank,
                player.ClassRankName,
                player.Star,
                player.Trophy,
                player.AvatarUrl,
                player.UploadedAt,
                player.TrophyColor),
            ApCount: store.AllPerfectScores.Count,
            ApPlusCount: store.AllPerfectScores.Count(score => score.Fc == FcType.ApPlus),
            ApExactCount: store.AllPerfectScores.Count(score => score.Fc == FcType.Ap),
            FcCount: store.FullComboScores.Count,
            FcPlusCount: store.FullComboScores.Count(score => score.Fc == FcType.FcPlus),
            RecentsTotal: store.Recents.Count,
            ScoresTotal: store.AllScores.Count);
    }
}
