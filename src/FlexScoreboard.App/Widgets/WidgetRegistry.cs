using FlexScoreboard.Core.Models;
using FlexScoreboard.Plugins;

namespace FlexScoreboard.Widgets;

public enum WidgetGame
{
    Maimai,
    Chunithm,
}

public sealed record WidgetDefinition(
    string Id,
    string DisplayName,
    string Description,
    WidgetGame Game,
    Func<string?, B15WidgetState, ChuniWidgetState, int, string> Build);

/// <summary>All widget definitions declared in Package.appxmanifest (maimai DX + CHUNITHM).</summary>
public static class WidgetRegistry
{
    private static WidgetDefinition Mai(string id, string name, string description, Func<string?, B15WidgetState, int, string> build) =>
        new(id, name, description, WidgetGame.Maimai, (size, mai, chuni, scrollPage) => build(size, mai, scrollPage));

    private static WidgetDefinition Chuni(string id, string name, string description, Func<string?, ChuniWidgetState, int, string> build) =>
        new(id, name, description, WidgetGame.Chunithm, (size, mai, chuni, scrollPage) => build(size, chuni, scrollPage));

    public static readonly IReadOnlyList<WidgetDefinition> All = new[]
    {
        Mai("FlexScoreboard_B15", "Flex 查分板 · 舞萌 DX Best 15", "舞萌DX：当前玩家的 Best 15 摘要与真实曲绘。", B15WidgetCard.Build),
        Mai("FlexScoreboard_Profile", "Flex 查分板 · 舞萌 DX 玩家名片", "舞萌DX：头像、昵称、DX Rating、段位、称号与搭档觉醒数。", WidgetCards.BuildProfile),
        Mai("FlexScoreboard_B35", "Flex 查分板 · 舞萌 DX Best 35", "舞萌DX：旧版本标准谱面 Best 35 摘要与真实曲绘。", WidgetCards.BuildB35),
        Mai("FlexScoreboard_ApFc", "Flex 查分板 · 舞萌 DX AP / FC", "舞萌DX：AP、AP+、FC 与 FC+ 的缓存成就统计。", WidgetCards.BuildApFc),
        Mai("FlexScoreboard_Selection", "Flex 查分板 · 舞萌 DX Selection 10", "舞萌DX：当前版本与旧版本的 Selection 10 候选谱面。", WidgetCards.BuildSelection),
        Mai("FlexScoreboard_Trend", "Flex 查分板 · 舞萌 DX Rating 趋势", "舞萌DX：按日期查看 DX Rating 变化与最近记录点。", WidgetCards.BuildTrend),
        Mai("FlexScoreboard_Heatmap", "Flex 查分板 · 舞萌 DX 上传热力", "舞萌DX：成绩上传活跃日历与统计。", WidgetCards.BuildHeatmap),
        Mai("FlexScoreboard_Song", "Flex 查分板 · 舞萌 DX 单曲聚焦", "舞萌DX：聚焦曲目的当前成绩与上传历史变化。", WidgetCards.BuildSong),
        Mai("FlexScoreboard_Overview", "Flex 查分板 · 舞萌 DX 概览", "舞萌DX：Rating、Best 15 / Best 35 与 AP / FC 成就摘要。", WidgetCards.BuildOverview),
        Mai("FlexScoreboard_AllScores", "Flex 查分板 · 舞萌 DX 全部成绩", "舞萌DX：Best 15 / Best 35 已收录曲目列表。", WidgetCards.BuildAllScores),
        Mai("FlexScoreboard_Ap", "Flex 查分板 · 舞萌 DX AP 谱面", "舞萌DX：AP / AP+ 谱面列表与成就统计。", WidgetCards.BuildAp),
        Mai("FlexScoreboard_Fc", "Flex 查分板 · 舞萌 DX FC 谱面", "舞萌DX：FC / FC+ 谱面列表与成就统计。", WidgetCards.BuildFc),
        Mai("FlexScoreboard_Collections", "Flex 查分板 · 舞萌 DX 收藏品", "舞萌DX：称号、头像、姓名框与背景收藏品说明。", WidgetCards.BuildCollections),

        Chuni("FlexScoreboard_ChuniProfile", "Flex 查分板 · 中二节奏 玩家名片", "中二节奏：头像、昵称、Rating、等级、CLASS 段位 / 勋章、OVER POWER 与称号。", ChuniWidgetCards.BuildProfile),
        Chuni("FlexScoreboard_ChuniB30", "Flex 查分板 · 中二节奏 Best 30", "中二节奏：旧版本 Best 30 摘要、评分与真实曲绘。", ChuniWidgetCards.BuildBest30),
        Chuni("FlexScoreboard_ChuniNew20", "Flex 查分板 · 中二节奏 New 20", "中二节奏：当前版本 New 20 摘要、评分与真实曲绘。", ChuniWidgetCards.BuildNew20),
        Chuni("FlexScoreboard_ChuniAjFc", "Flex 查分板 · 中二节奏 AJ / FC", "中二节奏：AJC、ALL JUSTICE、FC 与 FULL CHAIN 成就统计。", ChuniWidgetCards.BuildAjFc),
        Chuni("FlexScoreboard_ChuniSelection", "Flex 查分板 · 中二节奏 Selection 10", "中二节奏：候选评分对象曲 Selection 10。", ChuniWidgetCards.BuildSelection),
        Chuni("FlexScoreboard_ChuniTrend", "Flex 查分板 · 中二节奏 Rating 趋势", "中二节奏：按日期查看 Rating 变化与最近记录点。", ChuniWidgetCards.BuildTrend),
        Chuni("FlexScoreboard_ChuniHeatmap", "Flex 查分板 · 中二节奏 上传热力", "中二节奏：成绩上传活跃统计。", ChuniWidgetCards.BuildHeatmap),
        Chuni("FlexScoreboard_ChuniSong", "Flex 查分板 · 中二节奏 单曲聚焦", "中二节奏：聚焦曲目的当前成绩与上传历史变化。", ChuniWidgetCards.BuildSong),
        Chuni("FlexScoreboard_ChuniOverview", "Flex 查分板 · 中二节奏 概览", "中二节奏：Rating、Best 30 / New 20 与 AJ / FC 成就摘要。", ChuniWidgetCards.BuildOverview),
        Chuni("FlexScoreboard_ChuniAllScores", "Flex 查分板 · 中二节奏 全部成绩", "中二节奏：Best 30 / New 20 / Selection 已收录曲目列表。", ChuniWidgetCards.BuildAllScores),
        Chuni("FlexScoreboard_ChuniAj", "Flex 查分板 · 中二节奏 AJ 谱面", "中二节奏：ALL JUSTICE / ALL JUSTICE CRITICAL 谱面列表。", ChuniWidgetCards.BuildAj),
        Chuni("FlexScoreboard_ChuniFc", "Flex 查分板 · 中二节奏 FC 谱面", "中二节奏：FULL COMBO 谱面列表与 FULL CHAIN 统计。", ChuniWidgetCards.BuildFc),
        Chuni("FlexScoreboard_ChuniCollections", "Flex 查分板 · 中二节奏 收藏品", "中二节奏：称号、头像、姓名框与背景收藏品说明。", ChuniWidgetCards.BuildCollections),
    };

    public static WidgetDefinition? Find(string? definitionId)
    {
        if (string.IsNullOrWhiteSpace(definitionId)) return null;
        return All.FirstOrDefault(definition => string.Equals(definition.Id, definitionId, StringComparison.OrdinalIgnoreCase));
    }

    public static bool Contains(string? definitionId) => Find(definitionId) is not null;

    public static string Build(
        string? definitionId,
        string? widgetSize,
        B15WidgetState? maiState = null,
        ChuniWidgetState? chuniState = null,
        int scrollPage = 0)
    {
        var definition = Find(definitionId);
        var resolvedMai = maiState ?? WidgetStateStore.TryRead() ?? WidgetStateStore.CreateLoggedOut();
        var resolvedChuni = chuniState ?? ChuniWidgetStateStore.TryRead() ?? ChuniWidgetStateStore.CreateLoggedOut();
        if (definition is null)
        {
            return resolvedMai.IsLoggedOut
                ? LoggedOutWidgetCard.Build("Flex 查分板 · 舞萌 DX Best 15", widgetSize)
                : B15WidgetCard.Build(widgetSize, resolvedMai, scrollPage);
        }

        if (definition.Game == WidgetGame.Chunithm ? resolvedChuni.IsLoggedOut : resolvedMai.IsLoggedOut)
        {
            return LoggedOutWidgetCard.Build(definition.DisplayName, widgetSize);
        }

        return definition.Build(widgetSize, resolvedMai, resolvedChuni, scrollPage);
    }
}
