namespace FlexScoreboard.Core.Services;

/// <summary>Local-only prototype preferences. No values are sent anywhere.</summary>
public sealed class AppSettings
{
    public const int MinRecentCount = 1;
    public const int MaxRecentCount = 50;
    public const int DefaultRecentCount = 10;
    public const int MinAutoRefreshMinutes = 5;
    public const int DefaultAutoRefreshMinutes = 10;

    private int _recentCount = DefaultRecentCount;
    private int _autoRefreshMinutes = DefaultAutoRefreshMinutes;

    public int RecentCount
    {
        get => _recentCount;
        set => _recentCount = Math.Clamp(value, MinRecentCount, MaxRecentCount);
    }

    public bool AutoRefreshEnabled { get; set; }

    public int AutoRefreshMinutes
    {
        get => _autoRefreshMinutes;
        set => _autoRefreshMinutes = Math.Clamp(value, MinAutoRefreshMinutes, 24 * 60);
    }
}
