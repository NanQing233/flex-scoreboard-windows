using FlexScoreboard.Core.Models;
using FlexScoreboard.Core.Services;

namespace FlexScoreboard.Core.SampleData;

/// <summary>
/// Offline source for the prototype. Everything here is fabricated sample content:
/// titles provide a familiar maimai flavour, while ratings, achievements, profile and covers are not real data.
/// </summary>
public sealed class SampleScoreStore
{
    private SampleScoreStore(
        PlayerProfile player,
        IReadOnlyList<ChartScore> allScores,
        IReadOnlyList<ChartScore> best15,
        IReadOnlyList<ChartScore> best35,
        IReadOnlyList<ChartScore> allPerfectScores,
        IReadOnlyList<ChartScore> fullComboScores,
        IReadOnlyList<PlayedChart> recents,
        AppSettings settings)
    {
        Player = player;
        AllScores = allScores;
        Best15 = best15;
        Best35 = best35;
        AllPerfectScores = allPerfectScores;
        FullComboScores = fullComboScores;
        Recents = recents;
        Settings = settings;
    }

    public PlayerProfile Player { get; }
    public IReadOnlyList<ChartScore> AllScores { get; }
    public IReadOnlyList<ChartScore> Best15 { get; }
    public IReadOnlyList<ChartScore> Best35 { get; }
    public IReadOnlyList<ChartScore> AllPerfectScores { get; }
    public IReadOnlyList<ChartScore> FullComboScores { get; }
    public IReadOnlyList<PlayedChart> Recents { get; }
    public AppSettings Settings { get; }

    public int Best15Total => Best15.Sum(score => score.DxRating);
    public int Best35Total => Best35.Sum(score => score.DxRating);
    public int TotalRating => Best15Total + Best35Total;

    public IReadOnlyList<PlayedChart> GetVisibleRecents() =>
        Recents.Take(Settings.RecentCount).ToList();

    public IReadOnlyList<ChartScore> Search(ScoreQuery query) =>
        ScoreSearchService.Filter(AllScores, query);

    public static SampleScoreStore Create()
    {
        var settings = new AppSettings();
        var songs = BuildSongs();
        var byId = songs.ToDictionary(song => song.Id);

        var scores = new List<ChartScore>(songs.Count + DxSongIds.Length);
        for (var i = 0; i < songs.Count; i++)
        {
            var song = songs[i];
            var difficulty = i % 11 == 10 ? ChartDifficulty.ReMaster : ChartDifficulty.Master;
            var constant = StandardConstants[i];
            var fc = StandardFcPattern(i);
            var fs = i % 6 == 1 ? FsType.FdxPlus : i % 7 == 2 ? FsType.Fdx : i % 5 == 3 ? FsType.FsPlus : FsType.None;
            scores.Add(MakeScore(song, ChartType.Standard, difficulty, constant, StandardAchievement(i, fc), (i * 17) % 31 + 11, fc, fs));
        }

        for (var i = 0; i < DxSongIds.Length; i++)
        {
            var song = byId[DxSongIds[i]];
            var difficulty = i % 5 == 4 ? ChartDifficulty.ReMaster : ChartDifficulty.Master;
            var constant = DxConstants[i];
            var fc = DxFcPattern(i);
            var fs = i % 7 == 0 ? FsType.FdxPlus : i % 6 == 2 ? FsType.Fdx : i % 4 == 1 ? FsType.FsPlus : FsType.None;
            scores.Add(MakeScore(song, ChartType.Dx, difficulty, constant, DxAchievement(i, fc), (i * 23) % 37 + 14, fc, fs));
        }

        var allScores = scores
            .OrderByDescending(score => score.DxRating)
            .ThenByDescending(score => score.Achievements)
            .ToList();

        var best15 = scores
            .Where(score => score.Type == ChartType.Dx)
            .OrderByDescending(score => score.DxRating)
            .ThenByDescending(score => score.Achievements)
            .Take(15)
            .ToList();

        var best35 = scores
            .Where(score => score.Type == ChartType.Standard)
            .OrderByDescending(score => score.DxRating)
            .ThenByDescending(score => score.Achievements)
            .Take(35)
            .ToList();

        var allPerfect = scores
            .Where(score => score.IsAllPerfect)
            .OrderByDescending(score => score.DxRating)
            .ThenByDescending(score => score.Achievements)
            .ToList();

        var fullCombo = scores
            .Where(score => score.IsFullCombo)
            .OrderByDescending(score => score.DxRating)
            .ThenByDescending(score => score.Achievements)
            .ToList();

        var rating = best15.Sum(score => score.DxRating) + best35.Sum(score => score.DxRating);
        var player = new PlayerProfile(
            Name: "离线旅人",
            Rating: rating,
            FriendCode: 100000000000001,
            CourseRank: 23,
            CourseRankName: "真皆传",
            ClassRank: 25,
            ClassRankName: "真皆传・极",
            Star: 82,
            Trophy: "星海漫游者",
            AvatarAssetName: "AppMark.png",
            UploadedAt: new DateTimeOffset(2026, 12, 19, 5, 20, 0, TimeSpan.FromHours(8)));

        var recents = BuildRecents(scores);
        return new SampleScoreStore(player, allScores, best15, best35, allPerfect, fullCombo, recents, settings);
    }

    private static int[] DxSongIds { get; } =
    {
        1, 3, 4, 5, 6, 7, 8, 9, 10, 14, 17, 18, 19, 20, 23, 27, 30, 34, 37, 39,
    };

    // Ratings in this prototype come from a transparent approximation of the game formula.
    private static double[] DxConstants { get; } =
    {
        14.9, 14.8, 14.7, 14.6, 14.5, 14.4, 14.3, 14.2, 14.1, 14.0,
        13.9, 13.8, 13.7, 13.6, 13.5, 13.4, 13.3, 13.2, 13.1, 13.0,
    };

    private static double[] StandardConstants { get; } =
    {
        14.6, 14.5, 14.4, 14.3, 14.2, 14.1, 14.0, 13.9, 13.8, 13.7,
        13.6, 13.5, 13.4, 13.3, 13.2, 13.1, 13.0, 12.9, 12.8, 12.7,
        12.6, 12.5, 12.4, 12.3, 12.2, 12.1, 12.0, 11.9, 11.8, 11.7,
        11.6, 11.5, 11.4, 11.3, 11.2, 11.1, 11.0, 10.9, 10.8, 10.7,
    };

    private static FcType StandardFcPattern(int index) => index switch
    {
        0 or 3 or 7 or 12 or 21 => FcType.Ap,
        1 or 5 or 9 or 15 or 20 or 25 => FcType.FcPlus,
        2 or 4 or 6 or 10 or 14 or 18 or 22 or 26 or 30 or 34 or 36 => FcType.Fc,
        _ => FcType.None,
    };

    private static FcType DxFcPattern(int index) => index switch
    {
        0 or 1 => FcType.ApPlus,
        2 or 3 or 5 or 9 => FcType.Ap,
        4 or 8 or 13 => FcType.FcPlus,
        6 or 10 or 12 or 15 or 18 => FcType.Fc,
        _ => FcType.None,
    };

    private static double StandardAchievement(int index, FcType fc)
    {
        if (fc == FcType.Ap) return 100.0000;
        if (fc == FcType.FcPlus) return Math.Round(100.0 + (index % 4) * 0.1 + 0.1, 4);
        if (fc == FcType.Fc) return Math.Round(99.8 - (index % 5) * 0.25, 4);

        // Keep non-FC charts varied; some are high SSS+ scores without a combo badge.
        double[] values = { 100.4123, 99.6721, 100.2198, 99.1204, 98.7312, 97.4508, 100.3001, 96.8820 };
        return values[index % values.Length];
    }

    private static double DxAchievement(int index, FcType fc) => fc switch
    {
        FcType.ApPlus => 101.0000,
        FcType.Ap => 100.0000,
        FcType.FcPlus => Math.Round(100.3 + (index % 3) * 0.05, 4),
        FcType.Fc => Math.Round(100.1 + (index % 4) * 0.07, 4),
        _ => new[] { 100.4125, 99.8831, 100.3289, 98.9917 }[index % 4],
    };

    private static ChartScore MakeScore(
        SongSeed song,
        ChartType type,
        ChartDifficulty difficulty,
        double constant,
        double achievements,
        int notes,
        FcType fc,
        FsType fs)
    {
        var rating = (int)Math.Floor(constant * 22.4 * Math.Min(achievements, 100.5) / 100.5);
        var maxDxScore = notes * 3;
        var dxScore = (int)Math.Round(maxDxScore * Math.Min(achievements, 100.5) / 101.0);
        var dxStar = Math.Clamp((int)(dxScore / (double)maxDxScore * 5.0), 0, 5);

        return new ChartScore(
            song.Id,
            song.Title,
            song.Artist,
            type,
            difficulty,
            FormatLevel(constant),
            constant,
            achievements,
            dxScore,
            dxStar,
            rating,
            fc,
            fs);
    }

    public static string FormatLevel(double constant) => constant >= 14.0
        ? (Math.Floor(constant) + 1).ToString("0") + (constant - Math.Floor(constant) >= 0.7 ? "+" : string.Empty)
        : ((int)Math.Floor(constant)).ToString() + (constant - Math.Floor(constant) >= 0.5 ? "+" : string.Empty);

    private static IReadOnlyList<PlayedChart> BuildRecents(IReadOnlyList<ChartScore> scores)
    {
        var start = new DateTimeOffset(2026, 12, 19, 5, 12, 0, TimeSpan.FromHours(8));
        var ordered = scores.OrderByDescending(score => score.DxRating).ToList();
        var recents = new List<PlayedChart>(50);
        var pattern = new[] { 0, 2, 4, 1, 8, 12, 3, 7, 15, 5, 20, 9, 25, 11, 30, 6, 18, 13, 35, 16, 22, 40, 14, 27, 10, 32, 21, 44, 19, 31, 24, 37, 17, 29, 26, 42, 23, 34, 28, 38, 33, 41, 36, 39, 43, 45, 46, 47, 48, 49 };
        for (var i = 0; i < 50; i++)
        {
            var source = scores[pattern[i] % scores.Count];
            var minutesAgo = i * 7 + (i % 3) * 2;
            recents.Add(new PlayedChart(source, start.AddMinutes(-minutesAgo)));
        }

        return recents.OrderByDescending(item => item.PlayedAt).ToList();
    }

    private static List<SongSeed> BuildSongs() => new()
    {
        new(1, "系ぎて", "rintaro soma"),
        new(2, "ツギハギスタッカート", "とあ"),
        new(3, "PANDORA PARADOXXX", "削除"),
        new(4, "QZKago Requiem", "t+pazolite"),
        new(5, "封焔の135秒", "大国奏音"),
        new(6, "Latent Kingdom", "Laur"),
        new(7, "躯樹の墓守", "隣の庭は青い"),
        new(8, "雷切-RAIKIRI-", "Kanjuro"),
        new(9, "神威", "TJ.Hangneil"),
        new(10, "Our Wrenally", "owl*tree"),
        new(11, "白花の天使", "cosMo@暴走P"),
        new(12, "息吹の花", "Feryquitous"),
        new(13, "Strive against fate", "Laur"),
        new(14, "KHYMΞXΛ", "BlackY feat. Risa Yuzuki"),
        new(15, "Grievous Lady", "Team Grimoire vs Laur"),
        new(16, "Falsum Atlantis.", "kanone"),
        new(17, "VIIIbit Explorer", "Lime"),
        new(18, "TEmPTaTiON", "Cranky"),
        new(19, "HECATONCHEIR", "山本真央樹"),
        new(20, "ølips", "Feryquitous"),
        new(21, "マツヨイナイトバグ", "卯花ロク"),
        new(22, "超常舞踏会", "柊マグネタイト"),
        new(23, "World's end loneliness", "打打だいず"),
        new(24, "星詠みとデスペラード", "ユリイ・カノン"),
        new(25, "コスモポップファンタジスタ", "ナユタン星人"),
        new(26, "アマカミサマ", "カンザキイオリ"),
        new(27, "ネコ日和。", "Mafumafu"),
        new(28, "雨とペトラ", "バルーン"),
        new(29, "夜にも奇妙な物語", "葛葉"),
        new(30, "群青シグナル", "Orangestar"),
        new(31, "グランドエスケープ", "RADWIMPS"),
        new(32, "天使の翼。", "A4。"),
        new(33, "レーゾンデートル", "Eve"),
        new(34, "ビターチョコデコレーション", "syudou"),
        new(35, "命に嫌われている。", "カンザキイオリ"),
        new(36, "ドラマツルギー", "Eve"),
        new(37, "ロストワンの号哭", "Neru"),
        new(38, "メルト", "ryo"),
        new(39, "千本桜", "黒うさP"),
        new(40, "脳漿炸裂ガール", "れるりり"),
    };

    private sealed record SongSeed(int Id, string Title, string Artist);
}
