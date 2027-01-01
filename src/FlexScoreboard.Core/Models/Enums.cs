namespace FlexScoreboard.Core.Models;

public enum ChartType
{
    Standard,
    Dx,
    Utage,
}

public enum ChartDifficulty
{
    Basic,
    Advanced,
    Expert,
    Master,
    ReMaster,
}

/// <summary>Mirrors the FCType values documented by the lxns maimai API.</summary>
public enum FcType
{
    None,
    Fc,
    FcPlus,
    Ap,
    ApPlus,
}

/// <summary>Mirrors the FSType values documented by the lxns maimai API.</summary>
public enum FsType
{
    None,
    Sync,
    Fs,
    FsPlus,
    Fdx,
    FdxPlus,
}

public enum ScoreFcFilter
{
    Any,
    FullCombo,
    AllPerfect,
    NotFullCombo,
}

public enum ScoreSortMode
{
    RatingDescending,
    AchievementDescending,
    TitleAscending,
    ConstantDescending,
    DifficultyDescending,
}

public static class ChartEnumExtensions
{
    public static string ToDisplayName(this ChartType type) => type switch
    {
        ChartType.Dx => "DX",
        ChartType.Standard => "标准",
        ChartType.Utage => "宴会",
        _ => type.ToString(),
    };

    public static string ToShortCode(this ChartDifficulty difficulty) => difficulty switch
    {
        ChartDifficulty.Basic => "BASIC",
        ChartDifficulty.Advanced => "ADVANCED",
        ChartDifficulty.Expert => "EXPERT",
        ChartDifficulty.Master => "MASTER",
        ChartDifficulty.ReMaster => "Re:MASTER",
        _ => difficulty.ToString().ToUpperInvariant(),
    };

    public static string ToDisplayName(this ChartDifficulty difficulty) => difficulty switch
    {
        ChartDifficulty.Basic => "Basic",
        ChartDifficulty.Advanced => "Advanced",
        ChartDifficulty.Expert => "Expert",
        ChartDifficulty.Master => "Master",
        ChartDifficulty.ReMaster => "Re:Master",
        _ => difficulty.ToString(),
    };

    public static bool IsFullCombo(this FcType fc) => fc != FcType.None;

    public static bool IsAllPerfect(this FcType fc) => fc is FcType.Ap or FcType.ApPlus;

    public static string ToBadgeText(this FcType fc) => fc switch
    {
        FcType.Fc => "FC",
        FcType.FcPlus => "FC+",
        FcType.Ap => "AP",
        FcType.ApPlus => "AP+",
        _ => string.Empty,
    };

    public static string ToBadgeText(this FsType fs) => fs switch
    {
        FsType.Sync => "SYNC",
        FsType.Fs => "FS",
        FsType.FsPlus => "FS+",
        FsType.Fdx => "FDX",
        FsType.FdxPlus => "FDX+",
        _ => string.Empty,
    };
}
