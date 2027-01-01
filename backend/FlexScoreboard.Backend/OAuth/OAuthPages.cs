using System.Net;

namespace FlexScoreboard.Backend.OAuth;

/// <summary>Minimal Chinese callback pages. No scripts, no auto-close, no token/code/upstream text.</summary>
public static class OAuthPages
{
    public static string Success() => Render(
        "授权成功",
        "授权成功，请返回 Flex Scoreboard",
        "现在可以关闭此页面并回到 Flex Scoreboard。",
        isSuccess: true);

    public static string Failure(string reason) => Render(
        "授权失败",
        "授权失败",
        reason,
        isSuccess: false);

    private static string Render(string title, string heading, string message, bool isSuccess)
    {
        var accent = isSuccess ? "#1f8b4c" : "#c0392b";
        var safeTitle = WebUtility.HtmlEncode(title);
        var safeHeading = WebUtility.HtmlEncode(heading);
        var safeMessage = WebUtility.HtmlEncode(message);
        return "<!DOCTYPE html>\n"
            + "<html lang=\"zh-CN\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">"
            + $"<title>{safeTitle}</title>"
            + "<style>"
            + "body{margin:0;font-family:'Segoe UI','Microsoft YaHei',sans-serif;background:#f4f6f8;color:#1f2933;display:flex;align-items:center;justify-content:center;min-height:100vh}"
            + ".card{background:#fff;border-radius:16px;box-shadow:0 10px 30px rgba(15,23,42,.12);padding:36px 44px;max-width:520px;text-align:center}"
            + $"h1{{font-size:22px;margin:0 0 14px;color:{accent}}}"
            + "p{margin:0;line-height:1.7;font-size:15px;color:#475569}"
            + "</style></head><body><main class=\"card\">"
            + $"<h1>{safeHeading}</h1><p>{safeMessage}</p>"
            + "</main></body></html>";
    }
}
