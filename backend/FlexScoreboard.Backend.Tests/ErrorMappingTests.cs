using System.Text.Json;
using FlexScoreboard.Backend.Lxns;
using FlexScoreboard.Backend.Services;

namespace FlexScoreboard.Backend.Tests;

public class ErrorMappingTests
{
    [Theory]
    [InlineData(UpstreamFailureKind.Unauthorized, 502, "upstream_auth_failed", "密钥")]
    [InlineData(UpstreamFailureKind.Forbidden, 403, "player_forbidden", "未开启读取玩家信息授权")]
    [InlineData(UpstreamFailureKind.BadRequest, 400, "invalid_player_id", "好友码无效")]
    [InlineData(UpstreamFailureKind.NotFound, 404, "player_not_found", "未找到该玩家")]
    [InlineData(UpstreamFailureKind.RateLimited, 429, "upstream_rate_limited", "频繁")]
    [InlineData(UpstreamFailureKind.Timeout, 504, "upstream_timeout", "超时")]
    [InlineData(UpstreamFailureKind.Network, 502, "upstream_unreachable", "无法连接")]
    [InlineData(UpstreamFailureKind.ServerError, 502, "upstream_error", "暂时不可用")]
    [InlineData(UpstreamFailureKind.BadResponse, 502, "upstream_error", "暂时不可用")]
    public void Player_failures_map_to_the_documented_local_status_and_error_code(
        UpstreamFailureKind kind,
        int expectedStatus,
        string expectedCode,
        string expectedMessageFragment)
    {
        var error = ErrorMapper.MapPlayerFailure(new UpstreamException(kind, 418), isQq: false);

        Assert.Equal(expectedStatus, error.StatusCode);
        Assert.Equal(expectedCode, error.Code);
        Assert.Contains(expectedMessageFragment, error.Message);
        Assert.False(string.IsNullOrWhiteSpace(error.Message));
    }

    [Fact]
    public void Qq_player_failures_use_qq_specific_messages()
    {
        var forbidden = ErrorMapper.MapPlayerFailure(new UpstreamException(UpstreamFailureKind.Forbidden, 403), isQq: true);
        var badRequest = ErrorMapper.MapPlayerFailure(new UpstreamException(UpstreamFailureKind.BadRequest, 400), isQq: true);
        var notFound = ErrorMapper.MapPlayerFailure(new UpstreamException(UpstreamFailureKind.NotFound, 404), isQq: true);

        Assert.Equal("player_forbidden", forbidden.Code);
        Assert.Contains("未开启读取玩家信息授权", forbidden.Message);
        Assert.Equal("invalid_player_id", badRequest.Code);
        Assert.Contains("QQ", badRequest.Message);
        Assert.Equal("player_not_found", notFound.Code);
        Assert.Contains("QQ", notFound.Message);
    }

    [Fact]
    public void Error_response_serializes_to_error_and_message_camel_case_fields()
    {
        var json = JsonSerializer.Serialize(new ErrorResponse("invalid_mode", "不支持的方式"), BackendJson.Options);

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        Assert.Equal(new[] { "error", "message" }, root.EnumerateObject().Select(p => p.Name).ToArray());
        Assert.Equal("invalid_mode", root.GetProperty("error").GetString());
        Assert.Equal("不支持的方式", root.GetProperty("message").GetString());
    }

    [Fact]
    public void Local_request_errors_have_expected_status_and_codes()
    {
        Assert.Equal((400, "invalid_mode"), (ErrorMapper.InvalidMode().StatusCode, ErrorMapper.InvalidMode().Code));
        Assert.Equal((400, "invalid_value"), (ErrorMapper.InvalidValue().StatusCode, ErrorMapper.InvalidValue().Code));
        Assert.Equal((400, "invalid_request"), (ErrorMapper.InvalidRequest("bad").StatusCode, ErrorMapper.InvalidRequest("bad").Code));
        Assert.Equal((404, "player_not_found"), (ErrorMapper.PlayerNotFound().StatusCode, ErrorMapper.PlayerNotFound().Code));
        Assert.Equal((500, "internal_error"), (ErrorMapper.Internal().StatusCode, ErrorMapper.Internal().Code));
        Assert.All(
            new[] { ErrorMapper.InvalidMode(), ErrorMapper.InvalidValue(), ErrorMapper.InvalidRequest("bad"), ErrorMapper.PlayerNotFound(), ErrorMapper.Internal() },
            error => Assert.False(string.IsNullOrWhiteSpace(error.Message)));
    }

    [Fact]
    public void Upstream_exception_carries_no_raw_body_or_key()
    {
        var exception = new UpstreamException(UpstreamFailureKind.Unauthorized, 401);

        Assert.Null(exception.InnerException);
        Assert.Equal("Upstream request failed: Unauthorized", exception.Message);
        Assert.DoesNotContain("Bearer", exception.ToString());
    }
}
