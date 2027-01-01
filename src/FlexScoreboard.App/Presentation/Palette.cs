using FlexScoreboard.Core.Models;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace FlexScoreboard.Presentation;

/// <summary>Small, fixed accent palette for badges and rating highlights.</summary>
public static class Palette
{
    private static readonly Dictionary<string, SolidColorBrush> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static SolidColorBrush Brush(string hex)
    {
        if (Cache.TryGetValue(hex, out var existing))
        {
            return existing;
        }

        var value = hex.TrimStart('#');
        var alpha = value.Length == 8 ? Convert.ToByte(value[..2], 16) : (byte)255;
        var offset = value.Length == 8 ? 2 : 0;
        var color = Color.FromArgb(
            alpha,
            Convert.ToByte(value.Substring(offset, 2), 16),
            Convert.ToByte(value.Substring(offset + 2, 2), 16),
            Convert.ToByte(value.Substring(offset + 4, 2), 16));
        var brush = new SolidColorBrush(color);
        Cache[hex] = brush;
        return brush;
    }

    public static SolidColorBrush Accent => Brush("#FFFF8A4C");
    public static SolidColorBrush AccentSoft => Brush("#2EFF8A4C");
    public static SolidColorBrush Cyan => Brush("#FF6BD5E8");
    public static SolidColorBrush CyanSoft => Brush("#246BD5E8");
    public static SolidColorBrush Gold => Brush("#FFFFD166");
    public static SolidColorBrush GoldDeep => Brush("#FFF2B84B");
    public static SolidColorBrush Green => Brush("#FF53D5A2");
    public static SolidColorBrush GreenSoft => Brush("#2453D5A2");
    public static SolidColorBrush Teal => Brush("#FF19B8A5");
    public static SolidColorBrush Blue => Brush("#FF3D8BFF");
    public static SolidColorBrush Red => Brush("#FFE45C67");
    public static SolidColorBrush Purple => Brush("#FF925CFF");
    public static SolidColorBrush Magenta => Brush("#FFD044A4");
    public static SolidColorBrush InkOnGold => Brush("#FF241B08");
    public static SolidColorBrush White => Brush("#FFFFFFFF");

    public static SolidColorBrush DifficultyBrush(ChartDifficulty difficulty) => difficulty switch
    {
        ChartDifficulty.Basic => Brush("#FF2F9D70"),
        ChartDifficulty.Advanced => Brush("#FFD9772E"),
        ChartDifficulty.Expert => Brush("#FFD9525B"),
        ChartDifficulty.Master => Brush("#FF8657EE"),
        ChartDifficulty.ReMaster => Brush("#FFC13CA0"),
        _ => Brush("#FF64748B"),
    };

    /// <summary>Re:MASTER is a white chip with purple text. Other difficulties keep white text.</summary>
    public static (SolidColorBrush Background, SolidColorBrush Foreground) DifficultyColors(ChartDifficulty difficulty)
        => difficulty == ChartDifficulty.ReMaster
            ? (White, Brush("#FF7A3FF2"))
            : (DifficultyBrush(difficulty), White);

    public static SolidColorBrush TypeBrush(ChartType type) => type == ChartType.Dx
        ? Brush("#FF146A88")
        : Brush("#FF4B5565");

    public static (SolidColorBrush Background, SolidColorBrush Foreground) FcColors(FcType fc) => fc switch
    {
        FcType.ApPlus => (Brush("#FFFFD166"), InkOnGold),
        FcType.Ap => (Brush("#FFF0B64B"), InkOnGold),
        FcType.FcPlus => (Teal, White),
        FcType.Fc => (Blue, White),
        _ => (Brush("#00FFFFFF"), White),
    };

    public static (SolidColorBrush Background, SolidColorBrush Foreground) RankColors(int? rank)
    {
        return rank switch
        {
            1 => (Brush("#FFFFD166"), InkOnGold),
            2 => (Brush("#FFC3CEDD"), Brush("#FF1A2230")),
            3 => (Brush("#FFD5986B"), Brush("#FF2A170B")),
            _ => (Brush("#1AFFFFFF"), Brush("#FFF5F7FB")),
        };
    }

    /// <summary>Maimai achievement text colour follows the in-game rank (SSS = gold, SSS+ = bright gold, …).</summary>
    public static Microsoft.UI.Xaml.Media.Brush AchievementBrush(ChartScore score) =>
        score.MetricsAvailable
            ? GameColors.MaimaiRankBrush(score.Achievements)
            : Brush("#FF8A94A6");
}
