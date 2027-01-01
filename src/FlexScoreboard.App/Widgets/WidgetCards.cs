using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using FlexScoreboard.Core.Models;
using FlexScoreboard.Core.Plugins;

namespace FlexScoreboard.Widgets;

/// <summary>
/// Additional Adaptive Card widgets. Every card reads the same state file as B15 and is
/// rebuilt by the main window's direct UpdateWidget call or the provider refresh signal.
/// </summary>
public static class WidgetCards
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = false,
    };

    private const string Blocks = "▁▂▃▄▅▆▇█";

    public static string BuildProfile(string? widgetSize, B15WidgetState state, int scrollPage = 0)
    {
        var size = B15WidgetCard.NormalizeSize(widgetSize);
        var profile = state.Profile ?? new WidgetProfile(
            state.PlayerName,
            state.Rating,
            0,
            "未设置",
            0,
            "未设置",
            0,
            "未设置",
            null,
            state.UpdatedAt);
        var body = new JsonArray
        {
            Header("PLAYER", "DX Rating", state.Rating.ToString(), size, B15WidgetCard.MaimaiRatingColor(state.Rating), showSubtitle: size != "small"),
        };
        var avatarUrl = profile.AvatarUrl ?? SampleAvatarDataUri();
        body.Add(ColumnSet(new JsonArray
        {
            Column("auto", new JsonArray { Image(avatarUrl, size == "small" ? 32 : 48, $"{profile.Name} 头像") }),
            Column("stretch", new JsonArray
            {
                Text(profile.Name, size == "small" ? "Small" : "Medium", bold: true, wrap: true, maxLines: 2, spacing: "None"),
                Text($"称号 · {profile.Trophy}", "ExtraSmall", subtle: true, wrap: true, maxLines: 1, spacing: "None", color: MaimaiTrophyColor(profile.TrophyColor)),
            }),
        }, "Small"));

        // Two rows of three metrics on medium/large; small cards show one row per page.
        var firstGroupColumns = new JsonArray
        {
            StatColumn("段位", profile.CourseRankName),
            StatColumn("搭档觉醒", profile.Star.ToString()),
            StatColumn("Best 15", state.Best15Total.ToString()),
        };
        var (fcPlain, fcPlus) = ComboCounts(state);
        var fcCombined = fcPlain + fcPlus;
        var secondGroupColumns = new JsonArray
        {
            StatColumn("Best 35", state.Best35Total.ToString()),
            B15WidgetCard.AwardColumn("AP / AP+", state.ApCount),
            B15WidgetCard.AwardColumn("FC / FC+", fcCombined),
        };

        var groups = new[]
        {
            ColumnSet(firstGroupColumns, "Small"),
            ColumnSet(secondGroupColumns, "Small"),
        };
        var pageSize = B15WidgetCard.ProfilePageSize(size);
        var pager = B15WidgetCard.ResolvePage(groups.Length, pageSize, scrollPage);
        foreach (var group in groups.Skip(pager.Page * pageSize).Take(pageSize))
        {
            body.Add(group);
        }

        body.Add(Footer(state, size, $"玩家名片 · {profile.UploadedAt.ToLocalTime():MM-dd HH:mm}"));
        return Wrap(body, pager.Page, pager.Pages);
    }

    public static string BuildB35(string? widgetSize, B15WidgetState state, int scrollPage = 0)
    {
        var size = B15WidgetCard.NormalizeSize(widgetSize);
        var scores = state.Best35 ?? Array.Empty<ChartScore>();
        var pageSize = B15WidgetCard.ListPageSize(size);
        var pager = B15WidgetCard.ResolvePage(scores.Count, pageSize, scrollPage);
        var body = new JsonArray
        {
            Header("BEST 35", "旧版本 DX Rating", state.Best35Total.ToString(), size, B15WidgetCard.MaimaiRatingColor(state.Rating)),
        };
        if (scores.Count == 0)
        {
        body.Add(Text("暂无 Best 35 记录。", "Small", subtle: true, wrap: true));
        }
        else
        {
            var pageStart = pager.Page * pageSize;
            var top = scores.Skip(pageStart).Take(pageSize).ToList();
            for (var i = 0; i < top.Count; i++)
            {
                body.Add(ScoreRow(top[i], $"{pageStart + i + 1:00}", state.IsSampleData, state.ScoreStyle));
            }
        }

        body.Add(Footer(state, size));
        return Wrap(body, pager.Page, pager.Pages);
    }

    public static string BuildOverview(string? widgetSize, B15WidgetState state, int scrollPage = 0)
    {
        // Overview deliberately reports official totals/counts only. It does not contain a
        // single-chart list, so there are no plugin-projected per-chart values to show here.
        var size = B15WidgetCard.NormalizeSize(widgetSize);
        var best15Total = state.Best15Total;
        var best35Total = state.Best35Total;
        var (fcPlain, fcPlus) = ComboCounts(state);
        var body = new JsonArray
        {
            Header("OVERVIEW", "DX Rating / Best 15 / Best 35", state.Rating.ToString(), size, B15WidgetCard.MaimaiRatingColor(state.Rating)),
            ColumnSet(new JsonArray
            {
                StatColumn("Best 15", best15Total.ToString()),
                StatColumn("Best 35", best35Total.ToString()),
                StatColumn("总成绩", state.ScoresTotal.ToString()),
            }, "Small"),
            ColumnSet(new JsonArray
            {
                B15WidgetCard.AwardColumn("AP+", state.ApPlusCount),
                B15WidgetCard.AwardColumn("AP", state.ApExactCount),
                B15WidgetCard.AwardColumn("FC", fcPlain),
                B15WidgetCard.AwardColumn("FC+", fcPlus),
            }, "Small"),
            Footer(state, size, "概览"),
        };
        return Wrap(body, 0, 1);
    }

    public static string BuildAllScores(string? widgetSize, B15WidgetState state, int scrollPage = 0)
    {
        var size = B15WidgetCard.NormalizeSize(widgetSize);
        var rows = (state.Best15 ?? Array.Empty<ChartScore>())
            .Select((score, index) => (Score: score, Label: $"B15 {index + 1:00}"))
            .Concat((state.Best35 ?? Array.Empty<ChartScore>()).Select((score, index) => (Score: score, Label: $"B35 {index + 1:00}")))
            .ToList();
        var pageSize = B15WidgetCard.ListPageSize(size);
        var pager = B15WidgetCard.ResolvePage(rows.Count, pageSize, scrollPage);
        var body = new JsonArray
        {
            Header("ALL SCORES", "Best 15 + Best 35", rows.Count.ToString(), size, B15WidgetCard.MaimaiRatingColor(state.Rating)),
        };
        if (rows.Count == 0)
        {
            body.Add(Text("暂无成绩记录。", "Small", subtle: true, wrap: true));
        }
        else
        {
            foreach (var row in rows.Skip(pager.Page * pageSize).Take(pageSize))
            {
                body.Add(ScoreRow(row.Score, row.Label, state.IsSampleData, state.ScoreStyle));
            }
        }

        body.Add(Footer(state, size, "已收录成绩"));
        return Wrap(body, pager.Page, pager.Pages);
    }

    public static string BuildAp(string? widgetSize, B15WidgetState state, int scrollPage = 0)
    {
        var size = B15WidgetCard.NormalizeSize(widgetSize);
        var scores = state.ApScores ?? Array.Empty<ChartScore>();
        var pageSize = B15WidgetCard.ListPageSize(size);
        var pager = B15WidgetCard.ResolvePage(scores.Count, pageSize, scrollPage);
        var body = new JsonArray
        {
            Header("AP", "ALL PERFECT", state.ApCount.ToString(), size),
            ColumnSet(new JsonArray
            {
                B15WidgetCard.AwardColumn("AP+", state.ApPlusCount),
                B15WidgetCard.AwardColumn("AP", state.ApExactCount),
                B15WidgetCard.AwardColumn("总计", state.ApCount),
            }, "Small"),
        };
        if (scores.Count == 0)
        {
            body.Add(Text("暂无 AP 谱面记录。", "Small", subtle: true, wrap: true));
        }
        else
        {
            var pageStart = pager.Page * pageSize;
            var pageRows = scores.Skip(pageStart).Take(pageSize).ToList();
            for (var i = 0; i < pageRows.Count; i++)
            {
                body.Add(ScoreRow(pageRows[i], $"{pageStart + i + 1:00}", state.IsSampleData, state.ScoreStyle));
            }
        }

        body.Add(Footer(state, size, "AP 谱面"));
        return Wrap(body, pager.Page, pager.Pages);
    }

    public static string BuildFc(string? widgetSize, B15WidgetState state, int scrollPage = 0)
    {
        var size = B15WidgetCard.NormalizeSize(widgetSize);
        var scores = (state.FcScores ?? Array.Empty<ChartScore>())
            .Where(score => score.Fc is FcType.Fc or FcType.FcPlus)
            .ToList();
        var fcCount = scores.Count(score => score.Fc == FcType.Fc);
        var fcPlusCount = scores.Count(score => score.Fc == FcType.FcPlus);
        var pageSize = B15WidgetCard.ListPageSize(size);
        var pager = B15WidgetCard.ResolvePage(scores.Count, pageSize, scrollPage);
        var body = new JsonArray
        {
            Header("FC", "FULL COMBO", scores.Count.ToString(), size),
            ColumnSet(new JsonArray
            {
                B15WidgetCard.AwardColumn("FC+", fcPlusCount),
                B15WidgetCard.AwardColumn("FC", fcCount),
                B15WidgetCard.AwardColumn("总计", scores.Count),
            }, "Small"),
        };
        if (scores.Count == 0)
        {
            body.Add(Text("暂无 FC / FC+ 谱面记录。", "Small", subtle: true, wrap: true));
        }
        else
        {
            var pageStart = pager.Page * pageSize;
            var pageRows = scores.Skip(pageStart).Take(pageSize).ToList();
            for (var i = 0; i < pageRows.Count; i++)
            {
                body.Add(ScoreRow(pageRows[i], $"{pageStart + i + 1:00}", state.IsSampleData, state.ScoreStyle));
            }
        }

        body.Add(Footer(state, size, "FC 谱面"));
        return Wrap(body, pager.Page, pager.Pages);
    }

    public static string BuildCollections(string? widgetSize, B15WidgetState state, int scrollPage = 0)
    {
        var size = B15WidgetCard.NormalizeSize(widgetSize);
        var body = new JsonArray
        {
            Header("COLLECTIONS", "称号 / 头像 / 姓名框 / 背景", "—", size),
            Text("收藏品页包含称号、头像、姓名框与背景。", "Small", wrap: true),
            Text("小组件不保存收藏品数据，请打开 Flex 查分板查看。", "ExtraSmall", subtle: true, wrap: true),
            Footer(state, size, "收藏品"),
        };
        return Wrap(body, 0, 1);
    }

    public static string BuildRecent(string? widgetSize, B15WidgetState state, int scrollPage = 0)
    {
        var size = B15WidgetCard.NormalizeSize(widgetSize);
        var recents = state.Recents ?? Array.Empty<PlayedChart>();
        var pageSize = B15WidgetCard.RecentPageSize(size);
        var pager = B15WidgetCard.ResolvePage(recents.Count, pageSize, scrollPage);
        var recentTotal = state.RecentsTotal > 0 ? state.RecentsTotal : recents.Count;
        var body = new JsonArray { Header("RECENT", "最近游玩", $"{recentTotal} 首", size) };
        if (recents.Count == 0)
        {
        body.Add(Text("暂无最近游玩记录。", "Small", subtle: true, wrap: true));
        }
        else
        {
            foreach (var played in recents.Skip(pager.Page * pageSize).Take(pageSize))
            {
                body.Add(RecentRow(played, state.IsSampleData, state.ScoreStyle));
            }
        }

        body.Add(Footer(state, size));
        return Wrap(body, pager.Page, pager.Pages);
    }

    public static string BuildApFc(string? widgetSize, B15WidgetState state, int scrollPage = 0)
    {
        var size = B15WidgetCard.NormalizeSize(widgetSize);
        var apTotal = state.ApCount;
        var apPlus = state.ApPlusCount;
        var apExact = state.ApExactCount;
        var fcTotal = state.FcCount;
        var (fcPlain, fcPlus) = ComboCounts(state);
        var fcOnly = fcPlain + fcPlus;
        var apScores = state.ApScores ?? Array.Empty<ChartScore>();
        var pageSize = B15WidgetCard.DetailPageSize(size);
        // Small keeps only the four stats; track details live on medium/large.
        var pager = B15WidgetCard.ResolvePage(size == "small" ? 0 : apScores.Count, pageSize, scrollPage);
        var body = new JsonArray { Header("AP / FC", "AP / FC 成就统计", apTotal.ToString(), size) };
        body.Add(ColumnSet(new JsonArray
        {
            B15WidgetCard.AwardColumn("AP+", apPlus),
            B15WidgetCard.AwardColumn("AP", apExact),
            B15WidgetCard.AwardColumn("FC / FC+", fcOnly),
            B15WidgetCard.AwardColumn("全连总计", fcTotal),
        }, "Small"));
        if (size != "small" && apScores.Count > 0)
        {
            body.Add(Text("最高 AP 谱面", "ExtraSmall", subtle: true, bold: true, spacing: "Small"));
            var pageStart = pager.Page * pageSize;
            var rank = pageStart + 1;
            foreach (var score in apScores.Skip(pageStart).Take(pageSize))
            {
                body.Add(ScoreRow(score, $"{rank++:00}", state.IsSampleData, state.ScoreStyle));
            }
        }

        body.Add(Footer(state, size));
        return Wrap(body, pager.Page, pager.Pages);
    }

    public static string BuildSelection(string? widgetSize, B15WidgetState state, int scrollPage = 0)
    {
        var size = B15WidgetCard.NormalizeSize(widgetSize);
        var dx = state.DxSelections ?? Array.Empty<ChartScore>();
        var standard = state.StandardSelections ?? Array.Empty<ChartScore>();
        var rows = dx.Select((score, index) => (Score: score, Label: $"DX {index + 1:00}"))
            .Concat(standard.Select((score, index) => (Score: score, Label: $"旧 {index + 1:00}")))
            .ToList();
        var pageSize = B15WidgetCard.ListPageSize(size);
        var pager = B15WidgetCard.ResolvePage(rows.Count, pageSize, scrollPage);
        var body = new JsonArray { Header("SELECTION 10", "候选评分对象", string.Empty, size) };
        if (rows.Count == 0)
        {
        body.Add(Text("暂无 Selection 10 记录。", "Small", subtle: true, wrap: true));
        }
        else
        {
            foreach (var row in rows.Skip(pager.Page * pageSize).Take(pageSize))
            {
                body.Add(ScoreRow(row.Score, row.Label, state.IsSampleData, state.ScoreStyle, includeType: false));
            }
        }

        body.Add(Footer(state, size));
        return Wrap(body, pager.Page, pager.Pages);
    }

    public static string BuildTrend(string? widgetSize, B15WidgetState state, int scrollPage = 0)
    {
        var size = B15WidgetCard.NormalizeSize(widgetSize);
        var points = state.RatingTrend ?? Array.Empty<RatingTrendPoint>();
        var pageSize = B15WidgetCard.TimelinePageSize(size);
        var pager = B15WidgetCard.ResolvePage(points.Count, pageSize, scrollPage);
        var body = new JsonArray
        {
            Header("RATING TREND", "Rating 趋势", state.Rating.ToString(), size, B15WidgetCard.MaimaiRatingColor(state.Rating)),
        };
        if (points.Count == 0)
        {
        body.Add(Text("暂无 Rating 趋势记录。", "Small", subtle: true, wrap: true));
        }
        else
        {
            var ordered = points.OrderBy(point => point.Date, StringComparer.Ordinal).ToList();
            var latest = ordered[^1];
            var earliest = ordered[0];
            var delta = latest.Total - earliest.Total;
            if (size != "small")
            {
                body.Add(Text(
                    $"{ShortDate(earliest.Date)} → {ShortDate(latest.Date)} · {ordered.Count} 个记录点 · 变化 {Signed(delta)}",
                    "ExtraSmall",
                    subtle: true,
                    wrap: true));
                if (ordered.Count >= 2)
                {
                    var sparkline = BuildSparkline(ordered.Select(point => point.Total).TakeLast(14).ToList());
                    body.Add(Text(sparkline, "Medium", color: "Accent", wrap: false, spacing: "Small"));
                }
            }

            // Newest first; the delta of each point is computed against the previous chronological point.
            var rows = new List<(string Date, int Total, string Delta, int Change)>();
            for (var i = ordered.Count - 1; i >= 0; i--)
            {
                var point = ordered[i];
                var change = i > 0 ? point.Total - ordered[i - 1].Total : 0;
                rows.Add((ShortDate(point.Date), point.Total, i > 0 ? Signed(change) : "起点", change));
            }

            foreach (var row in rows.Skip(pager.Page * pageSize).Take(pageSize))
            {
                body.Add(TrendRow(row.Date, row.Total, row.Delta, row.Change));
            }
        }

        body.Add(Footer(state, size));
        return Wrap(body, pager.Page, pager.Pages);
    }

    public static string BuildHeatmap(string? widgetSize, B15WidgetState state, int scrollPage = 0)
    {
        var size = B15WidgetCard.NormalizeSize(widgetSize);
        var days = state.UploadHeatmap ?? Array.Empty<UploadHeatmapDay>();
        var active = days
            .Where(day => day.Count > 0 && !string.IsNullOrWhiteSpace(day.Date))
            .OrderBy(day => day.Date, StringComparer.Ordinal)
            .ToList();
        var totalUploads = active.Sum(day => day.Count);
        var activeDays = active.Count;
        var pageSize = B15WidgetCard.TimelinePageSize(size);
        var pager = B15WidgetCard.ResolvePage(active.Count, pageSize, scrollPage);
        var body = new JsonArray { Header("UPLOAD HEATMAP", "成绩上传活跃", totalUploads.ToString(), size) };
        if (active.Count == 0)
        {
        body.Add(Text("暂无上传热力记录。", "Small", subtle: true, wrap: true));
        }
        else
        {
            var maxCount = Math.Max(1, active.Max(day => day.Count));
            if (size != "small")
            {
                var streak = LongestStreak(active.Select(day => day.Date));
                body.Add(ColumnSet(new JsonArray
                {
                    StatColumn("活跃天数", activeDays.ToString()),
                    StatColumn("最长连续", $"{streak} 天"),
                    StatColumn("单日最多", $"{maxCount} 次"),
                }, "Small"));
                body.Add(Text("最近活跃日期 · 色块越长上传越多", "ExtraSmall", subtle: true, wrap: true, spacing: "Small"));
            }

            foreach (var day in active.AsEnumerable().Reverse().Skip(pager.Page * pageSize).Take(pageSize))
            {
                var blocks = Math.Clamp((int)Math.Ceiling(day.Count / (double)maxCount * 10), 1, 10);
                body.Add(HeatDateRow(ShortDate(day.Date), new string('▇', blocks), day.Count));
            }
        }

        body.Add(Footer(state, size, "上传活跃，不等于游玩次数"));
        return Wrap(body, pager.Page, pager.Pages);
    }

    public static string BuildSong(string? widgetSize, B15WidgetState state, int scrollPage = 0)
    {
        var size = B15WidgetCard.NormalizeSize(widgetSize);
        var progress = state.FeaturedSongProgress;
        if (progress is null)
        {
            var emptyBody = new JsonArray
            {
                Header("SONG FOCUS", "聚焦曲目", "—", size),
                Text("暂无聚焦曲目可展示。", "Small", subtle: true, wrap: true),
                Footer(state, size),
            };
            return Wrap(emptyBody, 0, 1);
        }

        var chart = progress.Chart;
        var value = chart.MetricsAvailable ? $"+{chart.DxRating}" : "—";
        var chartStyle = chart.MetricsAvailable ? state.ScoreStyle : null;
        var body = new JsonArray
        {
            Header(
                "SONG FOCUS",
                "聚焦曲目",
                value,
                size,
                B15WidgetCard.AdaptiveColor(chartStyle?.RatingColor)
                    ?? (chart.MetricsAvailable ? B15WidgetCard.MaimaiRatingColor(state.Rating) : null),
                valueBackground: chartStyle?.RatingBackground),
        };
        body.Add(ScoreRow(chart, "单曲", state.IsSampleData, state.ScoreStyle, showRank: false));
        var history = progress.History.OrderBy(entry => entry.PlayedAt).ToList();
        var pageSize = B15WidgetCard.DetailPageSize(size);
        var isSmall = size == "small";
        var pager = B15WidgetCard.ResolvePage(isSmall ? history.Count : (history.Count > 1 ? history.Count : 0), pageSize, scrollPage);
        if (isSmall)
        {
            // Compact small layout: no upload summary/explanation, one history row per page.
            foreach (var entry in history.AsEnumerable().Reverse().Skip(pager.Page * pageSize).Take(pageSize))
            {
                body.Add(Text($"{TimeLabel(entry.PlayedAt)} · {entry.Chart.Achievements:0.0000}%", "ExtraSmall", wrap: false));
            }
        }
        else if (history.Count == 0)
        {
        body.Add(Text("暂无上传历史记录。", "ExtraSmall", subtle: true, wrap: true));
        }
        else if (history.Count == 1)
        {
            body.Add(Text($"上传 1 次 · 最近 {TimeLabel(history[0].PlayedAt)}", "ExtraSmall", subtle: true, wrap: true));
        }
        else
        {
            var first = history[0].Chart.Achievements;
            var last = history[^1].Chart.Achievements;
            var delta = last - first;
            body.Add(Text(
                $"上传 {history.Count} 次 · {first:0.00}% → {last:0.00}% · {Signed(delta, "0.00")}%",
                "ExtraSmall",
                subtle: true,
                wrap: true));
            // Newest upload first; every history entry is reachable across pages.
            foreach (var entry in history.AsEnumerable().Reverse().Skip(pager.Page * pageSize).Take(pageSize))
            {
                body.Add(Text($"{TimeLabel(entry.PlayedAt)} · {entry.Chart.Achievements:0.0000}%", "ExtraSmall", wrap: false));
            }
        }

        body.Add(Footer(state, size));
        return Wrap(body, pager.Page, pager.Pages);
    }

    private static JsonObject Header(string title, string subtitle, string value, string widgetSize, string? valueColor = null, bool showSubtitle = true, string? valueBackground = null)
    {
        var leftItems = new JsonArray
        {
            Text(title, widgetSize == "small" ? "Medium" : "Large", bold: true, color: "Accent", wrap: false, spacing: "None"),
        };
        if (showSubtitle && widgetSize != "small")
        {
            leftItems.Add(Text(subtitle, "ExtraSmall", subtle: true, wrap: false, spacing: "None"));
        }

        return new JsonObject
        {
            ["type"] = "ColumnSet",
            ["spacing"] = "None",
            ["columns"] = HeaderColumns(leftItems, value, widgetSize, valueColor, valueBackground),
        };
    }

    private static JsonArray HeaderColumns(JsonArray leftItems, string value, string widgetSize, string? valueColor, string? valueBackground = null)
    {
        var columns = new JsonArray { Column("stretch", leftItems) };
        if (!string.IsNullOrWhiteSpace(value))
        {
            var valueBlock = Text(value, widgetSize == "small" ? "Medium" : "Large", bold: true, alignRight: true, wrap: false, spacing: "None", color: valueColor);
            columns.Add(Column("auto", new JsonArray
            {
                B15WidgetCard.ApplyRatingBackground(valueBlock, valueBackground),
            }));
        }

        return columns;
    }

    /// <summary>Maps a maimai trophy color name (lxns trophy.color) to the closest Adaptive Card color.</summary>
    private static string MaimaiTrophyColor(string? trophyColor) => (trophyColor ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "bronze" => "Warning",
        "silver" => "Default",
        "gold" => "Warning",
        "rainbow" => "Good",
        _ => "Default", // Normal, null, or an unknown value
    };

    private static JsonObject ScoreRow(ChartScore score, string leading, bool isSampleData, NativeScoreStyle? style = null, bool includeType = false, bool showRank = true)
    {
        var rowStyle = score.MetricsAvailable ? style : null;
        var difficultyText = (includeType ? $"{score.Type.ToDisplayName()} · " : string.Empty)
            + $"{DifficultyShort(score.Difficulty)} {score.Level}";
        var scoreText = score.MetricsAvailable ? $"{score.Achievements:0.00}%" : "—";
        var scoreColor = B15WidgetCard.AdaptiveColor(rowStyle?.AchievementColor)
            ?? (score.MetricsAvailable ? B15WidgetCard.MaimaiAchievementColor(score.Achievements) : null);
        var metaLine = B15WidgetCard.ScoreMetaLine(
            difficultyText,
            B15WidgetCard.MaimaiDifficultyColor(score.Difficulty),
            scoreText,
            scoreColor, score.MetricsAvailable ? score.Fc.ToBadgeText() : "");
        var title = showRank ? $"{leading}  {score.Title}" : score.Title;
        var ratingText = score.MetricsAvailable ? $"+{score.DxRating}" : "—";
        var ratingBlock = Text(ratingText, "Small", bold: true, color: B15WidgetCard.AdaptiveColor(rowStyle?.RatingColor) ?? "Accent", alignRight: true, wrap: false, spacing: "None");
        return ColumnSet(new JsonArray
        {
            Column("auto", new JsonArray { Image(CoverSource(score, isSampleData), 40, score.Title + (isSampleData ? " 占位曲绘" : " 曲绘")) }, center: true),
            Column("stretch", new JsonArray
            {
                Text(title, "Small", bold: true, wrap: false, maxLines: 1, spacing: "None"),
                metaLine,
            }, center: true),
            Column("auto", new JsonArray
            {
                B15WidgetCard.ApplyRatingBackground(ratingBlock, rowStyle?.RatingBackground),
            }, center: true),
        }, "Small");
    }

    private static JsonObject RecentRow(PlayedChart played, bool isSampleData, NativeScoreStyle? style = null)
    {
        var score = played.Chart;
        var rowStyle = score.MetricsAvailable ? style : null;
        var scoreText = score.MetricsAvailable ? $"{score.Achievements:0.00}%" : "—";
        var scoreColor = B15WidgetCard.AdaptiveColor(rowStyle?.AchievementColor)
            ?? (score.MetricsAvailable ? B15WidgetCard.MaimaiAchievementColor(score.Achievements) : null);
        var metaLine = B15WidgetCard.ScoreMetaLine(
            $"{DifficultyShort(score.Difficulty)} {score.Level}",
            B15WidgetCard.MaimaiDifficultyColor(score.Difficulty),
            scoreText,
            scoreColor, score.MetricsAvailable ? score.Fc.ToBadgeText() : "");
        return ColumnSet(new JsonArray
        {
            Column("auto", new JsonArray { Image(CoverSource(score, isSampleData), 40, score.Title + (isSampleData ? " 占位曲绘" : " 曲绘")) }, center: true),
            Column("stretch", new JsonArray
            {
                Text(score.Title, "Small", bold: true, wrap: false, maxLines: 1, spacing: "None"),
                metaLine,
            }, center: true),
            Column("auto", new JsonArray
            {
                Text(RecentTimeLabel(played.PlayedAt), "ExtraSmall", subtle: true, alignRight: true, wrap: false, spacing: "None"),
            }, center: true),
        }, "Small");
    }

    private static JsonObject TrendRow(string date, int total, string delta, int deltaValue)
    {
        var color = deltaValue > 0 ? "Good" : deltaValue < 0 ? "Attention" : null;
        var deltaBlock = Text(delta, "ExtraSmall", subtle: color is null, wrap: false, spacing: "None", alignRight: true);
        if (color is not null) deltaBlock["color"] = color;
        return ColumnSet(new JsonArray
        {
            Column("auto", new JsonArray { Text(date, "ExtraSmall", subtle: true, wrap: false, spacing: "None") }, center: true),
            Column("stretch", new JsonArray { Text(total.ToString(), "Small", bold: true, wrap: false, spacing: "None") }, center: true),
            Column("auto", new JsonArray { deltaBlock }, center: true),
        }, "None");
    }

    private static JsonObject HeatDateRow(string date, string bar, int count)
    {
        return ColumnSet(new JsonArray
        {
            Column("auto", new JsonArray { Text(date, "ExtraSmall", subtle: true, wrap: false, spacing: "None") }, center: true),
            Column("stretch", new JsonArray { Text(bar, "Small", color: "Accent", wrap: false, spacing: "None") }, center: true),
            Column("auto", new JsonArray { Text($"{count} 次", "ExtraSmall", subtle: true, wrap: false, spacing: "None", alignRight: true) }, center: true),
        }, "None");
    }

    private static JsonObject StatColumn(string caption, string value, string? valueColor = null)
    {
        return Column("stretch", new JsonArray
        {
            Text(value, "Small", bold: true, wrap: true, maxLines: 1, spacing: "None", color: valueColor),
            Text(caption, "ExtraSmall", subtle: true, wrap: true, maxLines: 1, spacing: "None"),
        });
    }

    private static JsonObject Footer(B15WidgetState state, string size, string? suffix = null)
    {
        var source = state.PlayerName;
        var text = string.IsNullOrWhiteSpace(suffix) ? source : $"{source} · {suffix}";
        return Text(text, "ExtraSmall", subtle: true, wrap: true, spacing: "Small");
    }

    private static JsonObject ColumnSet(JsonArray columns, string spacing)
    {
        return new JsonObject
        {
            ["type"] = "ColumnSet",
            ["spacing"] = spacing,
            ["columns"] = columns,
        };
    }

    private static JsonObject Column(string width, JsonArray items, bool center = false)
    {
        var column = new JsonObject
        {
            ["type"] = "Column",
            ["width"] = width,
            ["items"] = items,
        };
        if (center) column["verticalContentAlignment"] = "Center";
        return column;
    }

    private static JsonObject Image(string url, int pixels, string alt)
    {
        return new JsonObject
        {
            ["type"] = "Image",
            ["url"] = url,
            ["width"] = $"{pixels}px",
            ["height"] = $"{pixels}px",
            ["altText"] = alt,
        };
    }

    private static JsonObject Text(
        string text,
        string size = "Small",
        bool subtle = false,
        bool bold = false,
        bool wrap = true,
        bool alignRight = false,
        string? color = null,
        string? spacing = null,
        int? maxLines = null)
    {
        var block = new JsonObject
        {
            ["type"] = "TextBlock",
            ["text"] = text,
            ["size"] = size,
            ["wrap"] = wrap,
        };
        if (subtle) block["isSubtle"] = true;
        if (bold) block["weight"] = "Bolder";
        if (alignRight) block["horizontalAlignment"] = "Right";
        if (color is not null) block["color"] = color;
        if (spacing is not null) block["spacing"] = spacing;
        if (maxLines is not null) block["maxLines"] = maxLines;
        return block;
    }

    private static string Wrap(JsonArray body, int page, int pages) =>
        B15WidgetCard.WrapCard(body, page, pages, SerializerOptions);

    private static string DifficultyShort(ChartDifficulty difficulty) => difficulty switch
    {
        ChartDifficulty.Basic => "BASIC",
        ChartDifficulty.Advanced => "ADV",
        ChartDifficulty.Expert => "EXP",
        ChartDifficulty.Master => "MAS",
        ChartDifficulty.ReMaster => "Re:M",
        _ => difficulty.ToShortCode(),
    };

    // The AP and FC pools can be refreshed separately. Only subtract AP for legacy count-only snapshots.
    private static (int Plain, int Plus) ComboCounts(B15WidgetState state)
    {
        if (state.FcScores is { } scores)
            return (scores.Count(score => score.Fc == FcType.Fc), scores.Count(score => score.Fc == FcType.FcPlus));
        return (Math.Max(0, state.FcCount - state.ApCount - state.FcPlusCount), state.FcPlusCount);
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
            var path = Path.Combine(AppContext.BaseDirectory, "Assets", "WidgetCovers", $"widget_cover_{score.SongId}.png");
            return "data:image/png;base64," + Convert.ToBase64String(File.ReadAllBytes(path));
        }
        catch
        {
            return $"https://assets2.lxns.net/maimai/jacket/{score.SongId}.png";
        }
    }

    private static string SampleAvatarDataUri()
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "ProviderAssets", "B15_Icon.png");
            return "data:image/png;base64," + Convert.ToBase64String(File.ReadAllBytes(path));
        }
        catch
        {
            return string.Empty;
        }
    }

    private static string TimeLabel(DateTimeOffset time)
    {
        if (time.Year < 2000) return "时间未知";
        return time.ToLocalTime().ToString("MM-dd HH:mm");
    }

    private static string RecentTimeLabel(DateTimeOffset time)
    {
        if (time.Year < 2000) return "时间未知";
        var local = time.ToLocalTime();
        return local.Date == DateTime.Today ? local.ToString("HH:mm") : local.ToString("MM-dd");
    }

    private static string ShortDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "—";
        return DateTime.TryParse(value, out var parsed) ? parsed.ToString("MM-dd") : value;
    }

    private static string Signed(int value) => value > 0 ? $"+{value}" : value.ToString();

    private static string Signed(double value, string format) => value > 0 ? $"+{value.ToString(format)}" : value.ToString(format);

    private static string BuildSparkline(IReadOnlyList<int> values)
    {
        if (values.Count == 0) return string.Empty;
        var min = values.Min();
        var max = values.Max();
        if (max == min) return new string(Blocks[3], values.Count);
        var chars = new char[values.Count];
        for (var i = 0; i < values.Count; i++)
        {
            var index = (int)Math.Round((values[i] - min) / (double)(max - min) * (Blocks.Length - 1));
            chars[i] = Blocks[Math.Clamp(index, 0, Blocks.Length - 1)];
        }

        return new string(chars);
    }

    private static int LongestStreak(IEnumerable<string> dates)
    {
        var parsed = dates
            .Select(date => DateTime.TryParse(date, out var value) ? value.Date : (DateTime?)null)
            .Where(date => date.HasValue)
            .Select(date => date!.Value)
            .Distinct()
            .OrderBy(date => date)
            .ToList();
        var longest = 0;
        var current = 0;
        DateTime? previous = null;
        foreach (var date in parsed)
        {
            current = previous.HasValue && (date - previous.Value).Days == 1 ? current + 1 : 1;
            longest = Math.Max(longest, current);
            previous = date;
        }

        return longest;
    }
}
