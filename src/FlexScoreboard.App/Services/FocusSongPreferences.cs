using System.Text.Json;
using FlexScoreboard.Core.Models;
using Windows.Storage;

namespace FlexScoreboard.Services;

/// <summary>Stable identity of one chart in one game.</summary>
public sealed record SongKey(GameKind Game, int SongId, int Type, int Difficulty);

/// <summary>A temporary song opened from a score-query page.</summary>
public sealed record SongPreviewRequest(
    SongKey Key,
    ChartScore? MaimaiChart = null,
    ChuniChartScore? ChuniChart = null);

/// <summary>Pinned focus song plus the last known chart payload as an offline fallback.</summary>
public sealed record FocusSongSelection(
    SongKey Key,
    ChartScore? MaimaiChart = null,
    ChuniChartScore? ChuniChart = null);

/// <summary>Per-game focus song persistence in local app settings.</summary>
public static class FocusSongPreferences
{
    public sealed record StoredFocusSong(SongKey Key, string? MaimaiJson, string? ChuniJson);

    public static FocusSongSelection? Get(GameKind game)
    {
        try
        {
            if (ApplicationData.Current.LocalSettings.Values.TryGetValue(KeyFor(game), out var value)
                && value is string json)
            {
                var stored = JsonSerializer.Deserialize<StoredFocusSong>(json);
                if (stored?.Key is not null)
                {
                    return new FocusSongSelection(
                        stored.Key,
                        string.IsNullOrWhiteSpace(stored.MaimaiJson)
                            ? null
                            : JsonSerializer.Deserialize<ChartScore>(stored.MaimaiJson),
                        string.IsNullOrWhiteSpace(stored.ChuniJson)
                            ? null
                            : JsonSerializer.Deserialize<ChuniChartScore>(stored.ChuniJson));
                }
            }
        }
        catch
        {
        }

        return null;
    }

    public static void SetMaimai(ChartScore chart)
    {
        ArgumentNullException.ThrowIfNull(chart);
        Set(new SongKey(GameKind.Maimai, chart.SongId, (int)chart.Type, (int)chart.Difficulty), chart, null);
    }

    public static void SetChuni(ChuniChartScore chart)
    {
        ArgumentNullException.ThrowIfNull(chart);
        Set(new SongKey(GameKind.Chunithm, chart.SongId, 0, chart.DifficultyIndex), null, chart);
    }

    public static void Clear(GameKind game)
    {
        try
        {
            ApplicationData.Current.LocalSettings.Values.Remove(KeyFor(game));
        }
        catch
        {
        }
    }

    private static void Set(SongKey key, ChartScore? maimai, ChuniChartScore? chuni)
    {
        try
        {
            var stored = new StoredFocusSong(
                key,
                maimai is null ? null : JsonSerializer.Serialize(maimai),
                chuni is null ? null : JsonSerializer.Serialize(chuni));
            ApplicationData.Current.LocalSettings.Values[KeyFor(key.Game)] = JsonSerializer.Serialize(stored);
        }
        catch
        {
        }
    }

    private static string KeyFor(GameKind game) => $"FocusSong.{game}";
}
