using MaiBoard.Core.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using System.Globalization;

namespace MaiBoard.Presentation;

/// <summary>
/// UI projection of a CHUNITHM chart score. It exposes exactly the same binding property names as
/// <see cref="ScoreCardView"/> so both games can share the BestScoreCardTemplate card layout.
/// </summary>
public sealed class ChuniScoreCardView
{
    private static readonly Dictionary<string, BitmapImage> CoverCache = new(StringComparer.Ordinal);

    public ChuniScoreCardView(ChuniChartScore model, int? rank = null)
    {
        Model = model;
        Rank = rank;

        var rankColors = Palette.RankColors(rank);
        RankBackground = rankColors.Background;
        RankForeground = rankColors.Foreground;
    }

    public ChuniChartScore Model { get; }
    public int? Rank { get; }

    public ImageSource Cover => LoadCover(
        string.IsNullOrWhiteSpace(Model.CoverUrl) ? PageUi.ChuniPlaceholder : Model.CoverUrl!);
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
        ? GameColors.ChuniRankBrush(Model.Score)
        : GameColors.FlatBrush;
    public string RateText => Model.MetricsAvailable ? ChuniUi.RankLabel(Model.Rank) : string.Empty;

    // Main value is the score, and the pill carries the Rating (no DX RATING in CHUNITHM).
    public string DxRatingText => ChuniUi.RatingText(Model);
    public string DxRatingCaption => "RATING";

    public Brush RatingBackground => Model.MetricsAvailable
        ? GameColors.ChuniRatingSoftBrush(Model.Rating)
        : GameColors.FlatSoftBrush;
    public Brush RatingForeground => Model.MetricsAvailable
        ? GameColors.ChuniRatingBrush(Model.Rating)
        : GameColors.FlatBrush;

    public string RankText => Rank is int r ? $"#{r:00}" : string.Empty;
    public Visibility RankVisibility => Rank.HasValue ? Visibility.Visible : Visibility.Collapsed;
    public SolidColorBrush RankBackground { get; }
    public SolidColorBrush RankForeground { get; }

    private static ImageSource LoadCover(string uri)
    {
        if (!CoverCache.TryGetValue(uri, out var image))
        {
            image = new BitmapImage(new Uri(uri)) { DecodePixelWidth = 160 };
            CoverCache[uri] = image;
        }

        return image;
    }
}
