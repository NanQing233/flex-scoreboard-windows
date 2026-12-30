using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using MaiBoard.Core.Models;
using MaiBoard.Core.Plugins;

namespace MaiBoard.Widgets;

/// <summary>Builds the complete Adaptive Card JSON sent to the Windows widget host.</summary>
public static class B15WidgetCard
{
    public const string DefinitionId = "MaiBoard_B15";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = false,
    };

    public static string Build(string? widgetSize, B15WidgetState? state = null, int scrollPage = 0)
    {
        state ??= WidgetStateStore.TryRead() ?? WidgetStateStore.CreateLoggedOut();
        if (state.IsLoggedOut) return LoggedOutWidgetCard.Build("Flex 查分板 · Best 15", widgetSize);
        var normalizedSize = NormalizeSize(widgetSize);
        var pageSize = ListPageSize(normalizedSize);
        var scores = state.Best15 ?? Array.Empty<ChartScore>();
        var pager = ResolvePage(scores.Count, pageSize, scrollPage);

        var items = new JsonArray
        {
            Header(state.Best15Total, normalizedSize, MaimaiRatingColor(state.Rating)),
        };

        var pageStart = pager.Page * pageSize;
        var top = scores.Skip(pageStart).Take(pageSize).ToList();
        for (var i = 0; i < top.Count; i++)
        {
            items.Add(ScoreRow(top[i], pageStart + i + 1, state.IsSampleData, state.ScoreStyle));
        }

        var footer = normalizedSize == "small"
            ? state.PlayerName
            : $"{state.PlayerName} · 其余在 Flex 查分板查看";
        items.Add(new JsonObject
        {
            ["type"] = "TextBlock",
            ["text"] = footer,
            ["size"] = "ExtraSmall",
            ["isSubtle"] = true,
            ["spacing"] = "Small",
            ["wrap"] = true,
        });

        return WrapCard(items, pager.Page, pager.Pages, SerializerOptions);
    }

    public static string NormalizeSize(string? value)
    {
        var text = (value ?? string.Empty).Trim().ToLowerInvariant();
        if (text.Contains("small") || text == "0") return "small";
        if (text.Contains("large") || text == "2") return "large";
        return "medium";
    }

    internal static int ListPageSize(string normalizedSize) => normalizedSize switch
    {
        "small" => 1,
        "large" => 7,
        _ => 3,
    };

    internal static int RecentPageSize(string normalizedSize) => normalizedSize switch
    {
        "small" => 1,
        "large" => 5,
        _ => 3,
    };

    internal static int TimelinePageSize(string normalizedSize) => normalizedSize switch
    {
        "small" => 1,
        "large" => 6,
        _ => 3,
    };

    internal static int DetailPageSize(string normalizedSize) => normalizedSize switch
    {
        "small" => 1,
        "large" => 3,
        _ => 1,
    };

    internal static int ProfilePageSize(string normalizedSize) => normalizedSize == "small" ? 1 : 2;

    /// <summary>Clamps the requested page to the valid range; empty content is always a single page.</summary>
    internal static (int Page, int Pages, int PageSize) ResolvePage(int totalCount, int pageSize, int requestedPage)
    {
        var pages = Math.Max(1, (totalCount + pageSize - 1) / pageSize);
        var page = Math.Clamp(requestedPage, 0, pages - 1);
        return (page, pages, pageSize);
    }

    /// <summary>
    /// Emits the Adaptive Card root. Single-page cards get no paging controls at all.
    /// Multi-page cards get a compact ‹ 1/3 › row: two small arrow buttons and a disabled
    /// middle button that only displays the current/total page.
    /// </summary>
    internal static string WrapCard(JsonArray body, int page, int pages, JsonSerializerOptions options)
    {
        var card = new JsonObject
        {
            ["type"] = "AdaptiveCard",
            ["$schema"] = "http://adaptivecards.io/schemas/adaptive-card.json",
            ["version"] = "1.5",
            ["body"] = body,
        };
        if (pages > 1)
        {
            card["actions"] = new JsonArray
            {
                new JsonObject
                {
                    ["type"] = "Action.Execute",
                    ["title"] = "‹",
                    ["verb"] = "scroll:up",
                    ["isEnabled"] = page > 0,
                },
                new JsonObject
                {
                    ["type"] = "Action.Execute",
                    ["title"] = $"{page + 1}/{pages}",
                    ["verb"] = "page:indicator",
                    ["isEnabled"] = false,
                },
                new JsonObject
                {
                    ["type"] = "Action.Execute",
                    ["title"] = "›",
                    ["verb"] = "scroll:down",
                    ["isEnabled"] = page < pages - 1,
                },
            };
        }

        return card.ToJsonString(options);
    }

    /// <summary>Maps a maimai DX Rating value to the closest Adaptive Card foreground color.</summary>
    internal static string MaimaiRatingColor(int rating) => rating switch
    {
        < 1000 => "Default",
        < 2000 => "Accent",
        < 4000 => "Good",
        < 7000 => "Warning",
        < 10000 => "Attention",
        < 12000 => "Accent",
        < 13000 => "Warning",
        < 14000 => "Light",
        < 14500 => "Warning",
        _ => "Good",
    };

    private static JsonObject Header(int totalRating, string widgetSize, string valueColor)
    {
        var leftItems = new JsonArray
        {
            new JsonObject
            {
                ["type"] = "TextBlock",
                ["text"] = "BEST 15",
                ["weight"] = "Bolder",
                ["size"] = widgetSize == "small" ? "Medium" : "Large",
                ["color"] = "Accent",
                ["spacing"] = "None",
                ["wrap"] = false,
            },
        };
        if (widgetSize != "small")
        {
            leftItems.Add(new JsonObject
            {
                ["type"] = "TextBlock",
                ["text"] = "DX Rating",
                ["size"] = "ExtraSmall",
                ["isSubtle"] = true,
                ["spacing"] = "None",
                ["wrap"] = false,
            });
        }

        return new JsonObject
        {
            ["type"] = "ColumnSet",
            ["spacing"] = "None",
            ["columns"] = new JsonArray
            {
                new JsonObject
                {
                    ["type"] = "Column",
                    ["width"] = "stretch",
                    ["items"] = leftItems,
                },
                new JsonObject
                {
                    ["type"] = "Column",
                    ["width"] = "auto",
                    ["horizontalAlignment"] = "Right",
                    ["items"] = new JsonArray
                    {
                        new JsonObject
                        {
                            ["type"] = "TextBlock",
                            ["text"] = totalRating.ToString(),
                            ["weight"] = "Bolder",
                            ["size"] = widgetSize == "small" ? "Medium" : "Large",
                            ["color"] = valueColor,
                            ["horizontalAlignment"] = "Right",
                            ["spacing"] = "None",
                            ["wrap"] = false,
                        },
                    },
                },
            },
        };
    }

    private static JsonObject ScoreRow(ChartScore score, int rank, bool isSampleData, NativeScoreStyle? style = null)
    {
        var rowStyle = score.MetricsAvailable ? style : null;
        var accent = FcColor(score.Fc);
        var difficulty = score.Difficulty switch
        {
            ChartDifficulty.Basic => "BASIC",
            ChartDifficulty.Advanced => "ADV",
            ChartDifficulty.Expert => "EXP",
            ChartDifficulty.Master => "MAS",
            ChartDifficulty.ReMaster => "Re:M",
            _ => score.Difficulty.ToShortCode(),
        };
        var meta = score.MetricsAvailable
            ? $"{difficulty} {score.Level} · {score.Achievements:0.00}%"
            : $"{difficulty} {score.Level} · —";
        if (score.Fc != FcType.None)
        {
            meta += $" · {score.Fc.ToBadgeText()}";
        }

        var metaBlock = new JsonObject
        {
            ["type"] = "TextBlock",
            ["text"] = meta,
            ["size"] = "ExtraSmall",
            ["isSubtle"] = true,
            ["spacing"] = "None",
            ["wrap"] = false,
            ["maxLines"] = 1,
        };
        if (AdaptiveColor(rowStyle?.AchievementColor) is string achievementColor)
        {
            metaBlock["color"] = achievementColor;
        }
        else if (accent is not null)
        {
            metaBlock["color"] = accent;
        }

        var ratingBlock = new JsonObject
        {
            ["type"] = "TextBlock",
            ["text"] = score.MetricsAvailable ? $"+{score.DxRating}" : "—",
            ["weight"] = "Bolder",
            ["size"] = "Small",
            ["color"] = AdaptiveColor(rowStyle?.RatingColor) ?? "Accent",
            ["horizontalAlignment"] = "Right",
            ["spacing"] = "None",
            ["wrap"] = false,
        };

        return new JsonObject
        {
            ["type"] = "ColumnSet",
            ["spacing"] = "Small",
            ["columns"] = new JsonArray
            {
                new JsonObject
                {
                    ["type"] = "Column",
                    ["width"] = "auto",
                    ["verticalContentAlignment"] = "Center",
                    ["items"] = new JsonArray
                    {
                        new JsonObject
                        {
                            ["type"] = "Image",
                            ["url"] = CoverSource(score, isSampleData),
                            ["width"] = "40px",
                            ["height"] = "40px",
                            ["altText"] = isSampleData ? $"{score.Title} 占位曲绘" : $"{score.Title} 曲绘",
                        },
                    },
                },
                new JsonObject
                {
                    ["type"] = "Column",
                    ["width"] = "stretch",
                    ["verticalContentAlignment"] = "Center",
                    ["items"] = new JsonArray
                    {
                        new JsonObject
                        {
                            ["type"] = "TextBlock",
                            ["text"] = $"{rank:00}  {score.Title}",
                            ["weight"] = "Bolder",
                            ["size"] = "Small",
                            ["spacing"] = "None",
                            ["wrap"] = false,
                            ["maxLines"] = 1,
                        },
                        metaBlock,
                    },
                },
                new JsonObject
                {
                    ["type"] = "Column",
                    ["width"] = "auto",
                    ["verticalContentAlignment"] = "Center",
                    ["items"] = new JsonArray
                    {
                        ApplyRatingBackground(ratingBlock, rowStyle?.RatingBackground),
                    },
                },
            },
        };
    }

    /// <summary>
    /// Adaptive Cards only understand semantic colour names, not arbitrary plugin hex values.
    /// Map the validated hex colour to the closest foreground bucket by hue/lightness so plugin
    /// rating/achievement colours are still visible on widget cards.
    /// </summary>
    internal static string? AdaptiveColor(string? hex)
    {
        if (!TryParseHexColor(hex, out var r, out var g, out var b)) return null;
        var (hue, saturation, lightness) = ToHsl(r, g, b);
        if (lightness < 0.16) return "Dark";
        if (lightness > 0.90) return "Light";
        if (saturation < 0.18) return "Default";
        return hue switch
        {
            < 15 => "Attention",
            < 65 => "Warning",
            < 170 => "Good",
            < 330 => "Accent",
            < 345 => "Attention",
            _ => "Attention",
        };
    }

    /// <summary>Maps a raw plugin background hex to an Adaptive Card Container style name.</summary>
    internal static string? AdaptiveBackgroundStyle(string? hex)
    {
        if (!TryParseHexColor(hex, out var r, out var g, out var b)) return null;
        var (hue, saturation, lightness) = ToHsl(r, g, b);
        if (saturation < 0.18 || lightness < 0.08 || lightness > 0.95) return "emphasis";
        return hue switch
        {
            < 15 => "attention",
            < 65 => "warning",
            < 170 => "good",
            < 330 => "accent",
            < 345 => "attention",
            _ => "attention",
        };
    }

    /// <summary>
    /// Wraps a rating value in an Adaptive Card Container with the mapped semantic background.
    /// Returns the original element when no background colour is declared.
    /// </summary>
    internal static JsonObject ApplyRatingBackground(JsonObject content, string? backgroundHex)
    {
        var backgroundStyle = AdaptiveBackgroundStyle(backgroundHex);
        if (backgroundStyle is null) return content;
        return new JsonObject
        {
            ["type"] = "Container",
            ["style"] = backgroundStyle,
            ["spacing"] = "None",
            ["horizontalAlignment"] = "Right",
            ["items"] = new JsonArray { content },
        };
    }

    private static bool TryParseHexColor(string? hex, out int r, out int g, out int b)
    {
        r = g = b = 0;
        if (string.IsNullOrWhiteSpace(hex)) return false;
        var text = hex.Trim();
        if (text.StartsWith('#')) text = text[1..];
        if (text.Length == 8) text = text[2..]; // #AARRGGBB: Adaptive Cards have no alpha channel.
        if (text.Length != 6) return false;
        return int.TryParse(text[..2], System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out r)
            && int.TryParse(text.Substring(2, 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out g)
            && int.TryParse(text.Substring(4, 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out b);
    }

    private static (double Hue, double Saturation, double Lightness) ToHsl(int r, int g, int b)
    {
        double red = r / 255d, green = g / 255d, blue = b / 255d;
        var max = Math.Max(red, Math.Max(green, blue));
        var min = Math.Min(red, Math.Min(green, blue));
        var delta = max - min;
        var lightness = (max + min) / 2d;
        if (delta < 1e-9) return (0, 0, lightness);
        var saturation = delta / (1 - Math.Abs(2 * lightness - 1));
        double hue;
        if (Math.Abs(max - red) < 1e-9) hue = 60 * (((green - blue) / delta) % 6);
        else if (Math.Abs(max - green) < 1e-9) hue = 60 * ((blue - red) / delta + 2);
        else hue = 60 * ((red - green) / delta + 4);
        if (hue < 0) hue += 360;
        return (hue, saturation, lightness);
    }

    private static string? FcColor(FcType fc) => fc switch
    {
        FcType.Ap or FcType.ApPlus => "Warning",
        FcType.Fc or FcType.FcPlus => "Good",
        _ => null,
    };

    private static string CoverDataUri(int songId)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "WidgetCovers", $"widget_cover_{songId}.png");
        var bytes = File.ReadAllBytes(path);
        return "data:image/png;base64," + Convert.ToBase64String(bytes);
    }

    private static string CoverSource(ChartScore score, bool isSampleData)
    {
        if (!isSampleData)
        {
            return string.IsNullOrWhiteSpace(score.CoverUrl)
                ? $"https://assets2.lxns.net/maimai/jacket/{score.SongId}.png"
                : score.CoverUrl;
        }

        try
        {
            return CoverDataUri(score.SongId);
        }
        catch
        {
            return $"https://assets2.lxns.net/maimai/jacket/{score.SongId}.png";
        }
    }
}
