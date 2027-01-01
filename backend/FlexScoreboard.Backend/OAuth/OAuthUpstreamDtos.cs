using System.Text.Json;
using System.Text.Json.Serialization;

namespace FlexScoreboard.Backend.OAuth;

// Raw upstream DTOs for /api/v0/user/* endpoints. These are only deserialized and then mapped to
// camelCase output models; they are never logged or returned directly.

public sealed class LxnsOAuthUserProfile
{
    [JsonPropertyName("id")]
    public JsonElement? Id { get; set; }

    [JsonPropertyName("user_id")]
    public JsonElement? UserId { get; set; }

    public string? Username { get; set; }
    public string? Name { get; set; }
    public string? Email { get; set; }

    [JsonPropertyName("email_verified")]
    public JsonElement? EmailVerified { get; set; }

    public JsonElement? Permission { get; set; }
}

public sealed class LxnsOAuthFriendsResponse
{
    public List<LxnsOAuthFriend> Friends { get; set; } = new();
}

public sealed class LxnsOAuthFriend
{
    [JsonPropertyName("user_id")]
    public long UserId { get; set; }

    public string? Username { get; set; }
    public string? Remark { get; set; }

    [JsonPropertyName("is_favorite")]
    public bool? IsFavorite { get; set; }

    [JsonPropertyName("friends_since")]
    public JsonElement? FriendsSince { get; set; }

    public LxnsOAuthFriendGames? Games { get; set; }
}

public sealed class LxnsOAuthFriendGames
{
    public LxnsOAuthFriendGame? Maimai { get; set; }
    public LxnsOAuthFriendGame? Chunithm { get; set; }
}

public sealed class LxnsOAuthFriendGame
{
    public string? State { get; set; }
    public LxnsOAuthFriendProfile? Profile { get; set; }
}

public sealed class LxnsOAuthFriendProfile
{
    public string? Name { get; set; }
    public double? Rating { get; set; }

    [JsonPropertyName("course_rank")]
    public int? CourseRank { get; set; }

    [JsonPropertyName("class_rank")]
    public int? ClassRank { get; set; }

    public int? Star { get; set; }

    [JsonPropertyName("rating_possession")]
    public string? RatingPossession { get; set; }

    public int? Level { get; set; }

    [JsonPropertyName("reborn_count")]
    public int? RebornCount { get; set; }

    [JsonPropertyName("over_power")]
    public double? OverPower { get; set; }

    [JsonPropertyName("over_power_progress")]
    public double? OverPowerProgress { get; set; }

    public JsonElement? Trophy { get; set; }
    public JsonElement? Icon { get; set; }

    [JsonPropertyName("class_emblem")]
    public JsonElement? ClassEmblem { get; set; }

    public JsonElement? Character { get; set; }

    [JsonPropertyName("upload_time")]
    public JsonElement? UploadTime { get; set; }
}

public sealed class LxnsOAuthFriendRankingEntry
{
    [JsonPropertyName("user_id")]
    public JsonElement? UserId { get; set; }

    public string? Username { get; set; }
    public string? Remark { get; set; }
    public string? Name { get; set; }

    [JsonPropertyName("icon_id")]
    public JsonElement? IconId { get; set; }

    [JsonPropertyName("character_id")]
    public JsonElement? CharacterId { get; set; }

    public double? Achievements { get; set; }

    [JsonPropertyName("dx_score")]
    public int? DxScore { get; set; }

    [JsonPropertyName("dx_star")]
    public int? DxStar { get; set; }

    public string? Rate { get; set; }
    public string? Fc { get; set; }
    public string? Fs { get; set; }
    public int? Score { get; set; }
    public string? Rank { get; set; }
    public string? Clear { get; set; }

    [JsonPropertyName("full_combo")]
    public string? FullCombo { get; set; }

    [JsonPropertyName("full_chain")]
    public string? FullChain { get; set; }

    [JsonPropertyName("over_power")]
    public double? OverPower { get; set; }

    [JsonPropertyName("upload_time")]
    public JsonElement? UploadTime { get; set; }
}

public sealed class LxnsOAuthCollectionProp
{
    public JsonElement? Id { get; set; }
    public string? Name { get; set; }
    public JsonElement? Genre { get; set; }
    public JsonElement? Color { get; set; }
    public JsonElement? Level { get; set; }
    public JsonElement? Description { get; set; }

    [JsonPropertyName("release_date")]
    public JsonElement? ReleaseDate { get; set; }

    public JsonElement? Required { get; set; }
}
