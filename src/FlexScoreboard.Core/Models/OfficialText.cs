namespace FlexScoreboard.Core.Models;

/// <summary>
/// Player-facing names as printed on the cabinet, not the API's internal tokens.
/// Maimai badges: BASIC / ADVANCED / EXPERT / MASTER / Re:MASTER, FC / FC+ / AP / AP+.
/// Chunithm badges: BASIC / ADVANCED / EXPERT / MASTER / ULTIMA / WORLD'S END, AJC / AJ / FC, FULL CHAIN.
/// </summary>
public static class OfficialText
{
    public static string ChuniDifficulty(string? stored, int index)
    {
        var raw = (stored ?? string.Empty).Trim();
        if (raw.Length == 0 || !raw.Any(char.IsLetter))
        {
            return ChuniDifficulty(index);
        }

        var key = raw.Replace("'", string.Empty).Replace("’", string.Empty)
            .Replace(" ", string.Empty).Replace("-", string.Empty).Replace("_", string.Empty)
            .ToLowerInvariant();
        return key switch
        {
            "basic" => "BASIC",
            "advanced" or "adv" => "ADVANCED",
            "expert" or "exp" => "EXPERT",
            "master" or "mas" => "MASTER",
            "ultima" or "ult" => "ULTIMA",
            "worldsend" or "we" => "WORLD'S END",
            "remaster" or "re:master" => "ULTIMA",
            _ => raw,
        };
    }

    public static string ChuniDifficulty(int index) => index switch
    {
        0 => "BASIC",
        1 => "ADVANCED",
        2 => "EXPERT",
        3 => "MASTER",
        4 => "ULTIMA",
        5 => "WORLD'S END",
        _ => "未知难度",
    };

    public static string MaimaiDifficulty(string? stored, int index)
    {
        var raw = (stored ?? string.Empty).Trim();
        if (raw.Length == 0 || !raw.Any(char.IsLetter))
        {
            return index is >= 0 and <= 4
                ? ((ChartDifficulty)index).ToShortCode()
                : "未知难度";
        }

        var key = raw.Replace(" ", string.Empty).Replace("-", string.Empty).Replace("_", string.Empty)
            .ToLowerInvariant();
        return key switch
        {
            "basic" => "BASIC",
            "advanced" or "adv" => "ADVANCED",
            "expert" or "exp" => "EXPERT",
            "master" or "mas" => "MASTER",
            "remaster" or "re:master" => "Re:MASTER",
            _ => raw,
        };
    }

    public static string ChuniCombo(string? fullCombo) => (fullCombo ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "" => string.Empty,
        "alljusticecritical" or "ajc" => "AJC",
        "alljustice" or "aj" => "AJ",
        "fullcombo" or "fc" => "FC",
        _ => (fullCombo ?? string.Empty).Trim().ToUpperInvariant(),
    };

    /// <summary>The cabinet prints FULL CHAIN for every chain jewel. The API's 2/3 suffix is not shown.</summary>
    public static string ChuniChain(string? fullChain)
    {
        var raw = (fullChain ?? string.Empty).Trim();
        if (raw.Length == 0)
        {
            return string.Empty;
        }

        var key = raw.ToLowerInvariant().Replace(" ", string.Empty).Replace("_", string.Empty);
        return key is "fullchain" or "fullchain1" or "fullchain2" or "fullchain3"
            ? "FULL CHAIN"
            : raw.ToUpperInvariant();
    }
}
