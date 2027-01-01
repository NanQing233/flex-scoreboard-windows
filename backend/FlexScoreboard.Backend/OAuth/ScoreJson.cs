using System.Text.Json;
using System.Text.Json.Serialization;
using FlexScoreboard.Backend.Lxns;

namespace FlexScoreboard.Backend.OAuth;

// Only used for the two OAuth all-scores requests. Never capture token or profile responses.
internal static class ScoreJson
{
    internal static readonly JsonSerializerOptions Options = CreateOptions();

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };
        options.Converters.Add(new ScoreListConverter<LxnsScore>((score, raw) => score.RawScore = raw));
        options.Converters.Add(new ScoreListConverter<LxnsChuniScore>((score, raw) => score.RawScore = raw));
        return options;
    }

    private sealed class ScoreListConverter<T>(Action<T, JsonElement> setRaw) : JsonConverter<List<T>> where T : class
    {
        public override List<T> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.StartArray) throw new JsonException("Expected scores array.");
            var scores = new List<T>();
            while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
            {
                using var document = JsonDocument.ParseValue(ref reader);
                if (document.RootElement.ValueKind == JsonValueKind.Null)
                {
                    scores.Add(null!);
                    continue;
                }
                var score = document.RootElement.Deserialize<T>(options) ?? throw new JsonException("Invalid score.");
                setRaw(score, Sanitize(document.RootElement));
                scores.Add(score);
            }
            if (reader.TokenType != JsonTokenType.EndArray) throw new JsonException("Incomplete scores array.");
            return scores;
        }

        public override void Write(Utf8JsonWriter writer, List<T> value, JsonSerializerOptions options)
            => throw new NotSupportedException();
    }

    private static JsonElement Sanitize(JsonElement value)
    {
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer)) WriteSafe(writer, value);
        using var document = JsonDocument.Parse(buffer.ToArray());
        return document.RootElement.Clone();
    }

    private static void WriteSafe(Utf8JsonWriter writer, JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Object)
        {
            writer.WriteStartObject();
            foreach (var property in value.EnumerateObject())
            {
                if (IsCredential(property.Name)) continue;
                writer.WritePropertyName(property.Name);
                WriteSafe(writer, property.Value);
            }
            writer.WriteEndObject();
        }
        else if (value.ValueKind == JsonValueKind.Array)
        {
            writer.WriteStartArray();
            foreach (var item in value.EnumerateArray()) WriteSafe(writer, item);
            writer.WriteEndArray();
        }
        else value.WriteTo(writer);
    }

    private static bool IsCredential(string name)
    {
        var key = new string(name.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
        return key.Contains("token", StringComparison.Ordinal)
            || key.Contains("secret", StringComparison.Ordinal)
            || key.Contains("password", StringComparison.Ordinal)
            || key is "authorization" or "apikey" or "credential" or "credentials" or "cookie" or "setcookie";
    }
}
