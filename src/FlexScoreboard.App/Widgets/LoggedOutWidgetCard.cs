using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace FlexScoreboard.Widgets;

/// <summary>Neutral card for pinned widgets while nobody is signed in. It contains no player data.</summary>
public static class LoggedOutWidgetCard
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = false,
    };

    public static string Build(string? title = null, string? widgetSize = null)
    {
        var size = B15WidgetCard.NormalizeSize(widgetSize);
        var body = new JsonArray
        {
            new JsonObject
            {
                ["type"] = "TextBlock",
                ["text"] = string.IsNullOrWhiteSpace(title) ? "Flex 查分板" : title,
                ["size"] = "ExtraSmall",
                ["isSubtle"] = true,
                ["wrap"] = true,
                ["spacing"] = "None",
            },
            new JsonObject
            {
                ["type"] = "TextBlock",
                ["text"] = "未登录",
                ["size"] = size == "small" ? "Small" : "Medium",
                ["weight"] = "Bolder",
                ["wrap"] = true,
                ["spacing"] = "Small",
            },
            new JsonObject
            {
                ["type"] = "TextBlock",
                ["text"] = "请在 Flex 查分板登录账号后查看",
                ["size"] = "ExtraSmall",
                ["isSubtle"] = true,
                ["wrap"] = true,
                ["spacing"] = "None",
            },
        };

        var card = new JsonObject
        {
            ["$schema"] = "http://adaptivecards.io/schemas/adaptive-card.json",
            ["type"] = "AdaptiveCard",
            ["version"] = "1.5",
            ["body"] = body,
        };
        return card.ToJsonString(SerializerOptions);
    }
}
