using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using FlexScoreboard.Core.Models;
using FlexScoreboard.Core.Plugins;

namespace FlexScoreboard.Widgets;

/// <summary>Adaptive Card widgets for CHUNITHM (中二节奏).</summary>
public static class ChuniWidgetCards
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = false,
    };

    private const string Blocks = "▁▂▃▄▅▆▇█";

    public static string BuildProfile(string? widgetSize, ChuniWidgetState state, int scrollPage = 0)
    {
        var size = B15WidgetCard.NormalizeSize(widgetSize);
        var profile = state.Profile ?? new ChuniPlayerProfile(
            state.PlayerName, 0, state.Rating, "normal", 0, 0, 0, 0, 0, 0, 0, 0, 0, "未设置", 0, 0, null, state.UpdatedAt);
        var body = new JsonArray { Header("PLAYER", "CHUNITHM Rating", state.Rating.ToString("0.00"), size, ChuniRatingColor(state.Rating), showSubtitle: size != "small") };
        var avatar = profile.AvatarUrl ?? SampleGameIcon();
        body.Add(ColumnSet(new JsonArray
        {
            Column("auto", new JsonArray { Image(avatar, size == "small" ? 32 : 48, $"{profile.Name} 头像") }),
            Column("stretch", new JsonArray
            {
                Text(profile.Name, size == "small" ? "Small" : "Medium", bold: true, wrap: true, maxLines: 2, spacing: "None"),
                Text($"称号 · {profile.Trophy}", "ExtraSmall", subtle: true, wrap: true, maxLines: 1, spacing: "None", color: ChuniTrophyColor(profile.TrophyColor)),
            }),
        }, "Small"));

        // Two rows of three metrics on medium/large; small cards show one row per page.
        var secondGroupColumns = new JsonArray
        {
            StatColumn("总游玩次数", profile.TotalPlayCount.ToString()),
            StatColumn("角色等级", profile.CharacterLevel > 0 ? $"Lv.{profile.CharacterLevel}" : "—"),
            StatColumn("OP", profile.OverPower.ToString("0.0")),
        };

        var groups = new[]
        {
            ColumnSet(new JsonArray
            {
                StatColumn("等级", $"Lv.{profile.Level}"),
                StatColumn("CLASS 段位", profile.ClassBase.ToString()),
                StatColumn("CLASS 勋章", profile.ClassMedal.ToString()),
            }, "Small"),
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

    public static string BuildBest30(string? widgetSize, ChuniWidgetState state, int scrollPage = 0) =>
        BuildRatingList(widgetSize, state, state.Best30, "BEST 30", "旧版本平均 Rating", "Best 30", ChuniRating.BestFrame, state.Best30Average, scrollPage);

    public static string BuildNew20(string? widgetSize, ChuniWidgetState state, int scrollPage = 0) =>
        BuildRatingList(widgetSize, state, state.New20, "NEW 20", "当前版本平均 Rating", "New 20", ChuniRating.NewFrame, state.New20Average, scrollPage);

    public static string BuildOverview(string? widgetSize, ChuniWidgetState state, int scrollPage = 0)
    {
        // Overview deliberately reports official totals/counts only. It does not contain a
        // single-chart list, so there are no plugin-projected per-chart values to show here.
        var size = B15WidgetCard.NormalizeSize(widgetSize);
        var best30Average = state.Best30Average ?? ChuniRating.FrameAverage(state.Best30 ?? Array.Empty<ChuniChartScore>(), ChuniRating.BestFrame);
        var new20Average = state.New20Average ?? ChuniRating.FrameAverage(state.New20 ?? Array.Empty<ChuniChartScore>(), ChuniRating.NewFrame);
        var body = new JsonArray
        {
            Header("OVERVIEW", "Rating / Best 30 / New 20", state.Rating.ToString("0.00"), size, ChuniRatingColor(state.Rating)),
            ColumnSet(new JsonArray
            {
                StatColumn("Best 30", best30Average.ToString("0.00")),
                StatColumn("New 20", new20Average.ToString("0.00")),
                StatColumn("总成绩", state.ScoresTotal.ToString()),
            }, "Small"),
            ColumnSet(new JsonArray
            {
                B15WidgetCard.AwardColumn("AJC", state.AjcCount),
                B15WidgetCard.AwardColumn("AJ", state.AjCount),
                B15WidgetCard.AwardColumn("FC", state.FcOnlyCount),
                B15WidgetCard.AwardColumn("CHAIN", state.FullChainCount),
            }, "Small"),
            Footer(state, size, "概览"),
        };
        return Wrap(body, 0, 1);
    }

    public static string BuildAllScores(string? widgetSize, ChuniWidgetState state, int scrollPage = 0)
    {
        var size = B15WidgetCard.NormalizeSize(widgetSize);
        var rows = (state.Best30 ?? Array.Empty<ChuniChartScore>())
            .Select((score, index) => (Score: score, Label: $"B30 {index + 1:00}"))
            .Concat((state.New20 ?? Array.Empty<ChuniChartScore>()).Select((score, index) => (Score: score, Label: $"N20 {index + 1:00}")))
            .Concat((state.Selections ?? Array.Empty<ChuniChartScore>()).Select((score, index) => (Score: score, Label: $"SEL {index + 1:00}")))
            .ToList();
        var pageSize = B15WidgetCard.ListPageSize(size);
        var pager = B15WidgetCard.ResolvePage(rows.Count, pageSize, scrollPage);
        var body = new JsonArray
        {
            Header("ALL SCORES", "Best 30 + New 20 + Selection", rows.Count.ToString(), size, ChuniRatingColor(state.Rating)),
        };
        if (rows.Count == 0)
        {
            body.Add(Text("暂无成绩记录。", "Small", subtle: true, wrap: true));
        }
        else
        {
            foreach (var row in rows.Skip(pager.Page * pageSize).Take(pageSize))
            {
                body.Add(ChuniScoreRow(row.Score, row.Label, state.IsSampleData, state.ScoreStyle));
            }
        }

        body.Add(Footer(state, size, "已收录成绩"));
        return Wrap(body, pager.Page, pager.Pages);
    }

    public static string BuildAj(string? widgetSize, ChuniWidgetState state, int scrollPage = 0)
    {
        var size = B15WidgetCard.NormalizeSize(widgetSize);
        var scores = (state.Best30 ?? Array.Empty<ChuniChartScore>())
            .Concat(state.New20 ?? Array.Empty<ChuniChartScore>())
            .Where(score => OfficialText.ChuniCombo(score.FullCombo) is "AJC" or "AJ")
            .GroupBy(score => (score.SongId, score.DifficultyIndex))
            .Select(group => group.First())
            .ToList();
        var pageSize = B15WidgetCard.ListPageSize(size);
        var pager = B15WidgetCard.ResolvePage(scores.Count, pageSize, scrollPage);
        var body = new JsonArray
        {
            Header("AJ", "全库统计 · 列表限 B30 / N20", (state.AjcCount + state.AjCount).ToString(), size),
            ColumnSet(new JsonArray
            {
                B15WidgetCard.AwardColumn("AJC", state.AjcCount),
                B15WidgetCard.AwardColumn("AJ", state.AjCount),
                B15WidgetCard.AwardColumn("总计", (state.AjcCount + state.AjCount)),
            }, "Small"),
        };
        if (scores.Count == 0)
        {
            body.Add(Text("Best 30 / New 20 暂无 AJ 谱面。", "Small", subtle: true, wrap: true));
        }
        else
        {
            var pageStart = pager.Page * pageSize;
            var pageRows = scores.Skip(pageStart).Take(pageSize).ToList();
            for (var i = 0; i < pageRows.Count; i++)
            {
                body.Add(ChuniScoreRow(pageRows[i], $"{pageStart + i + 1:00}", state.IsSampleData, state.ScoreStyle));
            }
        }

        body.Add(Footer(state, size, "AJ 谱面"));
        return Wrap(body, pager.Page, pager.Pages);
    }

    public static string BuildFc(string? widgetSize, ChuniWidgetState state, int scrollPage = 0)
    {
        var size = B15WidgetCard.NormalizeSize(widgetSize);
        var scores = (state.Best30 ?? Array.Empty<ChuniChartScore>())
            .Concat(state.New20 ?? Array.Empty<ChuniChartScore>())
            .Where(score => OfficialText.ChuniCombo(score.FullCombo) == "FC")
            .GroupBy(score => (score.SongId, score.DifficultyIndex))
            .Select(group => group.First())
            .ToList();
        var fullChainCount = scores.Count(score => !string.IsNullOrWhiteSpace(score.FullChain));
        var pageSize = B15WidgetCard.ListPageSize(size);
        var pager = B15WidgetCard.ResolvePage(scores.Count, pageSize, scrollPage);
        var body = new JsonArray
        {
            Header("FC", "Best 30 / New 20", scores.Count.ToString(), size),
            ColumnSet(new JsonArray
            {
                B15WidgetCard.AwardColumn("CHAIN", fullChainCount),
                B15WidgetCard.AwardColumn("无 CHAIN", (scores.Count - fullChainCount)),
                B15WidgetCard.AwardColumn("FC", scores.Count),
            }, "Small"),
        };
        if (scores.Count == 0)
        {
            body.Add(Text("Best 30 / New 20 暂无 FC 谱面。", "Small", subtle: true, wrap: true));
        }
        else
        {
            var pageStart = pager.Page * pageSize;
            var pageRows = scores.Skip(pageStart).Take(pageSize).ToList();
            for (var i = 0; i < pageRows.Count; i++)
            {
                body.Add(ChuniScoreRow(pageRows[i], $"{pageStart + i + 1:00}", state.IsSampleData, state.ScoreStyle));
            }
        }

        body.Add(Footer(state, size, "FC 谱面"));
        return Wrap(body, pager.Page, pager.Pages);
    }

    public static string BuildCollections(string? widgetSize, ChuniWidgetState state, int scrollPage = 0)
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

    private static string BuildRatingList(
        string? widgetSize,
        ChuniWidgetState state,
        IReadOnlyList<ChuniChartScore>? scores,
        string title,
        string subtitle,
        string emptyLabel,
        int frameSize,
        double? officialAverage,
        int scrollPage)
    {
        var size = B15WidgetCard.NormalizeSize(widgetSize);
        var list = scores ?? Array.Empty<ChuniChartScore>();
        // The title average is always the official frame average captured from the original
        // official list. Only the fallback for legacy states without the stored average looks
        // at the list; rows below use the projected display ratings and order.
        var avg = officialAverage ?? ChuniRating.FrameAverage(list, frameSize);
        var pageSize = B15WidgetCard.ListPageSize(size);
        var pager = B15WidgetCard.ResolvePage(list.Count, pageSize, scrollPage);
        // The average is the displayed value, but the color follows the player's overall Rating
        // so every card for the same player uses the same Rating tier color.
        var body = new JsonArray { Header(title, subtitle, avg.ToString("0.00"), size, ChuniRatingColor(state.Rating)) };
        if (list.Count == 0)
        {
            body.Add(Text($"暂无 {emptyLabel} 记录。", "Small", subtle: true, wrap: true));
        }
        else
        {
            var pageStart = pager.Page * pageSize;
            var pageRows = list.Skip(pageStart).Take(pageSize).ToList();
            for (var i = 0; i < pageRows.Count; i++)
            {
                body.Add(ChuniScoreRow(pageRows[i], $"{pageStart + i + 1:00}", state.IsSampleData, state.ScoreStyle));
            }
        }

        body.Add(Footer(state, size));
        return Wrap(body, pager.Page, pager.Pages);
    }

    public static string BuildRecent(string? widgetSize, ChuniWidgetState state, int scrollPage = 0)
    {
        var size = B15WidgetCard.NormalizeSize(widgetSize);
        var recents = state.Recents ?? Array.Empty<ChuniPlayedChart>();
        var pageSize = B15WidgetCard.RecentPageSize(size);
        var pager = B15WidgetCard.ResolvePage(recents.Count, pageSize, scrollPage);
        var total = state.RecentsTotal > 0 ? state.RecentsTotal : recents.Count;
        var body = new JsonArray { Header("RECENT", "最近游玩", $"{total} 首", size) };
        if (recents.Count == 0)
        {
        body.Add(Text("暂无最近游玩记录。", "Small", subtle: true, wrap: true));
        }
        else
        {
            foreach (var played in recents.Skip(pager.Page * pageSize).Take(pageSize))
            {
                body.Add(ChuniRecentRow(played, state.IsSampleData, state.ScoreStyle));
            }
        }

        body.Add(Footer(state, size));
        return Wrap(body, pager.Page, pager.Pages);
    }

    public static string BuildAjFc(string? widgetSize, ChuniWidgetState state, int scrollPage = 0)
    {
        var size = B15WidgetCard.NormalizeSize(widgetSize);
        var ajc = (state.Best30 ?? Array.Empty<ChuniChartScore>())
            .Concat(state.New20 ?? Array.Empty<ChuniChartScore>())
            .Where(score => OfficialText.ChuniCombo(score.FullCombo) == "AJC")
            .GroupBy(score => (score.SongId, score.DifficultyIndex))
            .Select(group => group.First())
            .ToList();
        var pageSize = B15WidgetCard.DetailPageSize(size);
        // Small keeps only the four stats; AJC track details live on medium/large.
        var pager = B15WidgetCard.ResolvePage(size == "small" ? 0 : ajc.Count, pageSize, scrollPage);
        var body = new JsonArray { Header("AJ / FC", "AJ / FC 成就统计", (state.AjcCount + state.AjCount).ToString(), size) };
        body.Add(ColumnSet(new JsonArray
        {
            B15WidgetCard.AwardColumn("AJC", state.AjcCount),
            B15WidgetCard.AwardColumn("AJ", state.AjCount),
            B15WidgetCard.AwardColumn("CHAIN", state.FullChainCount),
            B15WidgetCard.AwardColumn("FC", state.FcOnlyCount),
        }, "Small"));
        if (size != "small" && ajc.Count > 0)
        {
            body.Add(Text("AJC 曲目 · B30 / N20", "ExtraSmall", subtle: true, bold: true, spacing: "Small"));
            var pageStart = pager.Page * pageSize;
            var rank = pageStart + 1;
            foreach (var score in ajc.Skip(pageStart).Take(pageSize))
            {
                body.Add(ChuniScoreRow(score, $"{rank++:00}", state.IsSampleData, state.ScoreStyle));
            }
        }

        body.Add(Footer(state, size));
        return Wrap(body, pager.Page, pager.Pages);
    }

    public static string BuildSelection(string? widgetSize, ChuniWidgetState state, int scrollPage = 0)
    {
        var size = B15WidgetCard.NormalizeSize(widgetSize);
        var selections = state.Selections ?? Array.Empty<ChuniChartScore>();
        var pageSize = B15WidgetCard.ListPageSize(size);
        var pager = B15WidgetCard.ResolvePage(selections.Count, pageSize, scrollPage);
        var body = new JsonArray { Header("SELECTION 10", "候选评分对象", string.Empty, size) };
        if (selections.Count == 0)
        {
        body.Add(Text("暂无 Selection 10 记录。", "Small", subtle: true, wrap: true));
        }
        else
        {
            var pageStart = pager.Page * pageSize;
            var pageRows = selections.Skip(pageStart).Take(pageSize).ToList();
            for (var i = 0; i < pageRows.Count; i++)
            {
                body.Add(ChuniScoreRow(pageRows[i], $"{pageStart + i + 1:00}", state.IsSampleData, state.ScoreStyle));
            }
        }

        body.Add(Footer(state, size));
        return Wrap(body, pager.Page, pager.Pages);
    }

    public static string BuildTrend(string? widgetSize, ChuniWidgetState state, int scrollPage = 0)
    {
        var size = B15WidgetCard.NormalizeSize(widgetSize);
        var points = state.RatingTrend ?? Array.Empty<ChuniRatingTrendPoint>();
        var pageSize = B15WidgetCard.TimelinePageSize(size);
        var pager = B15WidgetCard.ResolvePage(points.Count, pageSize, scrollPage);
        var body = new JsonArray { Header("RATING TREND", "Rating 趋势", state.Rating.ToString("0.00"), size, ChuniRatingColor(state.Rating)) };
        if (points.Count == 0)
        {
        body.Add(Text("暂无 Rating 趋势记录。", "Small", subtle: true, wrap: true));
        }
        else
        {
            var ordered = points.OrderBy(point => point.Date, StringComparer.Ordinal).ToList();
            var latest = ordered[^1];
            var earliest = ordered[0];
            var delta = latest.Rating - earliest.Rating;
            if (size != "small")
            {
                body.Add(Text(
                    $"{ShortDate(earliest.Date)} → {ShortDate(latest.Date)} · {ordered.Count} 个记录点 · 变化 {Signed(delta, "0.00")}",
                    "ExtraSmall",
                    subtle: true,
                    wrap: true));
                if (ordered.Count >= 2)
                {
                    body.Add(Text(BuildSparkline(ordered.Select(point => point.Rating).TakeLast(14).ToList()), "Medium", color: "Accent", wrap: false, spacing: "Small"));
                }
            }

            // Newest first; the delta of each point is computed against the previous chronological point.
            var rows = new List<(string Date, string Rating, string Delta, double Change)>();
            for (var i = ordered.Count - 1; i >= 0; i--)
            {
                var point = ordered[i];
                var change = i > 0 ? point.Rating - ordered[i - 1].Rating : 0;
                rows.Add((ShortDate(point.Date), point.Rating.ToString("0.00"), i > 0 ? Signed(change, "0.00") : "起点", change));
            }

            foreach (var row in rows.Skip(pager.Page * pageSize).Take(pageSize))
            {
                body.Add(TrendRow(row.Date, row.Rating, row.Delta, row.Change));
            }
        }

        body.Add(Footer(state, size));
        return Wrap(body, pager.Page, pager.Pages);
    }

    public static string BuildHeatmap(string? widgetSize, ChuniWidgetState state, int scrollPage = 0)
    {
        var size = B15WidgetCard.NormalizeSize(widgetSize);
        var days = state.UploadHeatmap ?? Array.Empty<UploadHeatmapDay>();
        var active = days
            .Where(day => day.Count > 0 && !string.IsNullOrWhiteSpace(day.Date))
            .OrderBy(day => day.Date, StringComparer.Ordinal)
            .ToList();
        var totalUploads = active.Sum(day => day.Count);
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
                    StatColumn("活跃天数", active.Count.ToString()),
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

    public static string BuildSong(string? widgetSize, ChuniWidgetState state, int scrollPage = 0)
    {
        var size = B15WidgetCard.NormalizeSize(widgetSize);
        var progress = state.FeaturedSongProgress;
        if (progress is null)
        {
            return Wrap(new JsonArray
            {
                Header("SONG FOCUS", "聚焦曲目", "—", size),
                Text("暂无聚焦曲目可展示。", "Small", subtle: true, wrap: true),
                Footer(state, size),
            }, 0, 1);
        }

        var chart = progress.Chart;
        var headerValue = chart.MetricsAvailable ? chart.Score.ToString("N0") : "—";
        var chartStyle = chart.MetricsAvailable ? state.ScoreStyle : null;
        var headerColor = B15WidgetCard.AdaptiveColor(chartStyle?.AchievementColor);
        var body = new JsonArray { Header("SONG FOCUS", "聚焦曲目", headerValue, size, headerColor) };
        body.Add(ChuniScoreRow(chart, "单曲", state.IsSampleData, state.ScoreStyle, showRank: false));
        var history = progress.History.OrderBy(entry => entry.PlayedAt).ToList();
        var pageSize = B15WidgetCard.DetailPageSize(size);
        var isSmall = size == "small";
        var pager = B15WidgetCard.ResolvePage(isSmall ? history.Count : (history.Count > 1 ? history.Count : 0), pageSize, scrollPage);
        if (isSmall)
        {
            // Compact small layout: no upload summary/explanation, one history row per page.
            foreach (var entry in history.AsEnumerable().Reverse().Skip(pager.Page * pageSize).Take(pageSize))
            {
                body.Add(Text($"{TimeLabel(entry.PlayedAt)} · {entry.Chart.Score:N0}", "ExtraSmall", wrap: false));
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
            var first = history[0].Chart.Score;
            var last = history[^1].Chart.Score;
            var delta = last - first;
            body.Add(Text(
                $"上传 {history.Count} 次 · {first:N0} → {last:N0} · {Signed(delta)}",
                "ExtraSmall",
                subtle: true,
                wrap: true));
            // Newest upload first; every history entry is reachable across pages.
            foreach (var entry in history.AsEnumerable().Reverse().Skip(pager.Page * pageSize).Take(pageSize))
            {
                body.Add(Text($"{TimeLabel(entry.PlayedAt)} · {entry.Chart.Score:N0}", "ExtraSmall", wrap: false));
            }
        }

        body.Add(Footer(state, size));
        return Wrap(body, pager.Page, pager.Pages);
    }

    private static JsonObject ChuniScoreRow(ChuniChartScore score, string leading, bool isSampleData, NativeScoreStyle? style = null, bool showRank = true)
    {
        var rowStyle = score.MetricsAvailable ? style : null;
        var scoreText = score.MetricsAvailable ? score.Score.ToString("N0") : "—";
        var scoreColor = B15WidgetCard.AdaptiveColor(rowStyle?.AchievementColor)
            ?? (score.MetricsAvailable ? B15WidgetCard.ChuniAchievementColor(score.Score) : null);
        var metaLine = B15WidgetCard.ScoreMetaLine(
            $"{DifficultyShort(score.DifficultyIndex)} {score.Level}",
            B15WidgetCard.ChuniDifficultyColor(score.DifficultyIndex),
            scoreText,
            scoreColor, score.MetricsAvailable ? OfficialText.ChuniCombo(score.FullCombo) : "");
        var title = showRank ? $"{leading}  {score.Title}" : score.Title;
        var right = score.MetricsAvailable ? score.Rating.ToString("0.00") : "—";
        var ratingBlock = Text(right, "Small", bold: true, color: B15WidgetCard.AdaptiveColor(rowStyle?.RatingColor) ?? "Accent", alignRight: true, wrap: false, spacing: "None");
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

    private static JsonObject ChuniRecentRow(ChuniPlayedChart played, bool isSampleData, NativeScoreStyle? style = null)
    {
        var score = played.Chart;
        var rowStyle = score.MetricsAvailable ? style : null;
        var scoreText = score.MetricsAvailable ? score.Score.ToString("N0") : "—";
        var scoreColor = B15WidgetCard.AdaptiveColor(rowStyle?.AchievementColor)
            ?? (score.MetricsAvailable ? B15WidgetCard.ChuniAchievementColor(score.Score) : null);
        var metaLine = B15WidgetCard.ScoreMetaLine(
            $"{DifficultyShort(score.DifficultyIndex)} {score.Level}",
            B15WidgetCard.ChuniDifficultyColor(score.DifficultyIndex),
            scoreText,
            scoreColor, score.MetricsAvailable ? OfficialText.ChuniCombo(score.FullCombo) : "");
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

    private static JsonObject TrendRow(string date, string rating, string delta, double deltaValue)
    {
        var color = deltaValue > 0 ? "Good" : deltaValue < 0 ? "Attention" : null;
        var deltaBlock = Text(delta, "ExtraSmall", subtle: color is null, wrap: false, spacing: "None", alignRight: true);
        if (color is not null) deltaBlock["color"] = color;
        return ColumnSet(new JsonArray
        {
            Column("auto", new JsonArray { Text(date, "ExtraSmall", subtle: true, wrap: false, spacing: "None") }, center: true),
            Column("stretch", new JsonArray { Text(rating, "Small", bold: true, wrap: false, spacing: "None") }, center: true),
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

    private static JsonObject Header(string title, string subtitle, string value, string widgetSize, string? valueColor = null, bool showSubtitle = true)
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
            ["columns"] = HeaderColumns(leftItems, value, widgetSize, valueColor),
        };
    }

    private static JsonArray HeaderColumns(JsonArray leftItems, string value, string widgetSize, string? valueColor)
    {
        var columns = new JsonArray { Column("stretch", leftItems) };
        if (!string.IsNullOrWhiteSpace(value))
        {
            columns.Add(Column("auto", new JsonArray
            {
                Text(value, widgetSize == "small" ? "Medium" : "Large", bold: true, alignRight: true, wrap: false, spacing: "None", color: valueColor),
            }));
        }

        return columns;
    }

    /// <summary>Maps a CHUNITHM Rating value to the closest Adaptive Card foreground color.</summary>
    private static string ChuniRatingColor(double rating) => rating switch
    {
        < 4 => "Good",
        < 7 => "Warning",
        < 10 => "Attention",
        < 12 => "Accent",
        < 13.25 => "Warning",
        < 14.50 => "Default",
        < 15.25 => "Warning",
        _ => "Good", // 15.25–15.99 and 16+
    };

    /// <summary>Maps a CHUNITHM trophy color name (lxns trophy.color) to the closest Adaptive Card color.</summary>
    private static string ChuniTrophyColor(string? trophyColor) => (trophyColor ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "copper" => "Warning",
        "silver" => "Default",
        "gold" => "Warning",
        "ultima" => "Accent",
        "platina" => "Good",
        "rainbow" => "Good",
        "special" => "Accent",
        "image" => "Warning",
        _ => "Default", // Normal, null, or an unknown value
    };

    private static JsonObject StatColumn(string caption, string value, string? valueColor = null) => Column("stretch", new JsonArray
    {
        Text(value, "Small", bold: true, wrap: true, maxLines: 1, spacing: "None", color: valueColor),
        Text(caption, "ExtraSmall", subtle: true, wrap: true, maxLines: 1, spacing: "None"),
    });

    private static JsonObject Footer(ChuniWidgetState state, string size, string? suffix = null)
    {
        var source = state.PlayerName;
        var text = string.IsNullOrWhiteSpace(suffix) ? source : $"{source} · {suffix}";
        return Text(text, "ExtraSmall", subtle: true, wrap: true, spacing: "Small");
    }

    private static JsonObject ColumnSet(JsonArray columns, string spacing) => new()
    {
        ["type"] = "ColumnSet",
        ["spacing"] = spacing,
        ["columns"] = columns,
    };

    private static JsonObject Column(string width, JsonArray items, bool center = false)
    {
        var column = new JsonObject { ["type"] = "Column", ["width"] = width, ["items"] = items };
        if (center) column["verticalContentAlignment"] = "Center";
        return column;
    }

    private static JsonObject Image(string url, int pixels, string alt) => new()
    {
        ["type"] = "Image",
        ["url"] = url,
        ["width"] = $"{pixels}px",
        ["height"] = $"{pixels}px",
        ["altText"] = alt,
    };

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
        var block = new JsonObject { ["type"] = "TextBlock", ["text"] = text, ["size"] = size, ["wrap"] = wrap };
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

    private static string DifficultyShort(int difficultyIndex) => difficultyIndex switch
    {
        0 => "BASIC",
        1 => "ADV",
        2 => "EXP",
        3 => "MAS",
        4 => "ULT",
        5 => "WE",
        _ => "MAS",
    };

    private static string RankLabel(string? rank)
    {
        var value = (rank ?? string.Empty).Trim();
        return value.Length == 0 ? "—" : value.ToUpperInvariant();
    }

    private static string CoverSource(ChuniChartScore score, bool isSampleData)
    {
        if (!isSampleData)
        {
            return string.IsNullOrWhiteSpace(score.CoverUrl)
                ? $"https://assets2.lxns.net/chunithm/jacket/{score.SongId}.png"
                : score.CoverUrl;
        }

        return SampleGameIcon();
    }

    private static string SampleGameIcon()
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "ProviderAssets", "Widgets", "Game_Chunithm.png");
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

    private static string Signed(double value, string format) => value > 0 ? $"+{value.ToString(format)}" : value.ToString(format);

    private static string Signed(int value) => value > 0 ? $"+{value:N0}" : value.ToString("N0");

    private static string BuildSparkline(IReadOnlyList<double> values)
    {
        if (values.Count == 0) return string.Empty;
        var min = values.Min();
        var max = values.Max();
        if (Math.Abs(max - min) < 0.0001) return new string(Blocks[3], values.Count);
        var chars = new char[values.Count];
        for (var i = 0; i < values.Count; i++)
        {
            var index = (int)Math.Round((values[i] - min) / (max - min) * (Blocks.Length - 1));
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
