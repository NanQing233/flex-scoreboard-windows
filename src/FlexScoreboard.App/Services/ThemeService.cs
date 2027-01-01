using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Storage;
using Windows.UI;
using Windows.UI.ViewManagement;

namespace FlexScoreboard.Services;

public enum ThemePreference
{
    System,
    Light,
    Dark,
}

/// <summary>App-wide appearance preference persisted in the packaged app's local settings.</summary>
public static class ThemeService
{
    private const string SettingKey = "AppThemePreference";

    public static ThemePreference Current { get; private set; } = ThemePreference.System;

    /// <summary>Whether the currently effective app theme is light (used by code-generated pages).</summary>
    public static bool IsLight { get; private set; }

    public static Color AccentColor { get; private set; } = Color.FromArgb(0xFF, 0xFF, 0x8A, 0x4C);
    public static Color AccentTextColor { get; private set; } = Color.FromArgb(0xFF, 0xFF, 0xA1, 0x6D);
    public static Brush AccentBrush { get; private set; } = new SolidColorBrush(AccentColor);
    public static Brush AccentSoftBrush { get; private set; } = new SolidColorBrush(Color.FromArgb(0x2E, 0xFF, 0x8A, 0x4C));

    static ThemeService()
    {
        Load();
    }

    public static void Load()
    {
        try
        {
            var raw = ApplicationData.Current.LocalSettings.Values[SettingKey] as string;
            if (Enum.TryParse<ThemePreference>(raw, ignoreCase: true, out var saved))
            {
                Current = saved;
            }
        }
        catch
        {
            Current = ThemePreference.System;
        }

        RefreshSystemTheme();
    }

    public static void Set(ThemePreference preference, MainWindow? window)
    {
        Current = preference;
        try
        {
            ApplicationData.Current.LocalSettings.Values[SettingKey] = preference.ToString();
        }
        catch
        {
            // The preference still applies for this run if local settings are unavailable.
        }

        RefreshSystemTheme();
        window?.ApplyTheme(preference);
    }

    public static void RefreshSystemTheme()
    {
        IsLight = Current switch
        {
            ThemePreference.Light => true,
            ThemePreference.Dark => false,
            _ => IsSystemLight(),
        };
        RefreshAccent();
    }

    /// <summary>Reads the Windows accent colour and mirrors it into the app's accent brushes.</summary>
    public static void RefreshAccent()
    {
        try
        {
            var settings = new UISettings();
            var accent = settings.GetColorValue(UIColorType.Accent);
            var text = settings.GetColorValue(IsLight ? UIColorType.AccentDark1 : UIColorType.AccentLight1);
            if (text.A == 0) text = accent;
            AccentColor = accent;
            AccentTextColor = text;
            AccentBrush = new SolidColorBrush(accent);
            AccentSoftBrush = new SolidColorBrush(Color.FromArgb(0x2E, accent.R, accent.G, accent.B));
            ApplyAccentResources();
        }
        catch
        {
            // Keep the default orange accent when the system colour service is unavailable.
        }
    }

    private static void ApplyAccentResources()
    {
        try
        {
            var resources = Application.Current?.Resources;
            if (resources is null) return;
            var accent = AccentColor;
            var text = AccentTextColor;
            resources["AppAccentBrush"] = AccentBrush;
            resources["AppAccentSoftBrush"] = AccentSoftBrush;
            resources["AppAccentTextBrush"] = new SolidColorBrush(text);
            resources["AppHeroOverlayBrush"] = new SolidColorBrush(Color.FromArgb(0x26, accent.R, accent.G, accent.B));
            var wash = new LinearGradientBrush { StartPoint = new Windows.Foundation.Point(0, 0), EndPoint = new Windows.Foundation.Point(1, 1) };
            wash.GradientStops.Add(new GradientStop { Color = Color.FromArgb(0x3D, accent.R, accent.G, accent.B), Offset = 0 });
            wash.GradientStops.Add(new GradientStop { Color = Color.FromArgb(0x18, 0x6B, 0xD5, 0xE8), Offset = 0.55 });
            wash.GradientStops.Add(new GradientStop { Color = Color.FromArgb(0, 0, 0, 0), Offset = 1 });
            resources["AppHeroWashBrush"] = wash;

            // Existing {ThemeResource} references resolve through the active ThemeDictionary,
            // so update those brush instances in place as well.
            foreach (var entry in resources.ThemeDictionaries)
            {
                if (entry.Value is not ResourceDictionary dictionary) continue;
                if (dictionary.TryGetValue("AppAccentBrush", out var accentValue) && accentValue is SolidColorBrush accentBrush)
                    accentBrush.Color = accent;
                if (dictionary.TryGetValue("AppAccentSoftBrush", out var softValue) && softValue is SolidColorBrush softBrush)
                    softBrush.Color = Color.FromArgb(0x2E, accent.R, accent.G, accent.B);
                if (dictionary.TryGetValue("AppAccentTextBrush", out var textValue) && textValue is SolidColorBrush textBrush)
                    textBrush.Color = text;
                if (dictionary.TryGetValue("AppHeroOverlayBrush", out var overlayValue) && overlayValue is SolidColorBrush overlayBrush)
                    overlayBrush.Color = Color.FromArgb(0x26, accent.R, accent.G, accent.B);
                if (dictionary.TryGetValue("AppHeroWashBrush", out var washValue) && washValue is LinearGradientBrush washBrush
                    && washBrush.GradientStops.Count > 0)
                {
                    var alpha = entry.Key is "Light" ? (byte)0x33 : (byte)0x3D;
                    washBrush.GradientStops[0].Color = Color.FromArgb(alpha, accent.R, accent.G, accent.B);
                }
            }
        }
        catch
        {
        }
    }

    public static void ApplyBackdrop(Window window, Grid root)
    {
        try
        {
            if (MicaController.IsSupported())
            {
                // WinUI tracks the content's theme and window activation for this backdrop.
                window.SystemBackdrop ??= new MicaBackdrop { Kind = MicaKind.BaseAlt };
                root.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
                return;
            }
        }
        catch (Exception error)
        {
            App.LogError("Applying Mica backdrop", error);
        }

        // Restore the style's theme-aware solid fill, including later light/dark changes.
        root.ClearValue(Panel.BackgroundProperty);
    }

    public static ElementTheme ToElementTheme(ThemePreference preference) => preference switch
    {
        ThemePreference.Light => ElementTheme.Light,
        ThemePreference.Dark => ElementTheme.Dark,
        _ => ElementTheme.Default,
    };

    public static string Label(ThemePreference preference) => preference switch
    {
        ThemePreference.Light => "浅色模式",
        ThemePreference.Dark => "深色模式",
        _ => "跟随系统",
    };

    private static bool IsSystemLight()
    {
        try
        {
            var settings = new UISettings();
            var background = settings.GetColorValue(UIColorType.Background);
            return (background.R + background.G + background.B) > 380;
        }
        catch
        {
            return false;
        }
    }
}
