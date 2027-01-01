using FlexScoreboard.Core.Models;
using FlexScoreboard.Core.Plugins;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using FlexScoreboard.Services;
using System.Globalization;

namespace FlexScoreboard.Presentation;

/// <summary>
/// UI projection of a CHUNITHM chart score. It exposes exactly the same binding property names as
/// <see cref="ScoreCardView"/> so both games can share the BestScoreCardTemplate card layout.
/// </summary>
public sealed class ChuniScoreCardView
{
    public ChuniScoreCardView(ChuniChartScore model, int? rank = null, IReadOnlyList<NativeScoreRule>? rules = null)
    {
        Model = model;
        Rank = rank;
        _rules = rules ?? Array.Empty<NativeScoreRule>();

        var rankColors = Palette.RankColors(rank);
        RankBackground = rankColors.Background;
        RankForeground = rankColors.Foreground;
    }

    public ChuniChartScore Model { get; }
    public int? Rank { get; }
    private readonly IReadOnlyList<NativeScoreRule> _rules;
    private NativeScoreStyle Style => NativeScoreStyle.Resolve(_rules, Model.MetricsAvailable, Model.MetricsAvailable);
    private double DisplayRating => NativeScoreProjection.Rating(Model, _rules);

    public ImageSource Cover => RemoteImages.Load(Model.CoverUrl, 160, PageUi.ChuniPlaceholder);
    public string CoverAlt => $"{Title} 曲绘";
    public string Title => string.IsNullOrWhiteSpace(Model.Title) ? "未知曲目" : Model.Title;
    public string Artist => Model.Artist;

    // CHUNITHM has no chart type (no DX / standard), so the type badge stays collapsed.
    public string TypeLabel => string.Empty;
    public SolidColorBrush TypeBackground => GameColors.Solid("#00FFFFFF");
    public Visibility TypeVisibility => Visibility.Collapsed;

    public string DifficultyLabel => ChuniUi.DifficultyName(Model);
    public Brush DifficultyBackground => GameColors.ChuniDifficultyColors(Model.DifficultyIndex).Background;
    public Brush DifficultyForeground => GameColors.ChuniDifficultyColors(Model.DifficultyIndex).Foreground;
    public string LevelText => ChuniUi.LevelText(Model);
    public string ConstantText => ChuniUi.ConstantText(Model);
    public Visibility ConstantVisibility => Model.Constant > 0 ? Visibility.Visible : Visibility.Collapsed;

    public string FcText => ChuniUi.FullComboLabel(Model.FullCombo);
    public Visibility FcVisibility => string.IsNullOrEmpty(FcText) ? Visibility.Collapsed : Visibility.Visible;
    public Brush FcBackground => GameColors.ChuniFullComboBrush(Model.FullCombo);
    public Brush FcForeground => GameColors.ChuniFullComboForeground(Model.FullCombo);

    public string FsText => ChuniUi.FullChainLabel(Model.FullChain);
    public Visibility FsVisibility => string.IsNullOrEmpty(FsText) ? Visibility.Collapsed : Visibility.Visible;
    public Brush FsBackground => GameColors.CyanSoftBrush;
    public Brush FsForeground => GameColors.CyanBrush;

    public string AchievementText => ChuniUi.ScoreText(Model);
    public Brush AchievementForeground => Model.MetricsAvailable
        ? (Style.AchievementColor is string color ? Palette.Brush(color) : GameColors.ChuniRankBrush(Model.Score))
        : GameColors.FlatBrush;
    public string RateText => Model.MetricsAvailable ? ChuniUi.RankLabel(Model.Rank) : string.Empty;

    // Main value is the score, and the pill carries the Rating (no DX RATING in CHUNITHM).
    public string DxRatingText => _rules.Count > 0 && Model.MetricsAvailable
        ? $"插件 {DisplayRating.ToString("0.00", CultureInfo.InvariantCulture)}" : ChuniUi.RatingText(Model);
    public string DxRatingCaption => _rules.Count > 0 && Model.MetricsAvailable ? "插件计算" : "RATING";

    public Brush RatingBackground => Model.MetricsAvailable
        ? (Style.RatingBackground is string background ? Palette.Brush(background) : GameColors.ChuniRatingSoftBrush(DisplayRating))
        : GameColors.FlatSoftBrush;
    public Brush RatingForeground => Model.MetricsAvailable
        ? (Style.RatingColor is string color
            ? Palette.Brush(color) : GameColors.ChuniRatingBrush(DisplayRating))
        : GameColors.FlatBrush;

    public string RankText => Rank is int r ? $"#{r:00}" : string.Empty;
    public Visibility RankVisibility => Rank.HasValue ? Visibility.Visible : Visibility.Collapsed;
    public SolidColorBrush RankBackground { get; }
    public SolidColorBrush RankForeground { get; }

}
