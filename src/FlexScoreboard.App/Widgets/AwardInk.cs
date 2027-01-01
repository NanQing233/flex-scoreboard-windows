using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Text.Json.Nodes;

namespace FlexScoreboard.Widgets;

internal static class AwardInk
{
    // AP and FC take the previous plus-tier colors. The plus tier is one step paler.
    internal const string GoldStart = "#FFFDF0", GoldMiddle = "#FFE680", GoldEnd = "#FFC94A";
    internal const string GreenStart = "#F2FFF8", GreenMiddle = "#A8F0C0", GreenEnd = "#53D58A";
    internal const string ApYellow = "#FFF3C2";
    internal const string ApStatStart = "#FFFEF8", ApStatMiddle = "#FFF3C2", ApStatEnd = "#FFEAB4";
    internal const string ApPlusStart = "#FFFFFF", ApPlusMiddle = "#FFFBE8", ApPlusEnd = "#FFF4C8";
    internal const string FcGreen = "#A8F0C0";
    internal const string FcPlusStart = "#F7FFFB", FcPlusMiddle = "#E7F9EE", FcPlusEnd = "#C8F5D8";

    /// <summary>
    /// Renders score-row award marks in fixed colors. The image fills the same text line box as the adjacent native score.
    /// </summary>
    internal static JsonObject Badge(string award, string text, JsonObject fallback)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(6, 1) || !TryBadgeInk(award, out var fill, out var rim)) return fallback;
        const int scale = 4, width = 31, height = 22;
        using var font = new Font("Segoe UI Semibold", 15.8f * scale, FontStyle.Regular, GraphicsUnit.Pixel);
        using var glyphs = new GraphicsPath();
        using var family = font.FontFamily;
        using var format = StringFormat.GenericTypographic;
        glyphs.AddString(text, family, (int)font.Style, font.Size, PointF.Empty, format);
        using var bitmap = new Bitmap(width * scale, height * scale);
        using var canvas = Graphics.FromImage(bitmap);
        canvas.SmoothingMode = SmoothingMode.AntiAlias;
        // Keep the ink inside the same baseline; the small dark rim keeps pale yellow readable on light cards.
        canvas.TranslateTransform(1.333f - glyphs.GetBounds().Left, 0.5f * scale);
        using var outline = new Pen(rim, 2.4f) { LineJoin = LineJoin.Round };
        canvas.DrawPath(outline, glyphs);
        using var brush = new SolidBrush(fill);
        canvas.FillPath(brush, glyphs);
        using var png = new MemoryStream();
        bitmap.Save(png, ImageFormat.Png);
        return new JsonObject
        {
            ["type"] = "Image", ["altText"] = text, ["spacing"] = "None",
            ["width"] = $"{width}px", ["height"] = $"{height}px",
            ["horizontalAlignment"] = "Left",
            ["url"] = "data:image/png;base64," + Convert.ToBase64String(png.ToArray()),
            ["fallback"] = fallback,
        };
    }

    private static bool TryBadgeInk(string award, out Color fill, out Color rim)
    {
        var yellowRim = Color.FromArgb(220, 96, 72, 0);
        var greenRim = Color.FromArgb(220, 18, 78, 46);
        switch (award)
        {
            case "AP" or "AJ":
                fill = ColorTranslator.FromHtml(ApYellow);
                rim = yellowRim;
                return true;
            case "AP+" or "AJC":
                fill = ColorTranslator.FromHtml(ApPlusMiddle);
                rim = yellowRim;
                return true;
            case "FC":
                fill = ColorTranslator.FromHtml(FcGreen);
                rim = greenRim;
                return true;
            case "FC+":
                fill = ColorTranslator.FromHtml(FcPlusMiddle);
                rim = greenRim;
                return true;
            default:
                fill = default;
                rim = default;
                return false;
        }
    }

    // Normal and gradient awards share the same em size, line box and baseline.
    // Keep the native TextBlock as the accessible fallback on unsupported hosts.
    internal static JsonObject Value(string award, string text, int height, JsonObject fallback)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(6, 1)) return fallback;
        const int scale = 4;
        // The widget board's 150% capture has a 15px digit in a 24px row.
        int em = (height - 2) * scale;
        using var font = new Font("Segoe UI Semibold", em, FontStyle.Regular, GraphicsUnit.Pixel);
        using var glyphs = new GraphicsPath();
        using var family = font.FontFamily;
        using var format = StringFormat.GenericTypographic;
        var style = (int)font.Style;
        float lineHeight = em * family.GetLineSpacing(font.Style) / (float)family.GetEmHeight(font.Style);
        glyphs.AddString(text, family, style, font.Size, new PointF(0, (height * scale - lineHeight) / 2), format);
        var bounds = glyphs.GetBounds();
        int width = (int)Math.Ceiling(bounds.Width / scale) + 2;
        using var bitmap = new Bitmap(width * scale, height * scale);
        using var canvas = Graphics.FromImage(bitmap);
        canvas.SmoothingMode = SmoothingMode.AntiAlias;
        canvas.TranslateTransform(4 - bounds.Left, 0);
        string[] stops = award switch
        {
            "AP+" or "AJC" => [ApPlusStart, ApPlusMiddle, ApPlusEnd],
            "FC+" => [FcPlusStart, FcPlusMiddle, FcPlusEnd],
            "AP" or "AJ" or "AP / AP+" => [ApStatStart, ApStatMiddle, ApStatEnd],
            "FC" or "FC / FC+" => [GreenStart, GreenMiddle, GreenEnd],
            "CHAIN" => ["#6BD5E8"],
            _ => ["#FFFFFF"],
        };
        using Brush brush = stops.Length == 1
            ? new SolidBrush(ColorTranslator.FromHtml(stops[0]))
            : new LinearGradientBrush(bounds, Color.White, Color.White, 45f, true)
            {
                InterpolationColors = new ColorBlend
                {
                    Colors = Array.ConvertAll(stops, ColorTranslator.FromHtml),
                    Positions = [0f, 0.5f, 1f],
                },
            };
        // A transparent image is shared between light and dark hosts.
        using var outline = new Pen(Color.FromArgb(210, 32, 35, 42), 4f) { LineJoin = LineJoin.Round };
        canvas.DrawPath(outline, glyphs);
        canvas.FillPath(brush, glyphs);
        using var png = new MemoryStream();
        bitmap.Save(png, ImageFormat.Png);
        return new JsonObject
        {
            ["type"] = "Image", ["altText"] = text, ["spacing"] = "None",
            ["width"] = $"{width}px",
            ["height"] = $"{height}px", ["url"] = "data:image/png;base64," + Convert.ToBase64String(png.ToArray()),
            ["fallback"] = fallback,
        };
    }
}
