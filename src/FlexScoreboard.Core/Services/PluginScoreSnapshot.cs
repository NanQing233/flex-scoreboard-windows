using System.Text.Json;

namespace FlexScoreboard.Core.Services;

/// <summary>An immutable, bounded view of one account's fetched score list.</summary>
public sealed class PluginScoreSnapshot
{
    public const int MaxPageSize = 300;
    public const int MaxScores = 100000;
    private readonly JsonElement[] _scores;

    public PluginScoreSnapshot(string game, string accountId, long version, IEnumerable<JsonElement> scores)
    {
        Game = game;
        AccountId = accountId;
        Version = version;
        Token = Guid.NewGuid().ToString("N");
        _scores = scores.Take(MaxScores + 1).Select(value => value.Clone()).ToArray();
        if (_scores.Length > MaxScores) throw new InvalidOperationException("成绩数量超过插件接口上限。");
    }

    public string Game { get; }
    public string AccountId { get; }
    public long Version { get; }
    public string Token { get; }

    public object Page(string accountId, long version, string game, string? token, int offset, int limit)
    {
        if (accountId != AccountId)
            throw new InvalidOperationException("成绩快照已失效：账号已切换，请从第一页（offset: 0）重新读取。");
        if (version != Version)
            throw new InvalidOperationException("成绩快照已失效：游戏数据已重新同步，请从第一页（offset: 0）重新读取。");
        if (game != Game)
            throw new InvalidOperationException($"成绩快照已失效：该 snapshot 属于 {Game}，不能用于 {game}，请从第一页（offset: 0）重新读取。");
        if (token != Token)
            throw new InvalidOperationException("成绩快照已失效：snapshot 标识无效或已过期，请从第一页（offset: 0）重新读取。");
        if (offset < 0)
            throw new ArgumentOutOfRangeException(nameof(offset), "offset 超出范围：必须是非负整数。");
        if (limit < 1 || limit > MaxPageSize)
            throw new ArgumentOutOfRangeException(nameof(limit), $"limit 超出范围：必须是 1 到 {MaxPageSize} 之间的整数。");
        var items = _scores.Skip(offset).Take(limit).ToArray();
        var next = (long)offset + items.Length;
        return new { game = Game, source = "lxns-oauth-scores", snapshot = Token, offset, limit,
            total = _scores.Length, nextOffset = next < _scores.Length ? (int?)next : null, items };
    }

    public static bool IsTrustedOrigin(string? source) =>
        Uri.TryCreate(source, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps && uri.Host.Equals("plugin.local", StringComparison.OrdinalIgnoreCase)
        && uri.IsDefaultPort && string.IsNullOrEmpty(uri.UserInfo);
}
