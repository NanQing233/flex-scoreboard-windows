using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FlexScoreboard.Backend.Lxns;

// DTOs for the lxns (落雪咖啡屋) developer API. OAuth all-score requests separately retain
// sanitized original score objects; other unknown DTO fields are ignored and bodies are not logged.

public sealed class LxnsEnvelope<T>
{
    public bool Success { get; set; }
    public int Code { get; set; }
    public string? Message { get; set; }
    public T? Data { get; set; }
}

public sealed class LxnsTrophy
{
    public string? Name { get; set; }
    public string? Color { get; set; }
}

public sealed class LxnsIcon
{
    public int? Id { get; set; }
}

public sealed class LxnsPlayer
{
    public string? Name { get; set; }
    public int Rating { get; set; }

    [JsonPropertyName("friend_code")]
    public long FriendCode { get; set; }

    [JsonPropertyName("course_rank")]
    public int? CourseRank { get; set; }

    [JsonPropertyName("class_rank")]
    public int? ClassRank { get; set; }

    public int? Star { get; set; }
    public LxnsTrophy? Trophy { get; set; }
    public LxnsIcon? Icon { get; set; }

    /// <summary>ISO timestamp (string) as returned by the API; parsed leniently by <see cref="TimeParser"/>.</summary>
    [JsonPropertyName("upload_time")]
    public JsonElement? UploadTime { get; set; }
}

public sealed class LxnsScore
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

    public double Achievements { get; set; }
    public string? Fc { get; set; }
    public string? Fs { get; set; }

    [JsonPropertyName("dx_score")]
    public int DxScore { get; set; }

    [JsonPropertyName("dx_star")]
    public int DxStar { get; set; }

    [JsonPropertyName("dx_rating")]
    public double DxRating { get; set; }

    public string? Type { get; set; }

    [JsonPropertyName("upload_time")]
    public JsonElement? UploadTime { get; set; }

    [JsonPropertyName("play_time")]
    public JsonElement? PlayTime { get; set; }

    [JsonPropertyName("last_played_time")]
    public JsonElement? LastPlayedTime { get; set; }
}

public sealed class LxnsSimpleScore
{
    public int Id { get; set; }

    [JsonPropertyName("song_name")]
    public string? SongName { get; set; }

    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? Level { get; set; }

    [JsonPropertyName("level_index")]
    public int LevelIndex { get; set; }

    public string? Fc { get; set; }
    public string? Fs { get; set; }
    public string? Type { get; set; }
}

/// <summary>Best 50 payload. Also accepts a bare Score[] (used by /bests/ap in some API revisions).</summary>
[JsonConverter(typeof(LxnsBestScoresConverter))]
public sealed class LxnsBestScores
{
    [JsonPropertyName("standard_total")]
    public int StandardTotal { get; set; }

    [JsonPropertyName("dx_total")]
    public int DxTotal { get; set; }

    public List<LxnsScore> Standard { get; set; } = new();
    public List<LxnsScore> Dx { get; set; } = new();

    [JsonPropertyName("standard_selections")]
    public List<LxnsScore> StandardSelections { get; set; } = new();

    [JsonPropertyName("dx_selections")]
    public List<LxnsScore> DxSelections { get; set; } = new();
}

public sealed class LxnsBestScoresConverter : JsonConverter<LxnsBestScores>
{
    public override bool HandleNull => true;

    public override LxnsBestScores Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Null:
                // Keep "data": null as null so the client reports a sanitized BadResponse
                // (optional callers then degrade to fallback + warning).
                return null!;
            case JsonTokenType.StartArray:
                return new LxnsBestScores
                {
                    Dx = JsonSerializer.Deserialize<List<LxnsScore>>(ref reader, options) ?? new List<LxnsScore>(),
                };
            case JsonTokenType.StartObject:
                var result = new LxnsBestScores();
                while (reader.Read())
                {
                    if (reader.TokenType == JsonTokenType.EndObject)
                    {
                        return result;
                    }

                    if (reader.TokenType != JsonTokenType.PropertyName)
                    {
                        continue;
                    }

                    var name = reader.GetString();
                    reader.Read();
                    switch (name?.ToLowerInvariant())
                    {
                        case "standard":
                            result.Standard = JsonSerializer.Deserialize<List<LxnsScore>>(ref reader, options) ?? new List<LxnsScore>();
                            break;
                        case "dx":
                            result.Dx = JsonSerializer.Deserialize<List<LxnsScore>>(ref reader, options) ?? new List<LxnsScore>();
                            break;
                        case "standard_total":
                            result.StandardTotal = ReadInt(ref reader);
                            break;
                        case "dx_total":
                            result.DxTotal = ReadInt(ref reader);
                            break;
                        case "standard_selections":
                            result.StandardSelections = JsonSerializer.Deserialize<List<LxnsScore>>(ref reader, options) ?? new List<LxnsScore>();
                            break;
                        case "dx_selections":
                            result.DxSelections = JsonSerializer.Deserialize<List<LxnsScore>>(ref reader, options) ?? new List<LxnsScore>();
                            break;
                        default:
                            reader.Skip();
                            break;
                    }
                }

                return result;
            default:
                throw new JsonException("Unexpected token for best scores payload.");
        }
    }

    public override void Write(Utf8JsonWriter writer, LxnsBestScores value, JsonSerializerOptions options)
        => throw new NotSupportedException("LxnsBestScores is only deserialized by the backend.");

    private static int ReadInt(ref Utf8JsonReader reader)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Number:
                if (reader.TryGetInt32(out var number))
                {
                    return number;
                }

                return reader.TryGetDouble(out var real) ? (int)real : 0;
            case JsonTokenType.String:
                return int.TryParse(reader.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : 0;
            default:
                reader.Skip();
                return 0;
        }
    }
}

/// <summary>One point of GET /api/v0/maimai/player/{friend_code}/trend (RatingTrend).</summary>
public sealed class LxnsRatingTrendPoint
{
    public int Total { get; set; }

    [JsonPropertyName("standard_total")]
    public int StandardTotal { get; set; }

    [JsonPropertyName("dx_total")]
    public int DxTotal { get; set; }

    public string? Date { get; set; }
}

public sealed class LxnsSongListResponse
{
    public List<LxnsSong> Songs { get; set; } = new();
}

public sealed class LxnsSong
{
    public int Id { get; set; }
    public string? Title { get; set; }
    public string? Artist { get; set; }
    public LxnsSongDifficulties? Difficulties { get; set; }
}

public sealed class LxnsSongDifficulties
{
    public List<LxnsDifficulty>? Standard { get; set; }
    public List<LxnsDifficulty>? Dx { get; set; }
    public List<LxnsDifficulty>? Utage { get; set; }
}

public sealed class LxnsDifficulty
{
    public int Difficulty { get; set; }

    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? Level { get; set; }

    [JsonPropertyName("level_value")]
    public double LevelValue { get; set; }
}

public sealed class LxnsCourseListResponse
{
    public List<LxnsCourse> Courses { get; set; } = new();
}

public sealed class LxnsCourse
{
    public string? Name { get; set; }

    [JsonPropertyName("course_rank")]
    public int? CourseRank { get; set; }
}

/// <summary>Accepts string or number tokens for fields that the API occasionally emits as either.</summary>
public sealed class FlexibleStringConverter : JsonConverter<string?>
{
    public override bool HandleNull => true;

    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.String:
                return reader.GetString();
            case JsonTokenType.Number:
                if (reader.TryGetInt64(out var integer))
                {
                    return integer.ToString(CultureInfo.InvariantCulture);
                }

                return reader.TryGetDouble(out var real) ? real.ToString(CultureInfo.InvariantCulture) : null;
            case JsonTokenType.True:
                return "true";
            case JsonTokenType.False:
                return "false";
            default:
                return null;
        }
    }

    public override void Write(Utf8JsonWriter writer, string? value, JsonSerializerOptions options)
    {
        if (value is null)
        {
            writer.WriteNullValue();
        }
        else
        {
            writer.WriteStringValue(value);
        }
    }
}
