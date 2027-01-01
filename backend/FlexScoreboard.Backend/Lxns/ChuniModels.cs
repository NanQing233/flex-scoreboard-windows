using System.Text.Json;
using System.Text.Json.Serialization;

namespace FlexScoreboard.Backend.Lxns;

// DTOs for the lxns CHUNITHM developer API (base https://maimai.lxns.net). Only fields the
// backend actually uses are modelled; unknown fields are ignored. Bodies are never logged.

public sealed class LxnsChuniClassEmblem
{
    public int Base { get; set; }
    public int Medal { get; set; }
}

public sealed class LxnsChuniTrophy
{
    public string? Name { get; set; }
    public string? Color { get; set; }
}

public sealed class LxnsChuniCharacter
{
    public int Id { get; set; }
    public int Level { get; set; }
}

public sealed class LxnsChuniPlayer
{
    public string? Name { get; set; }
    public int Level { get; set; }
    public double Rating { get; set; }

    [JsonPropertyName("rating_possession")]
    public string? RatingPossession { get; set; }

    [JsonPropertyName("friend_code")]
    public long FriendCode { get; set; }

    [JsonPropertyName("class_emblem")]
    public LxnsChuniClassEmblem? ClassEmblem { get; set; }

    [JsonPropertyName("reborn_count")]
    public int RebornCount { get; set; }

    [JsonPropertyName("over_power")]
    public double OverPower { get; set; }

    [JsonPropertyName("over_power_progress")]
    public double OverPowerProgress { get; set; }

    public int Currency { get; set; }

    [JsonPropertyName("total_currency")]
    public int TotalCurrency { get; set; }

    [JsonPropertyName("total_play_count")]
    public int TotalPlayCount { get; set; }

    public LxnsChuniTrophy? Trophy { get; set; }
    public LxnsChuniCharacter? Character { get; set; }

    /// <summary>ISO timestamp string; parsed leniently by <see cref="TimeParser"/>.</summary>
    [JsonPropertyName("upload_time")]
    public JsonElement? UploadTime { get; set; }
}

public sealed class LxnsChuniScore
{
    [JsonIgnore]
    public JsonElement? RawScore { get; set; }

    public int Id { get; set; }

    [JsonPropertyName("song_name")]
    public string? SongName { get; set; }

    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? Level { get; set; }

    [JsonPropertyName("level_index")]
    public int LevelIndex { get; set; }

    public int Score { get; set; }
    public double Rating { get; set; }

    [JsonPropertyName("over_power")]
    public double OverPower { get; set; }

    public string? Clear { get; set; }

    [JsonPropertyName("full_combo")]
    public string? FullCombo { get; set; }

    [JsonPropertyName("full_chain")]
    public string? FullChain { get; set; }

    public string? Rank { get; set; }

    [JsonPropertyName("play_time")]
    public JsonElement? PlayTime { get; set; }

    [JsonPropertyName("upload_time")]
    public JsonElement? UploadTime { get; set; }

    [JsonPropertyName("last_played_time")]
    public JsonElement? LastPlayedTime { get; set; }
}

/// <summary>SimpleScore as returned by /api/v0/chunithm/player/{fc}/scores (no score/rating).</summary>
public sealed class LxnsChuniSimpleScore
{
    public int Id { get; set; }

    [JsonPropertyName("song_name")]
    public string? SongName { get; set; }

    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? Level { get; set; }

    [JsonPropertyName("level_index")]
    public int LevelIndex { get; set; }

    public string? Clear { get; set; }

    [JsonPropertyName("full_combo")]
    public string? FullCombo { get; set; }

    [JsonPropertyName("full_chain")]
    public string? FullChain { get; set; }

    public string? Rank { get; set; }
}

public sealed class LxnsChuniBests
{
    public List<LxnsChuniScore> Bests { get; set; } = new();

    public List<LxnsChuniScore> Selections { get; set; } = new();

    [JsonPropertyName("new_bests")]
    public List<LxnsChuniScore> NewBests { get; set; } = new();
}

public sealed class LxnsChuniRatingTrendPoint
{
    public double Rating { get; set; }

    [JsonPropertyName("bests_rating")]
    public double BestsRating { get; set; }

    [JsonPropertyName("selections_rating")]
    public double? SelectionsRating { get; set; }

    [JsonPropertyName("recents_rating")]
    public double? RecentsRating { get; set; }

    [JsonPropertyName("new_bests_rating")]
    public double? NewBestsRating { get; set; }

    public string? Date { get; set; }
}

public sealed class LxnsChuniSongListResponse
{
    public List<LxnsChuniSong> Songs { get; set; } = new();
}

public sealed class LxnsChuniSong
{
    public int Id { get; set; }
    public string? Title { get; set; }
    public string? Artist { get; set; }

    /// <summary>Unlike maimai, CHUNITHM songs carry a plain difficulties array (index 0..5).</summary>
    public List<LxnsChuniDifficulty>? Difficulties { get; set; }
}

public sealed class LxnsChuniDifficulty
{
    public int Difficulty { get; set; }

    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? Level { get; set; }

    [JsonPropertyName("level_value")]
    public double LevelValue { get; set; }
}
