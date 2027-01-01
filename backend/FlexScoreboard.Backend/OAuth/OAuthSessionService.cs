using System.Security.Cryptography;
using System.Text;
using FlexScoreboard.Backend.Services;

namespace FlexScoreboard.Backend.OAuth;

/// <summary>
/// Owns the OAuth login flow (PKCE S256 + state), token lifecycle (single-flight refresh with
/// rotation) and safe session status. Tokens and client secrets never leave this class except
/// through Authorization headers on the wire and the encrypted token file.
/// </summary>
public sealed class OAuthSessionService
{
    private static readonly TimeSpan PendingLifetime = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan RefreshSkew = TimeSpan.FromSeconds(60);

    private readonly OAuthConfig _config;
    private readonly LxnsOAuthApiClient _api;
    private readonly OAuthTokenStore _store;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<OAuthSessionService>? _logger;
    private readonly object _sync = new();
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private OAuthTokenState[] _accounts;
    private OAuthTokenState? Current => _accounts.FirstOrDefault();
    private PendingLogin? _pending;
    private long _selection;
    private string _sessionRevision = Guid.NewGuid().ToString("N");
    private string? _lastAuthorizedAccountId;

    public OAuthSessionService(
        OAuthConfig config,
        LxnsOAuthApiClient api,
        OAuthTokenStore store,
        TimeProvider? timeProvider = null,
        ILogger<OAuthSessionService>? logger = null)
    {
        _config = config;
        _api = api;
        _store = store;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _logger = logger;
        _accounts = store.LoadAccounts();
    }

    public OAuthConfig Config => _config;

    public OAuthStatusResponse GetStatus()
    {
        lock (_sync)
        {
            var state = _config.IsConfigured ? Current : null;
            var accounts = GetAccounts();
            return new OAuthStatusResponse(
                Configured: _config.IsConfigured,
                Authenticated: state is not null,
                RedirectUri: _config.RedirectUri,
                ConfigFile: _config.ConfigFile,
                User: state?.User,
                Scope: state?.Scope,
                ExpiresAt: state?.ExpiresAt,
                Error: _config.IsConfigured ? null : _config.LoadError ?? OAuthErrors.NotConfiguredMessage)
            {
                Accounts = accounts.Accounts,
                ActiveAccountId = accounts.ActiveAccountId,
                SessionRevision = _sessionRevision,
                LastAuthorizedAccountId = _lastAuthorizedAccountId,
            };
        }
    }

    public OAuthAccountsResponse GetAccounts()
    {
        lock (_sync)
        {
            if (!_config.IsConfigured) return new(null, []);
            return new(Current?.AccountId, _accounts.Select((grant, index) => new OAuthAccount(
                grant.AccountId, string.IsNullOrWhiteSpace(grant.User?.Name) ? "落雪账号" : grant.User.Name,
                index == 0)).ToArray());
        }
    }

    public OAuthAccountsResponse SwitchAccount(string? accountId)
    {
        EnsureConfigured();
        lock (_sync)
        {
            var selected = _accounts.FirstOrDefault(s => s.AccountId == accountId);
            if (selected is null) throw new ApiException(OAuthErrors.InvalidRequest("请选择已授权的落雪账号"));
            if (selected != Current)
            {
                Commit([selected, .. _accounts.Where(s => s != selected)]);
                _pending = null;
            }
            return GetAccounts();
        }
    }

    public OAuthStartResponse Start()
    {
        EnsureConfigured();

        var state = Base64Url(RandomNumberGenerator.GetBytes(32));
        var verifier = Base64Url(RandomNumberGenerator.GetBytes(64));
        var challenge = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));

        string revision;
        lock (_sync)
        {
            // One pending login at a time: a new start replaces the previous state/verifier.
            _pending = new PendingLogin(state, verifier, _timeProvider.GetUtcNow());
            revision = _sessionRevision;
        }

        var query = string.Join(
            "&",
            new (string Key, string Value)[]
            {
                ("response_type", "code"),
                ("client_id", _config.ClientId),
                ("redirect_uri", _config.RedirectUri),
                ("scope", _config.Scope),
                ("state", state),
                ("code_challenge", challenge),
                ("code_challenge_method", "S256"),
            }.Select(pair => $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value)}"));

        var authorizeUrl = $"{_config.BaseUrl.TrimEnd('/')}{OAuthConfig.AuthorizePath}?{query}";
        return new OAuthStartResponse(authorizeUrl, state, _config.RedirectUri, revision);
    }

    public async Task<OAuthCallbackResult> HandleCallbackAsync(string? code, string? state, string? error, CancellationToken ct)
    {
        if (!_config.IsConfigured)
        {
            _logger?.LogWarning("OAuth login failed: not_configured");
        return new OAuthCallbackResult(false, OAuthPages.Failure("尚未配置落雪 OAuth 应用，请先在 Flex Scoreboard 后端完成配置。"));
        }

        if (!string.IsNullOrWhiteSpace(error))
        {
            _logger?.LogWarning("OAuth login failed: authorization_error");
            var reason = string.Equals(error.Trim(), "access_denied", StringComparison.OrdinalIgnoreCase)
                ? "已取消授权，未完成登录。"
            : "授权未完成，请回到 Flex Scoreboard 重新发起登录。";
            return new OAuthCallbackResult(false, OAuthPages.Failure(reason));
        }

        PendingLogin? pending;
        lock (_sync)
        {
            pending = _pending;
        }

        if (pending is null || IsExpired(pending) || !FixedTimeEquals(pending.State, state))
        {
            _logger?.LogWarning("OAuth login failed: state_mismatch");
        return new OAuthCallbackResult(false, OAuthPages.Failure("登录请求已过期或无效，请回到 Flex Scoreboard 重新点击登录。"));
        }

        if (string.IsNullOrWhiteSpace(code))
        {
            _logger?.LogWarning("OAuth login failed: missing_code");
        return new OAuthCallbackResult(false, OAuthPages.Failure("未收到授权码，请回到 Flex Scoreboard 重新点击登录。"));
        }

        try
        {
            await CompleteLoginAsync(pending, code.Trim(), ct).ConfigureAwait(false);
            return new OAuthCallbackResult(true, OAuthPages.Success());
        }
        catch (ApiException ex)
        {
            _logger?.LogWarning("OAuth login failed: {ErrorCode}", ex.Error.Code);
            return new OAuthCallbackResult(false, OAuthPages.Failure(ex.Error.Message));
        }
        catch (OperationCanceledException)
        {
        return new OAuthCallbackResult(false, OAuthPages.Failure("登录请求已取消，请回到 Flex Scoreboard 重新点击登录。"));
        }
        catch (Exception ex)
        {
            _logger?.LogWarning("OAuth login failed: {ErrorType}", ex.GetType().Name);
            return new OAuthCallbackResult(false, OAuthPages.Failure("登录失败，请稍后重试。"));
        }
    }

    /// <summary>Manual paste-code flow: uses the verifier of the current pending login.</summary>
    public async Task<OAuthStatusResponse> ExchangeManuallyAsync(string? code, CancellationToken ct)
    {
        EnsureConfigured();

        var trimmed = (code ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            throw new ApiException(OAuthErrors.InvalidRequest("授权码不能为空"));
        }

        PendingLogin? pending;
        lock (_sync)
        {
            pending = _pending;
            if (pending is not null && IsExpired(pending))
            {
                _pending = null;
                pending = null;
            }
        }

        if (pending is null)
        {
            throw new ApiException(OAuthErrors.StateMissing());
        }

        await CompleteLoginAsync(pending, trimmed, ct).ConfigureAwait(false);
        return GetStatus();
    }

    /// <summary>Returns a valid access token, refreshing it proactively when it expires within 60 seconds.</summary>
    public async Task<string> GetAccessTokenAsync(CancellationToken ct)
        => (await GetGrantAsync(ct).ConfigureAwait(false)).State.AccessToken;

    internal sealed class Grant(OAuthTokenState state, long selection)
    {
        public OAuthTokenState State { get; } = state;
        public long Selection { get; } = selection;
    }

    private Grant Capture()
    {
        EnsureConfigured();
        lock (_sync)
        {
            return new Grant(Current ?? throw new ApiException(OAuthErrors.Required()), _selection);
        }
    }

    internal void CheckSelection(long selection)
    {
        lock (_sync)
        {
            if (selection != _selection)
                throw new ApiException(new ApiError(409, "account_changed", "当前账号已变更，请重新加载"));
        }
    }

    internal async Task<Grant> GetGrantAsync(CancellationToken ct)
    {
        var grant = Capture();
        if (grant.State.ExpiresAt - _timeProvider.GetUtcNow() > RefreshSkew) return grant;
        return await RefreshAsync(grant, ct).ConfigureAwait(false);
    }

    public async Task<OAuthRefreshResponse> ForceRefreshAsync(CancellationToken ct)
    {
        var grant = await RefreshAsync(Capture(), ct).ConfigureAwait(false);
        var state = grant.State;
        return new OAuthRefreshResponse(true, true, state.User, state.Scope, state.ExpiresAt);
    }

    public Task LogoutAsync()
    {
        lock (_sync)
        {
            if (Current is not null) Commit(_accounts[1..]);
            _pending = null;
        }
        _logger?.LogInformation("OAuth logout ok");
        return Task.CompletedTask;
    }

    internal Task InvalidateTokenAsync(Grant grant)
    {
        lock (_sync)
        {
            CheckSelection(grant.Selection);
            if (Current == grant.State) Commit(_accounts[1..]);
        }
        return Task.CompletedTask;
    }

    // Single-flight within a selection. A switch (even A -> B -> A) invalidates old retries.
    internal async Task<Grant> RefreshAsync(Grant grant, CancellationToken ct)
    {
        await _refreshLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var state = grant.State;
            lock (_sync)
            {
                CheckSelection(grant.Selection);
                if (Current != state) return Capture();
                if (string.IsNullOrWhiteSpace(state.RefreshToken))
                {
                    Commit(_accounts[1..]);
                    throw new ApiException(OAuthErrors.Required());
                }
            }

            var now = _timeProvider.GetUtcNow();

            OAuthTokenResponse response;
            try
            {
                response = await _api.RefreshTokenAsync(state.RefreshToken, ct).ConfigureAwait(false);
            }
            catch (OAuthTokenException ex)
            {
                _logger?.LogWarning("OAuth token refresh failed: {Kind}", ex.Kind);
                if (ex.Kind == OAuthTokenErrorKind.InvalidGrant)
                {
                    // Refresh tokens rotate and the old one is immediately invalid: force a new login.
                    await InvalidateTokenAsync(grant).ConfigureAwait(false);
                    throw new ApiException(OAuthErrors.Required());
                }

                throw new ApiException(ex.Kind == OAuthTokenErrorKind.InvalidClient ? OAuthErrors.UpstreamConfig() : OAuthErrors.Upstream());
            }
            catch (OAuthUpstreamException ex)
            {
                _logger?.LogWarning("OAuth token refresh failed: {Kind}", ex.Kind);
                throw new ApiException(OAuthErrors.Upstream());
            }

            var updated = new OAuthTokenState
            {
                AccessToken = response.AccessToken!,
                AccountId = state.AccountId,
                RefreshToken = string.IsNullOrWhiteSpace(response.RefreshToken) ? state.RefreshToken : response.RefreshToken!,
                ExpiresAt = now.AddSeconds(response.ExpiresIn > 0 ? response.ExpiresIn : 900),
                Scope = string.IsNullOrWhiteSpace(response.Scope) ? state.Scope : response.Scope!,
                TokenType = string.IsNullOrWhiteSpace(response.TokenType) ? state.TokenType : response.TokenType!,
                User = state.User,
            };

            lock (_sync)
            {
                // A rotated refresh token must follow its original grant even if now inactive.
                // A logout or reauthorization removes the reference and wins over this response.
                var index = Array.IndexOf(_accounts, state);
                if (index >= 0)
                {
                    var next = _accounts.ToArray();
                    next[index] = updated;
                    Commit(next, rotated: true);
                    _logger?.LogInformation("OAuth token refreshed ok");
                }
                CheckSelection(grant.Selection);
                return Capture();
            }
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    private async Task CompleteLoginAsync(PendingLogin pending, string code, CancellationToken ct)
    {
        OAuthTokenResponse token;
        try
        {
            token = await _api.ExchangeCodeAsync(code, pending.Verifier, _config.RedirectUri, ct).ConfigureAwait(false);
        }
        catch (OAuthTokenException ex)
        {
            _logger?.LogWarning("OAuth login failed: token_{Kind}", ex.Kind);
            throw new ApiException(ex.Kind switch
            {
                OAuthTokenErrorKind.InvalidGrant => OAuthErrors.ExchangeFailed(),
                OAuthTokenErrorKind.InvalidClient => OAuthErrors.UpstreamConfig(),
                _ => OAuthErrors.Upstream(),
            });
        }
        catch (OAuthUpstreamException ex)
        {
            _logger?.LogWarning("OAuth login failed: {Kind}", ex.Kind);
            throw new ApiException(OAuthErrors.Upstream());
        }

        OAuthUserInfo? user = null;
        try
        {
            user = OAuthMapper.MapUser(await _api.GetUserProfileAsync(token.AccessToken!, ct).ConfigureAwait(false));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Profile is best-effort; login still succeeds without it.
            _logger?.LogWarning("OAuth profile fetch failed: {ErrorType}", ex.GetType().Name);
        }

        var now = _timeProvider.GetUtcNow();
        var state = new OAuthTokenState
        {
            AccessToken = token.AccessToken!,
            RefreshToken = token.RefreshToken ?? string.Empty,
            ExpiresAt = now.AddSeconds(token.ExpiresIn > 0 ? token.ExpiresIn : 900),
            Scope = string.IsNullOrWhiteSpace(token.Scope) ? _config.Scope : token.Scope!,
            TokenType = string.IsNullOrWhiteSpace(token.TokenType) ? "Bearer" : token.TokenType!,
            User = user,
        };

        lock (_sync)
        {
            if (_pending != pending || IsExpired(pending)) throw new ApiException(OAuthErrors.StateMissing());
            ct.ThrowIfCancellationRequested();
            var next = _accounts.ToList();
            var index = string.IsNullOrWhiteSpace(user?.Id) ? -1 : next.FindIndex(s => s.User?.Id == user.Id);
            if (index >= 0)
            {
                state.AccountId = next[index].AccountId;
                next[index] = state;
            }
            else
            {
                if (!string.IsNullOrWhiteSpace(user?.Id)) state.AccountId = user.Id;
                next.Add(state);
            }
            Commit(next.ToArray());
            _pending = null;
            _sessionRevision = Guid.NewGuid().ToString("N");
            _lastAuthorizedAccountId = state.AccountId;
        }
        _logger?.LogInformation("OAuth login ok");
    }

    // All mutations are serialized by _sync. Publish only after durable storage succeeds.
    private void Commit(OAuthTokenState[] next, bool rotated = false)
    {
        try
        {
            _store.SaveAccounts(next);
        }
        catch (Exception ex)
        {
            _logger?.LogWarning("OAuth token save failed: {ErrorType}", ex.GetType().Name);
            throw new ApiException(OAuthErrors.Storage());
        }
        if (!rotated && Current != next.FirstOrDefault()) _selection++;
        _accounts = next;
        if (!_accounts.Any(s => s.AccountId == _lastAuthorizedAccountId)) _lastAuthorizedAccountId = null;
    }

    private void EnsureConfigured()
    {
        if (!_config.IsConfigured)
        {
            throw new ApiException(OAuthErrors.NotConfigured(_config.LoadError));
        }
    }

    private bool IsExpired(PendingLogin pending)
        => _timeProvider.GetUtcNow() - pending.CreatedAt > PendingLifetime;

    private static string Base64Url(byte[] bytes)
        => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static bool FixedTimeEquals(string expected, string? actual)
    {
        if (actual is null)
        {
            return false;
        }

        var left = Encoding.UTF8.GetBytes(expected);
        var right = Encoding.UTF8.GetBytes(actual);
        return left.Length == right.Length && CryptographicOperations.FixedTimeEquals(left, right);
    }

    private sealed record PendingLogin(string State, string Verifier, DateTimeOffset CreatedAt);
}
