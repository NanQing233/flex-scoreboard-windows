using System.Text.Encodings.Web;
using System.Text.Json;

namespace FlexScoreboard.Backend;

/// <summary>
/// Shared serializer settings. Web defaults produce the camelCase JSON the WinUI client
/// (JsonSerializerDefaults.Web) expects; enums stay numeric to match the Core model.
/// </summary>
public static class BackendJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
}
