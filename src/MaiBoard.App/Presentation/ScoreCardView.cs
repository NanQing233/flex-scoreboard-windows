using MaiBoard.Core.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace MaiBoard.Presentation;

/// <summary>UI projection of a cached chart score used by every list template.</summary>
public sealed class ScoreCardView
{
    private static readonly Dictionary<string, BitmapImage> CoverCache = new(StringComparer.Ordinal);

    public ScoreCardView(ChartScore model, int? rank = null, DateTimeOffset? playedAt = null)
    {
        Model = model;
        Rank = rank;
        PlayedAt = playedAt;

        var fcColors = Palette.FcColors(model.Fc);
        FcBackground = fcColors.Background;
        FcForeground = fcColors.Foreground;

        var rankColors = Palette.RankColors(rank);
        RankBackground = rankColors.Background;
        RankForeground = rankColors.Foreground;
    }

    public ChartScore Model { get; }
    public int? Rank { get; }
    public DateTimeOffset? PlayedAt { get; }

    public ImageSource Cover => LoadCover(
        Model.CoverUrl ?? $"ms-appx:///Assets/Covers/cover_{Model.SongId}.png");
    public string CoverAlt => Model.CoverUrl is null ? $"{Model.Title} 占位曲绘" : $"{Model.Title} 曲绘";
    public string Title => Model.Title;
    public string Artist => Model.Artist;
    public string TypeLabel => Model.Type.ToDisplayName();
    public SolidColorBrush TypeBackground => Palette.TypeBrush(Model.Type);
    public Visibility TypeVisibility => Visibility.Visible;
    public string DifficultyLabel => Model.Difficulty.ToShortCode();
    public SolidColorBrush DifficultyBackground => Palette.DifficultyColors(Model.Difficulty).Background;
    public SolidColorBrush DifficultyForeground => Palette.DifficultyColors(Model.Difficulty).Foreground;
    public string LevelText => $"Lv.{Model.Level}";
    public string ConstantText => Model.Constant > 0 ? $"定数 {Model.Constant:0.0}" : "定数 —";
    public Visibility ConstantVisibility => Model.Constant > 0 ? Visibility.Visible : Visibility.Collapsed;
    public string ChartLine => $"{DifficultyLabel}  {LevelText}  ·  {ConstantText}";
    public string AchievementText => Model.MetricsAvailable ? $"{Model.Achievements:0.0000}%" : "未缓存";
    public Brush AchievementForeground => Model.MetricsAvailable
        ? Palette.AchievementBrush(Model)
        : Palette.Brush("#FF8A94A6");
    public string RateText => Model.MetricsAvailable ? Model.Rate : string.Empty;
    public string DxRatingText => Model.MetricsAvailable ? $"+{Model.DxRating}" : "—";
    public string DxRatingCaption => Model.MetricsAvailable ? "DX RATING" : "明细未缓存";
    public string FcText => Model.Fc.ToBadgeText();
    public Visibility FcVisibility => Model.Fc == FcType.None ? Visibility.Collapsed : Visibility.Visible;
    public SolidColorBrush FcBackground { get; }
    public SolidColorBrush FcForeground { get; }
    public string FsText => Model.Fs.ToBadgeText();
    public Visibility FsVisibility => Model.Fs == FsType.None ? Visibility.Collapsed : Visibility.Visible;
    public Brush FsBackground => GameColors.CyanSoftBrush;
    public Brush FsForeground => GameColors.CyanBrush;
    public string DxScoreLine => Model.MetricsAvailable ? $"DX SCORE {Model.DxScore:N0} · {Model.DxStar}★" : "DX SCORE 未缓存";

    // Rating pill colours: theme-aware accent so both games can share the same card template.
    public Brush RatingBackground => PageUi.ThemeBrush("AppAccentSoftBrush", "#2EFF8A4C");
    public Brush RatingForeground => PageUi.ThemeBrush("AppAccentTextBrush", "#FFFFA16D");

    public string RankText => Rank is int r ? $"#{r:00}" : string.Empty;
    public Visibility RankVisibility => Rank.HasValue ? Visibility.Visible : Visibility.Collapsed;
    public SolidColorBrush RankBackground { get; }
    public SolidColorBrush RankForeground { get; }

    public string PlayedAtText => PlayedAt is DateTimeOffset t
        ? (t.Year < 2000 ? "时间未知" : t.ToLocalTime().ToString("MM-dd  HH:mm"))
        : string.Empty;
    public Visibility PlayedAtVisibility => PlayedAt.HasValue ? Visibility.Visible : Visibility.Collapsed;
    public string CompactMetaText => $"{TypeLabel} · {DifficultyLabel} {LevelText}   {PlayedAtText}";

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
