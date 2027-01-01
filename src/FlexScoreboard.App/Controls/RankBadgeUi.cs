using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.UI;

namespace FlexScoreboard.Controls;

/// <summary>
/// Real in-game rank emblems used on the overview player card. Images are the original game
/// assets (maimai UI_CMN_MatchLevel / UI_CMN_Class_S and CHUNITHM class emblem base + medal),
/// converted losslessly from WebP to PNG and bundled under Assets/Rank.
/// </summary>
public static class RankBadgeUi
{
    private static readonly string[] MaimaiClasses =
    {
        "B5", "B4", "B3", "B2", "B1",
        "A5", "A4", "A3", "A2", "A1",
        "S5", "S4", "S3", "S2", "S1",
        "SS5", "SS4", "SS3", "SS2", "SS1",
        "SSS5", "SSS4", "SSS3", "SSS2", "SSS1", "LEGEND",
    };

    public static string MaimaiClassLabel(int rank) =>
        rank >= 0 && rank < MaimaiClasses.Length ? MaimaiClasses[rank] : "—";

    public static Brush GoldPillBrush => GoldGradient();
    public static Brush GoldPillInk => new SolidColorBrush(Color.FromArgb(0xFF, 0x24, 0x1B, 0x08));

    private static LinearGradientBrush GoldGradient()
    {
        var brush = new LinearGradientBrush { StartPoint = new Windows.Foundation.Point(0, 0), EndPoint = new Windows.Foundation.Point(1, 0.35) };
        brush.GradientStops.Add(new GradientStop { Color = Color.FromArgb(0xFF, 0xFF, 0xF0, 0xA8), Offset = 0 });
        brush.GradientStops.Add(new GradientStop { Color = Color.FromArgb(0xFF, 0xFF, 0xD1, 0x66), Offset = 0.5 });
        brush.GradientStops.Add(new GradientStop { Color = Color.FromArgb(0xFF, 0xFF, 0xB8, 0x4D), Offset = 1 });
        return brush;
    }

    private static BitmapImage Asset(string relativePath) =>
        new(new Uri($"ms-appx:///Assets/Rank/{relativePath}")) { DecodePixelWidth = 360 };

    private static Image BadgeImage(string relativePath, double height)
    {
        var image = new Image
        {
            Source = Asset(relativePath),
            Height = height,
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
        };
        return image;
    }

    /// <summary>Actual in-game 段位 ribbon (UI_CMN_MatchLevel / course_rank N).</summary>
    public static UIElement MaimaiCourseBadge(int rank, string? name = null)
    {
        var index = Math.Clamp(rank, 0, 23);
        var image = BadgeImage($"maimai_course/{index}.png", 70);
        AutomationProperties.SetName(image, $"段位 {name ?? index.ToString()}");
        return image;
    }

    /// <summary>Actual in-game 阶级 medal (UI_CMN_Class_S_N / class_rank N).</summary>
    public static UIElement MaimaiClassBadge(int rank)
    {
        var index = Math.Clamp(rank, 0, 25);
        var image = BadgeImage($"maimai_class/{index}.png", 70);
        AutomationProperties.SetName(image, $"阶级 {MaimaiClassLabel(index)}");
        return image;
    }

    public static UIElement MaimaiStarBadge(int star)
    {
        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            Height = 62,
            VerticalAlignment = VerticalAlignment.Center,
        };
        panel.Children.Add(new FontIcon
        {
            Glyph = "\uE735",
            FontSize = 34,
            Foreground = GoldGradient(),
            VerticalAlignment = VerticalAlignment.Center,
        });
        panel.Children.Add(new TextBlock
        {
            Text = $"×{star}",
            FontSize = 17,
            FontWeight = Microsoft.UI.Text.FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromArgb(0xFF, 0xFF, 0xE7, 0xA8)),
            VerticalAlignment = VerticalAlignment.Center,
        });
        return panel;
    }

    /// <summary>
    /// Actual CHUNITHM class emblem: game base ribbon (class_base 1..6) with the game medal
    /// (class_medal 1..6) layered on top. A zero part is simply omitted.
    /// </summary>
    public static UIElement ChuniClassBadge(int baseValue, int medal)
    {
        var root = new Grid { Width = 170, Height = 80 };
        if (baseValue is >= 1 and <= 6)
        {
            var baseImage = BadgeImage($"chuni_emblem/base_{baseValue}.png", 48);
            baseImage.HorizontalAlignment = HorizontalAlignment.Center;
            baseImage.VerticalAlignment = VerticalAlignment.Center;
            root.Children.Add(baseImage);
        }

        if (medal is >= 1 and <= 6)
        {
            var medalImage = BadgeImage($"chuni_emblem/medal_{medal}.png", 80);
            medalImage.HorizontalAlignment = HorizontalAlignment.Center;
            medalImage.VerticalAlignment = VerticalAlignment.Center;
            root.Children.Add(medalImage);
        }

        if (root.Children.Count == 0)
        {
            root.Children.Add(new TextBlock
            {
                Text = "无 CLASS 数据",
                Foreground = new SolidColorBrush(Color.FromArgb(0xFF, 0xAC, 0xB6, 0xC7)),
                FontSize = 11,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            });
        }

        AutomationProperties.SetName(root, $"CLASS 段位 {baseValue} 勋章 {medal}");
        return root;
    }
}
