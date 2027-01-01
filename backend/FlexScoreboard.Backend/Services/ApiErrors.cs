using FlexScoreboard.Backend.Lxns;

namespace FlexScoreboard.Backend.Services;

public sealed record ApiError(int StatusCode, string Code, string Message);

/// <summary>Wire shape of every non-2xx response: <c>{ "error": "code", "message": "中文说明" }</c>.</summary>
public sealed record ErrorResponse(string Error, string Message);

/// <summary>Carries an <see cref="ApiError"/> out of the service layer; the endpoint turns it into JSON.</summary>
public sealed class ApiException : Exception
{
    public ApiException(ApiError error) : base(error.Code)
    {
        Error = error;
    }

    public ApiError Error { get; }
}

/// <summary>
/// Maps sanitized upstream failures to the local backend contract. Messages are fixed Chinese
/// strings for end users; upstream response text is never forwarded.
/// </summary>
public static class ErrorMapper
{
    public static ApiError MapPlayerFailure(UpstreamException ex, bool isQq) => ex.Kind switch
    {
        UpstreamFailureKind.Unauthorized => new ApiError(
            502,
            "upstream_auth_failed",
            "落雪开发者密钥无效或已过期，请检查后端密钥"),
        UpstreamFailureKind.Forbidden => new ApiError(
            403,
            "player_forbidden",
            isQq
                ? "玩家未开启读取玩家信息授权，无法通过 QQ 查询玩家资料"
                : "玩家未开启读取玩家信息授权，无法读取玩家资料"),
        UpstreamFailureKind.BadRequest => new ApiError(
            400,
            "invalid_player_id",
            isQq
                ? "QQ 号无效或尚未绑定查分器，请检查后重试"
                : "好友码无效，请检查后重试"),
        UpstreamFailureKind.NotFound => new ApiError(
            404,
            "player_not_found",
            isQq
                ? "未找到该玩家，请检查 QQ 号是否正确或玩家是否已绑定查分器"
                : "未找到该玩家，请检查好友码是否正确"),
        UpstreamFailureKind.RateLimited => new ApiError(
            429,
            "upstream_rate_limited",
            "落雪开发者 API 请求过于频繁，请稍后重试"),
        UpstreamFailureKind.Timeout => new ApiError(
            504,
            "upstream_timeout",
            "落雪开发者 API 响应超时，请稍后重试"),
        UpstreamFailureKind.Network => new ApiError(
            502,
            "upstream_unreachable",
            "无法连接落雪开发者 API，请检查网络后重试"),
        _ => new ApiError(
            502,
            "upstream_error",
            "落雪开发者 API 暂时不可用，请稍后重试"),
    };

    public static ApiError PlayerNotFound() => new(
        404,
        "player_not_found",
        "未找到该玩家，请检查好友码或 QQ 号是否正确");

    public static ApiError InvalidMode() => new(
        400,
        "invalid_mode",
        "不支持的查询方式，仅支持好友码（friendCode）或 QQ 号（qq）");

    public static ApiError InvalidValue() => new(
        400,
        "invalid_value",
        "请输入有效的好友码或 QQ 号（仅支持数字）");

    public static ApiError InvalidRequest(string message) => new(400, "invalid_request", message);

    public static ApiError Internal() => new(
        500,
        "internal_error",
        "本地后端发生内部错误，请稍后重试");
}
