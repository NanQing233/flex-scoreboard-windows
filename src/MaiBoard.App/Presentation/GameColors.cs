using System.Globalization;
using MaiBoard.Controls;
using MaiBoard.Core.Models;
using MaiBoard.Services;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Foundation;
using Windows.UI;
using FontWeight = Windows.UI.Text.FontWeight;

namespace MaiBoard.Presentation;

/// <summary>
/// Shared rating / trophy palette for both games. Every accessor returns a WinUI Brush
/// (solid or gradient) and never depends on XAML resources or backend state.
/// Brushes are cached per UI thread, so call these from the UI thread only.
/// </summary>
public static class GameColors
{
    private static readonly Dictionary<string, SolidColorBrush> SolidCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, LinearGradientBrush> GradientCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object Gate = new();

    // ---------------------------------------------------------------- palette

    public static Brush NeutralTextBrush => Solid("#F2F4F8");
    public static Brush FlatBrush => Solid("#9AA6B8");
    public static Brush PositiveBrush => Solid("#53D58A");
    public static Brush NegativeBrush => Solid("#FF6B6B");
    public static Brush AccentBrush => ThemeService.AccentBrush;
    public static Brush AccentSoftBrush => ThemeService.AccentSoftBrush;
    public static Brush CyanBrush => Solid("#6BD5E8");
    public static Brush CyanSoftBrush => Solid("#246BD5E8");
    public static Brush GoldBrush => Solid("#FFD166");
    public static Brush GoldDeepBrush => Solid("#FFC94A");
    public static Brush ApPlusWhiteGoldBrush => Solid("#FFF6D5");
    public static Brush ApPlusGradientBrush => Gradient("ap-plus-text-gradient", new Point(0, 0), new Point(1, 1), "#FFFDF0", "#FFE680", "#FFC94A");
    public static Brush YellowDeepBrush => Solid("#E6C200");
    public static Brush FcGreenBrush => Solid("#53D58A");
    public static Brush FcPlusGreenBrush => Solid("#A8F0C0");
    public static Brush FcPlusGradientBrush => Gradient("fc-plus-text-gradient", new Point(0, 0), new Point(1, 1), "#F2FFF8", "#A8F0C0", "#53D58A");

    /// <summary>Achievement counts of zero stay in the default text colour.</summary>
    public static Brush CountAccent(int count, Brush accent) => count > 0 ? accent : PageUi.Primary;
    public static Brush GoldSoftBrush => Solid("#26FFC94A");
    public static Brush PurpleBrush => Solid("#B78CFF");
    public static Brush PurpleSoftBrush => Solid("#26B78CFF");
    public static Brush OrangeBrush => Solid("#FF9D4D");
    public static Brush BlueBrush => Solid("#4AA8FF");
    public static Brush PositiveSoftBrush => Solid("#2653D58A");
    public static Brush NegativeSoftBrush => Solid("#26FF6B6B");
    public static Brush FlatSoftBrush => Solid("#1F9AA6B8");
    public static Brush WhiteBrush => Solid("#FFFFFF");
    public static Brush InkOnGoldBrush => Solid("#241B08");

    /// <summary>Creates (or returns) a solid brush from a "#RRGGBB" or "#AARRGGBB" literal.</summary>
    public static SolidColorBrush Solid(string hex)
    {
        lock (Gate)
        {
            if (SolidCache.TryGetValue(hex, out var cached))
            {
                return cached;
            }

            var brush = new SolidColorBrush(ParseColor(hex));
            SolidCache[hex] = brush;
            return brush;
        }
    }

    /// <summary>Classic five-stop rainbow (#FF8A8A,#FFD36E,#8FE388,#7DD3FC,#C4A1FF).</summary>
    public static Brush RainbowBrush => Gradient("rainbow", "#FF8A8A", "#FFD36E", "#8FE388", "#7DD3FC", "#C4A1FF");

    /// <summary>Brighter "extreme" rainbow used for 16000+ / 16.00+ ratings.</summary>
    public static Brush ExtremeRainbowBrush => Gradient(
        "extreme-rainbow",
        "#FFFF8F8F",
        "#FFFFF08A",
        "#9CFF9C",
        "#7FE8FF",
        "#B9A7FF",
        "#FF9CE8");

    /// <summary>Gold-to-pink gradient used by CHUNITHM's "Image" trophy colour.</summary>
    public static Brush GoldPinkBrush => Gradient("gold-pink", "#FFC94A", "#FF9D7A", "#FF86B8");

    // Each game has its own rating palette. The numeric tiers and the colours are intentionally
    // defined separately below; do not route one game through the other's mapping.
    private static Brush MaimaiRainbowBrush => Gradient("maimai-rainbow", "#FF5C93", "#FFC24A", "#56E08A", "#45C8FF", "#B38CFF");
    private static Brush MaimaiKiwamiBrush => Gradient("maimai-kiwami", "#FF3F8E", "#FFE24A", "#62F5A0", "#43D8FF", "#C08CFF", "#FF6BD9");
    private static Brush ChuniRainbowBrush => Gradient("chuni-rainbow", "#FF78B4", "#FFE56E", "#74F0B0", "#66D8FF", "#C29CFF");
    private static Brush MaimaiGoldTrophyBrush => Gradient("maimai-trophy-gold", "#FFF0A8", "#FFD24A", "#E9A52E");
    private static Brush MaimaiSilverTrophyBrush => Gradient("maimai-trophy-silver", "#FFFFFF", "#EEF5FF", "#9FB3CF", "#E2EDFC", "#6F84A3");
    private static Brush ChuniGoldTrophyBrush => Gradient("chuni-trophy-gold", "#FFF5B8", "#FFD23F", "#F0A92A");
    private static Brush ChuniSilverTrophyBrush => Gradient("chuni-trophy-silver", "#FFFFFF", "#EDF4FF", "#A7BBD7", "#E4EEFB", "#758AA8");
    private static Brush ChuniPlatinaTrophyBrush => Gradient("chuni-trophy-platina", "#F4FFFF", "#B8F1FF", "#86D8EC");
    private static Brush ChuniSpecialTrophyBrush => Gradient("chuni-trophy-special", "#FF8A6B", "#FFD866", "#8CF5C0", "#7DDBFF", "#D59BFF");

    // ------------------------------------------------------- maimai rating

    /// <summary>Band key for a maimai DX Rating value (also handy for tests / diagnostics).</summary>
    public static string MaimaiRatingBand(int rating) => rating switch
    {
        < 1000 => "neutral",
        < 2000 => "blue",
        < 4000 => "green",
        < 7000 => "yellow",
        < 10000 => "red",
        < 12000 => "purple",
        < 13000 => "copper",
        < 14000 => "silver",
        < 14500 => "gold",
        < 15000 => "platinum",
        < 16000 => "rainbow",
        _ => "extreme-rainbow",
    };

    public static Brush MaimaiRatingBrush(int rating) => MaimaiRatingBand(rating) switch
    {
        "blue" => Solid("#38A8FF"),
        "green" => Solid("#42D66B"),
        "yellow" => Solid("#FFD426"),
        "red" => Solid("#FF5C5C"),
        "purple" => Solid("#B46CFF"),
        "copper" => Solid("#C88652"),
        "silver" => Solid("#C9D2DE"),
        "gold" => Solid("#FFC53D"),
        "platinum" => Solid("#8FE8FF"),
        "rainbow" => MaimaiRainbowBrush,
        "extreme-rainbow" => MaimaiKiwamiBrush,
        _ => Solid("#F4F6F8"),
    };

    /// <summary>Maps a maimai trophy colour name (Normal/Bronze/Silver/Gold/Rainbow) to a brush.</summary>
    public static Brush MaimaiTrophyBrush(string? color) => (color ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "normal" => Solid("#B6C0CE"),
        "bronze" => Solid("#C88652"),
        "silver" => MaimaiSilverTrophyBrush,
        "gold" => MaimaiGoldTrophyBrush,
        "rainbow" => MaimaiRainbowBrush,
        _ => Solid("#D9E0EA"),
    };

    // ------------------------------------------------------ chunithm rating

    /// <summary>Band key for a CHUNITHM Rating value (also handy for tests / diagnostics).</summary>
    public static string ChuniRatingBand(double rating)
    {
        if (double.IsNaN(rating))
        {
            return "neutral";
        }

        return rating switch
        {
            < 4d => "green",
            < 7d => "orange",
            < 10d => "red",
            < 12d => "purple",
            < 13.25d => "copper",
            < 14.50d => "silver",
            < 15.25d => "gold",
            < 16d => "platinum",
            _ => "rainbow",
        };
    }

    public static Brush ChuniRatingBrush(double rating) => ChuniRatingBand(rating) switch
    {
        "green" => Solid("#4FD868"),
        "orange" => Solid("#FF9F43"),
        "red" => Solid("#FF5964"),
        "purple" => Solid("#B388FF"),
        "copper" => Solid("#D08A5A"),
        "silver" => Solid("#D7DEE8"),
        "gold" => Solid("#FFD23F"),
        "platinum" => Solid("#FFF0A8"),
        "rainbow" => ChuniRainbowBrush,
        _ => Solid("#D7DEE8"),
    };

    /// <summary>Soft (≈15% alpha) version of the CHUNITHM Rating band colour, used as a pill background.</summary>
    public static Brush ChuniRatingSoftBrush(double rating) => ChuniRatingBand(rating) switch
    {
        "green" => Solid("#264FD868"),
        "orange" => Solid("#26FF9F43"),
        "red" => Solid("#26FF5964"),
        "purple" => Solid("#26B388FF"),
        "copper" => Solid("#26D08A5A"),
        "silver" => Solid("#26D7DEE8"),
        "gold" => Solid("#26FFD23F"),
        "platinum" => Solid("#26FFF0A8"),
        "rainbow" => Solid("#26FF78B4"),
        _ => Solid("#26D7DEE8"),
    };

    /// <summary>Maps a CHUNITHM trophy colour name (Normal/Copper/Silver/Gold/Ultima/Platina/Rainbow/Image).</summary>
    public static Brush ChuniTrophyBrush(string? color) => (color ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "normal" => Solid("#BBC5D2"),
        "bronze" or "copper" => Solid("#D08A5A"),
        "silver" => ChuniSilverTrophyBrush,
        "gold" => ChuniGoldTrophyBrush,
        "ultima" => Solid("#D17CFF"),
        "platina" or "platinum" => ChuniPlatinaTrophyBrush,
        "rainbow" => ChuniRainbowBrush,
        "special" => ChuniSpecialTrophyBrush,
        "image" => GoldPinkBrush,
        _ => Solid("#E8EDF5"),
    };

    // ------------------------------------------ in-game score rank colours

    /// <summary>maimai DX achievement rank (in-game grades, e.g. 100.0000% = SSS gold).</summary>
    public static string MaimaiRank(double achievements) => achievements switch
    {
        >= 100.5d => "SSS+",
        >= 100.0d => "SSS",
        >= 99.5d => "SS+",
        >= 99.0d => "SS",
        >= 98.0d => "S+",
        >= 97.0d => "S",
        >= 94.0d => "AAA",
        >= 90.0d => "AA",
        >= 80.0d => "A",
        >= 75.0d => "BBB",
        >= 70.0d => "BB",
        >= 60.0d => "B",
        >= 50.0d => "C",
        _ => "D",
    };

    /// <summary>Colour of the maimai in-game achievement grade (not the DX Rating band).</summary>
    public static Brush MaimaiRankBrush(double achievements)
    {
        if (double.IsNaN(achievements)) return Solid("#9AA6B8");
        return MaimaiRank(achievements) switch
        {
            "SSS+" => Gradient("maimai-rank-sssp", "#FFF3A6", "#FFE95C", "#FF9E4A", "#FF8FD0", "#9ADFFF"),
            "SSS" => Gradient("maimai-rank-sss", "#FFD700", "#FFE45C", "#FFF176"),
            "SS+" or "SS" or "S+" or "S" => Solid("#FFE066"),
            "AAA" or "AA" or "A" => Solid("#FFA0B8"),
            "BBB" or "BB" or "B" => Solid("#9AD4FF"),
            "C" => Solid("#B3E5FF"),
            _ => Solid("#9AA3B2"),
        };
    }

    /// <summary>CHUNITHM score rank thresholds (NEW~): SSS+ 1,009,000 … D &lt; 500,000.</summary>
    public static string ChuniRank(long score) => score switch
    {
        >= 1_009_000L => "SSS+",
        >= 1_007_500L => "SSS",
        >= 1_005_000L => "SS+",
        >= 1_000_000L => "SS",
        >= 990_000L => "S+",
        >= 975_000L => "S",
        >= 950_000L => "AAA",
        >= 925_000L => "AA",
        >= 900_000L => "A",
        >= 800_000L => "BBB",
        >= 700_000L => "BB",
        >= 600_000L => "B",
        >= 500_000L => "C",
        _ => "D",
    };

    /// <summary>Colour of the CHUNITHM in-game score grade (not the player Rating band).</summary>
    public static Brush ChuniRankBrush(long score) => ChuniRank(score) switch
    {
        "SSS+" => Gradient("chuni-rank-sssp", "#FFF3A6", "#FFE95C", "#FF9E4A", "#FF8FD0", "#9ADFFF"),
        "SSS" => Gradient("chuni-rank-sss", "#FFD700", "#FFE45C", "#FFF176"),
        "SS+" or "SS" or "S+" or "S" => Solid("#FFE066"),
        "AAA" or "AA" or "A" => Solid("#FFA0B8"),
        "BBB" or "BB" or "B" => Solid("#9AD4FF"),
        "C" => Solid("#B3E5FF"),
        _ => Solid("#9AA3B2"),
    };

    // ------------------------------------------ game specific badge accents

    /// <summary>CHUNITHM difficulty colours (0 Basic … 5 World's End); white text is readable on all of them.</summary>
    public static Brush ChuniDifficultyBrush(int difficultyIndex) => difficultyIndex switch
    {
        0 => Solid("#2F9D70"),
        1 => Solid("#D9772E"),
        2 => Solid("#D9525B"),
        3 => Solid("#8657EE"),
        4 => Solid("#3A3F52"),
        5 => Solid("#D9A441"),
        _ => Solid("#64748B"),
    };

    /// <summary>Ultima is black with white text. Other difficulties keep a coloured chip and white text.</summary>
    public static (Brush Background, Brush Foreground) ChuniDifficultyColors(int difficultyIndex)
        => difficultyIndex == 4
            ? (Solid("#FF000000"), WhiteBrush)
            : (ChuniDifficultyBrush(difficultyIndex), WhiteBrush);

    public static Brush ChuniFullComboBrush(string? fullCombo) => (fullCombo ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "alljusticecritical" or "ajc" => Solid("#FFD166"),
        "alljustice" or "aj" => Solid("#FF9D4D"),
        "fullcombo" or "fc" => Solid("#4AA8FF"),
        _ => Solid("#64748B"),
    };

    public static Brush ChuniFullComboForeground(string? fullCombo) => (fullCombo ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "alljusticecritical" or "ajc" => Solid("#241B08"),
        "alljustice" or "aj" => Solid("#241B08"),
        "fullcombo" or "fc" => Solid("#FFFFFF"),
        _ => Solid("#FFFFFF"),
    };

    /// <summary>Warm colour ramp for the upload heatmap bars (low → high intensity).</summary>
    public static Brush HeatBrush(double fraction) => fraction switch
    {
        < 0.25 => Solid("#FF8A4C"),
        < 0.50 => Solid("#FFA95A"),
        < 0.75 => Solid("#FFC56B"),
        _ => Solid("#FFE08A"),
    };

    // ------------------------------------------------------------- internals

    private static LinearGradientBrush Gradient(string key, params string[] stops)
        => Gradient(key, new Point(0, 0), new Point(1, 0), stops);

    private static LinearGradientBrush Gradient(string key, Point start, Point end, params string[] stops)
    {
        lock (Gate)
        {
            if (GradientCache.TryGetValue(key, out var cached))
            {
                return cached;
            }

            var brush = new LinearGradientBrush
            {
                StartPoint = start,
                EndPoint = end,
            };
            for (var i = 0; i < stops.Length; i++)
            {
                brush.GradientStops.Add(new GradientStop
                {
                    Color = ParseColor(stops[i]),
                    Offset = stops.Length <= 1 ? 0 : (double)i / (stops.Length - 1),
                });
            }

            GradientCache[key] = brush;
            return brush;
        }
    }

    private static Color ParseColor(string hex)
    {
        var value = (hex ?? string.Empty).Trim().TrimStart('#');
        if (value.Length == 6)
        {
            return Color.FromArgb(
                0xFF,
                Convert.ToByte(value.Substring(0, 2), 16),
                Convert.ToByte(value.Substring(2, 2), 16),
                Convert.ToByte(value.Substring(4, 2), 16));
        }

        if (value.Length == 8)
        {
            return Color.FromArgb(
                Convert.ToByte(value.Substring(0, 2), 16),
                Convert.ToByte(value.Substring(2, 2), 16),
                Convert.ToByte(value.Substring(4, 2), 16),
                Convert.ToByte(value.Substring(6, 2), 16));
        }

        throw new FormatException($"Unsupported colour literal '{hex}'.");
    }
}

/// <summary>
/// Small UI construction helpers shared by the new pages. They live in this file because the
/// change is restricted to a fixed list of new files. Theme-aware brushes are looked up from
/// App.xaml with fixed dark-theme fallbacks so the pages also render in isolation.
/// </summary>
internal static class PageUi
{
    private static readonly Dictionary<string, BitmapImage> BitmapCache = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Style?> StyleCache = new(StringComparer.Ordinal);

    public const string ChuniPlaceholder = "ms-appx:///ProviderAssets/Widgets/Game_Chunithm.png";

    public static Style? Style(string key)
    {
        if (StyleCache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        Style? style = null;
        try
        {
            if (Application.Current?.Resources is { } resources && resources.TryGetValue(key, out var value))
            {
                style = value as Style;
            }
        }
        catch
        {
            // Resource lookup is best-effort; explicit fallbacks below keep pages renderable.
        }

        StyleCache[key] = style;
        return style;
    }

    public static Brush ThemeBrush(string key, string fallbackHex)
    {
        // Code-generated rows are not ThemeResource bindings, so resolve the palette from the
        // effective app theme rather than Application.Current.Resources (which follows the system theme).
        if (ThemeService.IsLight)
        {
            return GameColors.Solid(key switch
            {
                "AppSurfaceBrush" => "#E8FFFFFF",
                "AppStrokeBrush" => "#1A000000",
                "AppSubtleFillBrush" => "#0D000000",
                "AppTextPrimaryBrush" => "#FF171B24",
                "AppTextSecondaryBrush" => "#FF525D6E",
                "AppTextTertiaryBrush" => "#FF7C8798",
                "AppAccentTextBrush" => "#FFC85A1F",
                _ => fallbackHex,
            });
        }

        return GameColors.Solid(key switch
        {
            "AppSurfaceBrush" => "#D91C202B",
            "AppStrokeBrush" => "#22FFFFFF",
            "AppSubtleFillBrush" => "#14FFFFFF",
            "AppTextPrimaryBrush" => "#FFF7F9FC",
            "AppTextSecondaryBrush" => "#FFACB6C7",
            "AppTextTertiaryBrush" => "#FF7F8A9B",
            "AppAccentTextBrush" => "#FFFFA16D",
            _ => fallbackHex,
        });
    }

    public static Brush Surface => ThemeBrush("AppSurfaceBrush", "#D91C202B");
    public static Brush Stroke => ThemeBrush("AppStrokeBrush", "#22FFFFFF");
    public static Brush Subtle => ThemeBrush("AppSubtleFillBrush", "#14FFFFFF");
    public static Brush Primary => ThemeBrush("AppTextPrimaryBrush", "#FFF7F9FC");
    public static Brush Secondary => ThemeBrush("AppTextSecondaryBrush", "#FFACB6C7");
    public static Brush Tertiary => ThemeBrush("AppTextTertiaryBrush", "#FF7F8A9B");
    public static Brush AccentText => ThemeBrush("AppAccentTextBrush", "#FFFFA16D");

    public static string SourceShort(bool isSample) => isSample ? "本地示例数据" : "真实数据 · 本地后端";

    // ---------------------------------------------------------------- text

    public static TextBlock Text(
        string text,
        string styleKey = "AppBodyTextStyle",
        double? fontSize = null,
        FontWeight? fontWeight = null,
        Brush? foreground = null)
    {
        var block = new TextBlock { Text = text };
        var style = Style(styleKey);
        if (style is not null)
        {
            block.Style = style;
        }

        if (fontSize is double size)
        {
            block.FontSize = size;
        }

        if (fontWeight is FontWeight weight)
        {
            block.FontWeight = weight;
        }

        if (foreground is not null)
        {
            block.Foreground = foreground;
        }

        return block;
    }

    public static TextBlock Ellipsis(TextBlock block)
    {
        block.TextWrapping = TextWrapping.NoWrap;
        block.TextTrimming = TextTrimming.CharacterEllipsis;
        block.MaxLines = 1;
        return block;
    }

    public static TextBlock RowTitle(string text, double fontSize = 15) =>
        Ellipsis(Text(text, "AppBodyTextStyle", fontSize, FontWeights.SemiBold, Primary));

    public static TextBlock RowSubtitle(string text, double fontSize = 12) =>
        Ellipsis(Text(text, "AppSecondaryTextStyle", fontSize, foreground: Secondary));

    // ------------------------------------------------------------- surfaces

    public static Border Card(UIElement child, double padding = 20, double cornerRadius = 16)
    {
        var border = new Border
        {
            Style = Style("AppCardStyle"),
            Padding = new Thickness(padding),
            CornerRadius = new CornerRadius(cornerRadius),
            Child = child,
        };
        if (border.Style is null)
        {
            border.Background = Surface;
            border.BorderBrush = Stroke;
            border.BorderThickness = new Thickness(1);
        }

        return border;
    }

    public static Border Inset(UIElement child, double padding = 14, double cornerRadius = 12)
    {
        var border = new Border
        {
            Style = Style("AppInsetCardStyle"),
            Padding = new Thickness(padding),
            CornerRadius = new CornerRadius(cornerRadius),
            Child = child,
        };
        if (border.Style is null)
        {
            border.Background = Subtle;
        }

        return border;
    }

    public static Border ListRow(UIElement child, double padding = 14)
    {
        var border = Card(child, padding, 14);
        border.MinHeight = 78;
        return border;
    }

    public static Border Divider() => new() { Height = 1, Background = Stroke };

    public static Border MetricCard(string value, string label, Brush valueBrush, double valueSize = 24)
    {
        return MetricCard(new[] { (value, valueBrush) }, label, valueSize);
    }

    public static Border MetricCard(IReadOnlyList<(string Text, Brush Foreground)> valueRuns, string label, double valueSize = 24)
    {
        var stack = new StackPanel { Spacing = 2 };
        var valuePanel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 0 };
        foreach (var run in valueRuns)
        {
            valuePanel.Children.Add(new TextBlock
            {
                Text = run.Text,
                Foreground = run.Foreground,
                FontSize = valueSize,
                FontWeight = FontWeights.Bold,
                TextWrapping = TextWrapping.NoWrap,
            });
        }
        stack.Children.Add(valuePanel);
        stack.Children.Add(Text(label, "AppCaptionTextStyle"));
        return Card(stack, 16, 16);
    }

    // --------------------------------------------------------------- badges

    public static Border Badge(string text, Brush? background = null, Brush? foreground = null, double fontSize = 10)
    {
        var label = new TextBlock
        {
            Text = text,
            FontSize = fontSize,
            FontWeight = FontWeights.SemiBold,
            Foreground = foreground ?? Primary,
            VerticalAlignment = VerticalAlignment.Center,
        };
        return new Border
        {
            Style = Style("AppBadgeBorderStyle"),
            Background = background ?? Subtle,
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(7, 3, 7, 3),
            VerticalAlignment = VerticalAlignment.Center,
            Child = label,
        };
    }

    public static Border Chip(string text, Brush foreground, Brush? background = null, double fontSize = 11)
    {
        return new Border
        {
            Background = background ?? Subtle,
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(9, 4, 9, 4),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = text,
                FontSize = fontSize,
                FontWeight = FontWeights.SemiBold,
                Foreground = foreground,
                TextWrapping = TextWrapping.NoWrap,
            },
        };
    }

    // ---------------------------------------------------------------- media

    /// <summary>Rounded cover box with a fallback when the primary URL is empty or fails to load.</summary>
    public static Border Cover(
        string? url,
        double size,
        string fallbackUrl,
        double cornerRadius = 12,
        int decodeWidth = 160,
        string? alt = null)
    {
        var image = new Image { Width = size, Height = size, Stretch = Stretch.UniformToFill };
        var primary = string.IsNullOrWhiteSpace(url) ? fallbackUrl : url.Trim();
        var bitmap = LoadBitmap(primary, decodeWidth);
        if (bitmap is null && !string.Equals(primary, fallbackUrl, StringComparison.Ordinal))
        {
            // Malformed URL: show the fallback immediately instead of an empty box.
            primary = fallbackUrl;
            bitmap = LoadBitmap(primary, decodeWidth);
        }

        if (bitmap is not null)
        {
            image.Source = bitmap;
        }

        if (!string.Equals(primary, fallbackUrl, StringComparison.Ordinal))
        {
            var swapped = false;
            image.ImageFailed += (_, _) =>
            {
                if (swapped)
                {
                    return;
                }

                swapped = true;
                var fallback = LoadBitmap(fallbackUrl, decodeWidth);
                if (fallback is not null)
                {
                    image.Source = fallback;
                }
            };
        }

        if (!string.IsNullOrWhiteSpace(alt))
        {
            AutomationProperties.SetName(image, alt);
        }

        return new Border
        {
            Width = size,
            Height = size,
            CornerRadius = new CornerRadius(cornerRadius),
            Background = Subtle,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = image,
        };
    }

    private static BitmapImage? LoadBitmap(string url, int decodeWidth)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        var key = decodeWidth + "|" + url;
        if (BitmapCache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return null;
        }

        try
        {
            var bitmap = new BitmapImage(uri) { DecodePixelWidth = decodeWidth };
            BitmapCache[key] = bitmap;
            return bitmap;
        }
        catch
        {
            return null;
        }
    }

    // ------------------------------------------------------- shared blocks

    /// <summary>Info icon + wrapped caption text (uses a Grid so the caption really wraps).</summary>
    public static Grid Footer(string text)
    {
        var grid = new Grid { ColumnSpacing = 8, Margin = new Thickness(2, 2, 0, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var icon = new FontIcon
        {
            Glyph = "\uE946",
            FontSize = 13,
            Foreground = Tertiary,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 2, 0, 0),
        };
        var label = Text(text, "AppCaptionTextStyle");
        label.TextWrapping = TextWrapping.Wrap;
        Grid.SetColumn(label, 1);

        grid.Children.Add(icon);
        grid.Children.Add(label);
        return grid;
    }

    public static Border EmptyState(string title, string hint)
    {
        var stack = new StackPanel
        {
            Spacing = 6,
            HorizontalAlignment = HorizontalAlignment.Center,
            MaxWidth = 580,
        };

        var titleBlock = Text(title, "AppSectionTitleStyle", 16, FontWeights.SemiBold);
        titleBlock.TextAlignment = TextAlignment.Center;
        titleBlock.HorizontalAlignment = HorizontalAlignment.Center;
        stack.Children.Add(titleBlock);

        var hintBlock = Text(hint, "AppSecondaryTextStyle");
        hintBlock.TextWrapping = TextWrapping.Wrap;
        hintBlock.TextAlignment = TextAlignment.Center;
        hintBlock.HorizontalAlignment = HorizontalAlignment.Center;
        stack.Children.Add(hintBlock);

        return Card(stack, 28, 16);
    }

    /// <summary>Proportional bar: fill occupies fraction of the track (clamped to 0…1).</summary>
    public static Border Bar(double fraction, Brush fill, double height = 8)
    {
        if (double.IsNaN(fraction) || double.IsInfinity(fraction))
        {
            fraction = 0;
        }

        fraction = Math.Clamp(fraction, 0, 1);
        var track = new Grid { Height = height };
        track.ColumnDefinitions.Add(new ColumnDefinition
        {
            Width = new GridLength(Math.Max(fraction, 0.0001), GridUnitType.Star),
        });
        track.ColumnDefinitions.Add(new ColumnDefinition
        {
            Width = new GridLength(Math.Max(1 - fraction, 0.0001), GridUnitType.Star),
        });

        var fillBorder = new Border
        {
            Background = fill,
            CornerRadius = new CornerRadius(height / 2),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        track.Children.Add(fillBorder);

        return new Border
        {
            Height = height,
            CornerRadius = new CornerRadius(height / 2),
            Background = Subtle,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Child = track,
        };
    }
}

/// <summary>CHUNITHM formatting + score-row helpers shared by the new pages.</summary>
internal static class ChuniUi
{
    public static string DifficultyName(ChuniChartScore chart)
        => OfficialText.ChuniDifficulty(chart.DifficultyName, chart.DifficultyIndex);

    public static string FullComboLabel(string? fullCombo) => OfficialText.ChuniCombo(fullCombo);

    public static string FullChainLabel(string? fullChain) => OfficialText.ChuniChain(fullChain);

    public static string RankLabel(string? rank) => (rank ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "" => string.Empty,
        "sssp" => "SSS+",
        "sss" => "SSS",
        "ssp" => "SS+",
        "ss" => "SS",
        "sp" => "S+",
        "s" => "S",
        "aaa" => "AAA",
        "aa" => "AA",
        "a" => "A",
        "bbb" => "BBB",
        "bb" => "BB",
        "b" => "B",
        "c" => "C",
        "d" => "D",
        var other => other.ToUpperInvariant(),
    };

    public static string ScoreText(ChuniChartScore chart) =>
        chart.MetricsAvailable ? chart.Score.ToString("N0", CultureInfo.InvariantCulture) : "—";

    public static string RatingText(ChuniChartScore chart) =>
        chart.MetricsAvailable ? chart.Rating.ToString("0.00", CultureInfo.InvariantCulture) : "—";

    public static string ConstantText(ChuniChartScore chart) =>
        chart.Constant > 0 ? $"定数 {chart.Constant.ToString("0.0", CultureInfo.InvariantCulture)}" : "定数 —";

    public static string LevelText(ChuniChartScore chart) =>
        string.IsNullOrWhiteSpace(chart.Level) ? "Lv.—" : $"Lv.{chart.Level.Trim()}";

    public static string TimeText(DateTimeOffset playedAt)
    {
        if (playedAt.Year < 2000)
        {
            return "时间未知";
        }

        return playedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
    }

    /// <summary>Compact timestamp for tight preview rows: omits the year for the current year.</summary>
    public static string ShortTimeText(DateTimeOffset playedAt)
    {
        if (playedAt.Year < 2000)
        {
            return "时间未知";
        }

        var local = playedAt.ToLocalTime();
        return local.Year == DateTimeOffset.Now.Year
            ? local.ToString("MM-dd HH:mm", CultureInfo.InvariantCulture)
            : local.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    /// <summary>Average and maximum of the chart ratings in a list (zero / empty list → 0, 0).</summary>
    public static (double Average, double Max) RatingStats(IReadOnlyList<ChuniChartScore>? charts)
    {
        if (charts is null || charts.Count == 0)
        {
            return (0, 0);
        }

        var sum = 0d;
        var max = 0d;
        foreach (var chart in charts)
        {
            var rating = chart.Rating;
            if (double.IsNaN(rating) || double.IsInfinity(rating) || rating < 0)
            {
                rating = 0;
            }

            sum += rating;
            if (rating > max)
            {
                max = rating;
            }
        }

        return (sum / charts.Count, max);
    }

    /// <summary>
    /// Standard CHUNITHM score row: optional rank badge, optional time column, cover, title/meta badges,
    /// score and Rating (coloured through GameColors).
    /// </summary>
    public static Border BuildScoreRow(ChuniChartScore chart, int? rank = null, DateTimeOffset? playedAt = null)
    {
        var grid = new Grid { ColumnSpacing = 12 };
        var column = 0;

        if (rank is int rankNumber)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var colors = Palette.RankColors(rankNumber <= 3 ? rankNumber : null);
            var rankBadge = new Border
            {
                Width = 34,
                Height = 34,
                CornerRadius = new CornerRadius(10),
                Background = colors.Background,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 4, 0, 0),
                Child = new TextBlock
                {
                    Text = $"#{rankNumber:00}",
                    FontSize = 11,
                    FontWeight = FontWeights.Bold,
                    Foreground = colors.Foreground,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            };
            Grid.SetColumn(rankBadge, column++);
            grid.Children.Add(rankBadge);
        }

        if (playedAt is DateTimeOffset played)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var timeStack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Spacing = 1,
                Width = 86,
            };

            if (played.Year < 2000)
            {
                timeStack.Children.Add(PageUi.Text("时间未知", "AppSecondaryTextStyle", 12));
            }
            else
            {
                var local = played.ToLocalTime();
                timeStack.Children.Add(PageUi.Ellipsis(PageUi.Text(
                    local.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    "AppBodyTextStyle",
                    12,
                    FontWeights.SemiBold,
                    PageUi.Primary)));
                timeStack.Children.Add(PageUi.Ellipsis(PageUi.Text(
                    local.ToString("HH:mm", CultureInfo.InvariantCulture),
                    "AppCaptionTextStyle",
                    11)));
            }

            Grid.SetColumn(timeStack, column++);
            grid.Children.Add(timeStack);
        }

        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var cover = PageUi.Cover(chart.CoverUrl, 64, PageUi.ChuniPlaceholder, 12, 160, $"{chart.Title} 曲绘");
        Grid.SetColumn(cover, column++);
        grid.Children.Add(cover);

        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var middle = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 3 };
        middle.Children.Add(PageUi.RowTitle(string.IsNullOrWhiteSpace(chart.Title) ? "未知曲目" : chart.Title, 15));
        if (!string.IsNullOrWhiteSpace(chart.Artist))
        {
            middle.Children.Add(PageUi.RowSubtitle(chart.Artist, 12));
        }

        var badges = new BadgeWrapPanel { Margin = new Thickness(0, 2, 0, 0) };
        var difficulty = GameColors.ChuniDifficultyColors(chart.DifficultyIndex);
        badges.Children.Add(PageUi.Badge(
            DifficultyName(chart),
            difficulty.Background,
            difficulty.Foreground,
            10));
        badges.Children.Add(PageUi.Badge(LevelText(chart), PageUi.Subtle, PageUi.Primary, 10));
        badges.Children.Add(PageUi.Badge(ConstantText(chart), PageUi.Subtle, PageUi.Primary, 10));

        var fcLabel = FullComboLabel(chart.FullCombo);
        if (fcLabel.Length > 0)
        {
            badges.Children.Add(PageUi.Badge(
                fcLabel,
                GameColors.ChuniFullComboBrush(chart.FullCombo),
                GameColors.ChuniFullComboForeground(chart.FullCombo),
                10));
        }

        var chainLabel = FullChainLabel(chart.FullChain);
        if (chainLabel.Length > 0)
        {
            badges.Children.Add(PageUi.Badge(chainLabel, GameColors.CyanSoftBrush, GameColors.CyanBrush, 10));
        }

        foreach (UIElement badge in badges.Children)
        {
            ((Border)badge).Margin = new Thickness(0, 0, 6, 4);
        }

        middle.Children.Add(badges);
        Grid.SetColumn(middle, column++);
        grid.Children.Add(middle);

        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var right = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 1,
            MinWidth = 104,
        };

        var scoreText = PageUi.Text(
            ScoreText(chart),
            "AppBodyTextStyle",
            18,
            FontWeights.Bold,
            chart.MetricsAvailable ? GameColors.ChuniRankBrush(chart.Score) : PageUi.Tertiary);
        scoreText.HorizontalAlignment = HorizontalAlignment.Right;
        scoreText.TextWrapping = TextWrapping.NoWrap;
        right.Children.Add(scoreText);

        var ratingLine = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, HorizontalAlignment = HorizontalAlignment.Right };
        var ratingCaption = PageUi.Text("RATING", "AppCaptionTextStyle", 9, FontWeights.SemiBold, PageUi.Tertiary);
        ratingCaption.CharacterSpacing = 80;
        ratingCaption.VerticalAlignment = VerticalAlignment.Center;
        ratingLine.Children.Add(ratingCaption);
        var ratingValue = PageUi.Text(
            RatingText(chart),
            "AppBodyTextStyle",
            15,
            FontWeights.Bold,
            chart.MetricsAvailable ? GameColors.ChuniRatingBrush(chart.Rating) : GameColors.FlatBrush);
        ratingValue.TextWrapping = TextWrapping.NoWrap;
        ratingLine.Children.Add(ratingValue);
        right.Children.Add(ratingLine);

        var captionParts = new List<string>();
        var rankLabel = RankLabel(chart.Rank);
        if (chart.MetricsAvailable && rankLabel.Length > 0)
        {
            captionParts.Add(rankLabel);
        }

        if (chart.MetricsAvailable && chart.OverPower > 0)
        {
            captionParts.Add($"OP {chart.OverPower.ToString("0.0", CultureInfo.InvariantCulture)}");
        }

        if (captionParts.Count > 0)
        {
            var caption = PageUi.Text(string.Join(" · ", captionParts), "AppCaptionTextStyle", 10, foreground: PageUi.Tertiary);
            caption.HorizontalAlignment = HorizontalAlignment.Right;
            caption.TextWrapping = TextWrapping.NoWrap;
            right.Children.Add(caption);
        }

        Grid.SetColumn(right, column);
        grid.Children.Add(right);

        return PageUi.ListRow(grid);
    }
}
