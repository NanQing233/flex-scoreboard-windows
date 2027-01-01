using System.Text.Json;
using System.Text.Json.Serialization;
using Windows.Storage;

namespace FlexScoreboard.Services;

public enum OverviewCardSize
{
    Small,
    Medium,
    Large,
}

public sealed record OverviewCardConfig(string Id, bool Visible, OverviewCardSize Size);

/// <summary>Persists card order, visibility and size for an overview dashboard.</summary>
public static class OverviewLayoutPreferences
{
    private const string Prefix = "OverviewLayout_";
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public static List<OverviewCardConfig> Load(string key, IReadOnlyList<(string Id, OverviewCardSize Size, bool Visible)> defaults)
    {
        var result = new List<OverviewCardConfig>();
        var known = defaults.Select(d => d.Id).ToHashSet(StringComparer.Ordinal);
        try
        {
            if (ApplicationData.Current.LocalSettings.Values.TryGetValue(Prefix + key, out var raw)
                && raw is string text && !string.IsNullOrWhiteSpace(text))
            {
                var saved = JsonSerializer.Deserialize<List<OverviewCardConfig>>(text, JsonOptions);
                if (saved is not null)
                {
                    var seen = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var item in saved)
                    {
                        if (item is null || !known.Contains(item.Id) || !seen.Add(item.Id)) continue;
                        result.Add(item);
                    }
                }
            }
        }
        catch
        {
            result.Clear();
        }

        // Cards that are new in the defaults (not present in the saved layout) are inserted at their
        // designed position instead of being appended: right after the nearest preceding default card
        // that already exists in the layout, or at the very front when nothing precedes it.
        for (var index = 0; index < defaults.Count; index++)
        {
            var item = defaults[index];
            if (result.Any(c => string.Equals(c.Id, item.Id, StringComparison.Ordinal))) continue;

            var insertAt = 0;
            for (var previous = index - 1; previous >= 0; previous--)
            {
                var position = result.FindIndex(c => string.Equals(c.Id, defaults[previous].Id, StringComparison.Ordinal));
                if (position >= 0)
                {
                    insertAt = position + 1;
                    break;
                }
            }

            result.Insert(insertAt, new OverviewCardConfig(item.Id, item.Visible, item.Size));
        }

        return result;
    }

    public static void Save(string key, IReadOnlyList<OverviewCardConfig> configs)
    {
        try
        {
            ApplicationData.Current.LocalSettings.Values[Prefix + key] = JsonSerializer.Serialize(configs, JsonOptions);
        }
        catch
        {
        }
    }
}
