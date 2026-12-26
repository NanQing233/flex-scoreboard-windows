using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using MaiBoard.Core.Models;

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
            items.Add(ScoreRow(top[i], pageStart + i + 1, state.IsSampleData));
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

    private static JsonObject ScoreRow(ChartScore score, int rank, bool isSampleData)
    {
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
        if (accent is not null)
        {
            metaBlock["color"] = accent;
        }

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
                        new JsonObject
                        {
                            ["type"] = "TextBlock",
                            ["text"] = score.MetricsAvailable ? $"+{score.DxRating}" : "—",
                            ["weight"] = "Bolder",
                            ["size"] = "Small",
                            ["color"] = "Accent",
                            ["horizontalAlignment"] = "Right",
                            ["spacing"] = "None",
                            ["wrap"] = false,
                        },
                    },
                },
            },
        };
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
