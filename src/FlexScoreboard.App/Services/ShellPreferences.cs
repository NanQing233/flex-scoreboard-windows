using Windows.Storage;

namespace FlexScoreboard.Services;

/// <summary>User preferences that control the shell/tray behavior.</summary>
public static class ShellPreferences
{
    private const string CloseBehaviorKey = "CloseBehavior";
    private const string HideOnLaunchKey = "HideToTrayOnLaunch";
    private const string AppFontFamilyKey = "AppFontFamily";
    private const string FriendCodeHiddenKey = "FriendCodeHidden";
    private const string SyncIntervalKey = "SyncIntervalMinutes";
    private const string WindowWidthKey = "WindowWidth";
    private const string WindowHeightKey = "WindowHeight";
    private const string ScoreDisplayCountKey = "ScoreDisplayCount";

    public const int DefaultSyncIntervalMinutes = 30;
    public const int DefaultScoreDisplayCount = 100;
    // 0 means unlimited.
    private static readonly int[] AllowedScoreDisplayCounts = { 0, 50, 100, 200, 500, 1000, 1500 };

    /// <summary>Maximum rows rendered by the All Scores page.</summary>
    public static int ScoreDisplayCount
    {
        get
        {
            try
            {
                if (ApplicationData.Current.LocalSettings.Values.TryGetValue(ScoreDisplayCountKey, out var value)
                    && value is int count
                    && AllowedScoreDisplayCounts.Contains(count))
                {
                    return count;
                }
            }
            catch
            {
            }

            return DefaultScoreDisplayCount;
        }
        set
        {
            try
            {
                ApplicationData.Current.LocalSettings.Values[ScoreDisplayCountKey] =
                    AllowedScoreDisplayCounts.Contains(value) ? value : DefaultScoreDisplayCount;
            }
            catch
            {
            }
        }
    }

    /// <summary>Last main-window width in logical pixels; 0 when nothing has been saved yet.</summary>
    public static int WindowWidth
    {
        get => ReadWindowMetric(WindowWidthKey);
        set => WriteWindowMetric(WindowWidthKey, value);
    }

    /// <summary>Last main-window height in logical pixels; 0 when nothing has been saved yet.</summary>
    public static int WindowHeight
    {
        get => ReadWindowMetric(WindowHeightKey);
        set => WriteWindowMetric(WindowHeightKey, value);
    }

    private static int ReadWindowMetric(string key)
    {
        try
        {
            if (ApplicationData.Current.LocalSettings.Values.TryGetValue(key, out var value)
                && value is int pixels && pixels > 0)
            {
                return pixels;
            }
        }
        catch
        {
        }

        return 0;
    }

    private static void WriteWindowMetric(string key, int pixels)
    {
        try
        {
            // 0 (or anything non-positive) means "not saved"; only positive sizes are stored.
            if (pixels > 0)
            {
                ApplicationData.Current.LocalSettings.Values[key] = pixels;
            }
        }
        catch
        {
        }
    }

    /// <summary>How many minutes between automatic data syncs; clamped to 1..1440.</summary>
    public static int SyncIntervalMinutes
    {
        get
        {
            try
            {
                if (ApplicationData.Current.LocalSettings.Values.TryGetValue(SyncIntervalKey, out var value)
                    && value is int minutes)
                {
                    return Math.Clamp(minutes, 1, 1440);
                }
            }
            catch
            {
            }

            return DefaultSyncIntervalMinutes;
        }
        set
        {
            try
            {
                ApplicationData.Current.LocalSettings.Values[SyncIntervalKey] = Math.Clamp(value, 1, 1440);
            }
            catch
            {
            }
        }
    }

    /// <summary>Empty means follow the system UI font. Otherwise an installed font family name.</summary>
    public static string AppFontFamily
    {
        get
        {
            try
            {
                return ApplicationData.Current.LocalSettings.Values.TryGetValue(AppFontFamilyKey, out var value)
                    && value is string text
                    ? text.Trim()
                    : string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }
        set
        {
            try
            {
                if (string.IsNullOrWhiteSpace(value))
                {
                    ApplicationData.Current.LocalSettings.Values.Remove(AppFontFamilyKey);
                }
                else
                {
                    ApplicationData.Current.LocalSettings.Values[AppFontFamilyKey] = value.Trim();
                }
            }
            catch
            {
            }
        }
    }

    /// <summary>When true, a fresh launch leaves the window in the tray instead of showing it.</summary>
    public static bool HideToTrayOnLaunch
    {
        get
        {
            try
            {
                return ApplicationData.Current.LocalSettings.Values.TryGetValue(HideOnLaunchKey, out var value)
                    && value is bool hide
                    && hide;
            }
            catch
            {
                return false;
            }
        }
        set
        {
            try
            {
                ApplicationData.Current.LocalSettings.Values[HideOnLaunchKey] = value;
            }
            catch
            {
            }
        }
    }

    /// <summary>False = close the app (and stop the backend); true = hide the window to the tray.</summary>
    public static bool HideToTrayOnClose
    {
        get
        {
            try
            {
                return ApplicationData.Current.LocalSettings.Values.TryGetValue(CloseBehaviorKey, out var value)
                    && value is string text
                    && string.Equals(text, "tray", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }
        set
        {
            try
            {
                ApplicationData.Current.LocalSettings.Values[CloseBehaviorKey] = value ? "tray" : "exit";
            }
            catch
            {
            }
        }
    }

    public static bool FriendCodeHidden
    {
        get
        {
            try
            {
                return ApplicationData.Current.LocalSettings.Values.TryGetValue(FriendCodeHiddenKey, out var value)
                    && value is bool hidden && hidden;
            }
            catch
            {
                return false;
            }
        }
        set
        {
            try
            {
                ApplicationData.Current.LocalSettings.Values[FriendCodeHiddenKey] = value;
            }
            catch
            {
            }
        }
    }
}
