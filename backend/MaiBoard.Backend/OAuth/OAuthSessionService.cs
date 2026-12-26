using System.Security.Cryptography;
using System.Text;
using MaiBoard.Backend.Services;

namespace MaiBoard.Backend.OAuth;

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
    private OAuthTokenState? _tokens;
    private PendingLogin? _pending;
    private int _generation;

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
        _tokens = store.Load();
    }

    public OAuthConfig Config => _config;

    public OAuthStatusResponse GetStatus()
    {
        OAuthTokenState? state;
        lock (_sync)
        {
            state = _tokens;
        }

        var configured = _config.IsConfigured;
        var authenticated = configured && state is not null;
        return new OAuthStatusResponse(
            Configured: configured,
            Authenticated: authenticated,
            RedirectUri: _config.RedirectUri,
            ConfigFile: _config.ConfigFile,
            User: authenticated ? state!.User : null,
            Scope: authenticated ? state!.Scope : null,
            ExpiresAt: authenticated ? state!.ExpiresAt : null,
            Error: configured ? null : _config.LoadError ?? OAuthErrors.NotConfiguredMessage);
    }

    public OAuthStartResponse Start()
    {
        EnsureConfigured();

        var state = Base64Url(RandomNumberGenerator.GetBytes(32));
        var verifier = Base64Url(RandomNumberGenerator.GetBytes(64));
        var challenge = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));

        lock (_sync)
        {
            // One pending login at a time: a new start replaces the previous state/verifier.
            _pending = new PendingLogin(state, verifier, _timeProvider.GetUtcNow());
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
        return new OAuthStartResponse(authorizeUrl, state, _config.RedirectUri);
    }

    public async Task<OAuthCallbackResult> HandleCallbackAsync(string? code, string? state, string? error, CancellationToken ct)
    {
        if (!_config.IsConfigured)
        {
            _logger?.LogWarning("OAuth login failed: not_configured");
            return new OAuthCallbackResult(false, OAuthPages.Failure("尚未配置落雪 OAuth 应用，请先在 MaiBoard 后端完成配置。"));
        }

        if (!string.IsNullOrWhiteSpace(error))
        {
            _logger?.LogWarning("OAuth login failed: authorization_error");
            var reason = string.Equals(error.Trim(), "access_denied", StringComparison.OrdinalIgnoreCase)
                ? "已取消授权，未完成登录。"
                : "授权未完成，请回到 MaiBoard 重新发起登录。";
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
            return new OAuthCallbackResult(false, OAuthPages.Failure("登录请求已过期或无效，请回到 MaiBoard 重新点击登录。"));
        }

        if (string.IsNullOrWhiteSpace(code))
        {
            _logger?.LogWarning("OAuth login failed: missing_code");
            return new OAuthCallbackResult(false, OAuthPages.Failure("未收到授权码，请回到 MaiBoard 重新点击登录。"));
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
            return new OAuthCallbackResult(false, OAuthPages.Failure("登录请求已取消，请回到 MaiBoard 重新点击登录。"));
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
    {
        EnsureConfigured();

        OAuthTokenState? state;
        lock (_sync)
        {
            state = _tokens;
        }

        if (state is null || string.IsNullOrWhiteSpace(state.AccessToken))
        {
            throw new ApiException(OAuthErrors.Required());
        }

        if (state.ExpiresAt - _timeProvider.GetUtcNow() <= RefreshSkew)
        {
            if (string.IsNullOrWhiteSpace(state.RefreshToken))
            {
                await ClearTokensAsync().ConfigureAwait(false);
                throw new ApiException(OAuthErrors.Required());
            }

            return await RefreshAsync(force: false, ct).ConfigureAwait(false);
        }

        return state.AccessToken;
    }

    public async Task<OAuthRefreshResponse> ForceRefreshAsync(CancellationToken ct)
    {
        await RefreshAsync(force: true, ct).ConfigureAwait(false);
        OAuthTokenState? state;
        lock (_sync)
        {
            state = _tokens;
        }

        return new OAuthRefreshResponse(
            Ok: true,
            Authenticated: state is not null,
            User: state?.User,
            Scope: state?.Scope,
            ExpiresAt: state?.ExpiresAt);
    }

    public async Task LogoutAsync()
    {
        await ClearTokensAsync(clearPending: true).ConfigureAwait(false);
        _logger?.LogInformation("OAuth logout ok");
    }

    /// <summary>
    /// Called when a data endpoint rejected the access token with 401. Clears the session only if
    /// the rejected token is still the current one (a concurrent refresh may have replaced it).
    /// </summary>
    public async Task InvalidateTokenAsync(string accessTokenUsed)
    {
        bool cleared;
        lock (_sync)
        {
            cleared = _tokens is not null
                && string.Equals(_tokens.AccessToken, accessTokenUsed, StringComparison.Ordinal);
            if (cleared)
            {
                _tokens = null;
                _generation++;
            }
        }

        if (cleared)
        {
            _store.Clear();
            _logger?.LogWarning("OAuth session invalidated");
        }

        await Task.CompletedTask.ConfigureAwait(false);
    }

    /// <summary>
    /// Called when an upstream resource request returns 401/invalid_token even though the local
    /// expiry time still looked valid (e.g. the token was revoked or the server clock differs).
    /// Forces one single-flight refresh and returns the new access token. If another caller has
    /// already rotated the token, that newer token is returned without issuing a second refresh.
    /// A failed refresh (invalid_grant) clears the session and surfaces 401 oauth_required.
    /// </summary>
    public async Task<string> RefreshAfterUnauthorizedAsync(string rejectedAccessToken, CancellationToken ct)
    {
        EnsureConfigured();

        OAuthTokenState? current;
        lock (_sync)
        {
            current = _tokens;
        }

        if (current is null || string.IsNullOrWhiteSpace(current.AccessToken))
        {
            throw new ApiException(OAuthErrors.Required());
        }

        if (!string.Equals(current.AccessToken, rejectedAccessToken, StringComparison.Ordinal)
            && current.ExpiresAt - _timeProvider.GetUtcNow() > RefreshSkew)
        {
            // Another request already refreshed while this one was in flight.
            return current.AccessToken;
        }

        if (string.IsNullOrWhiteSpace(current.RefreshToken))
        {
            await ClearTokensAsync().ConfigureAwait(false);
            throw new ApiException(OAuthErrors.Required());
        }

        // RefreshAsync is single-flight and rotates the refresh token exactly once per generation.
        return await RefreshAsync(force: true, ct).ConfigureAwait(false);
    }

    private async Task<string> RefreshAsync(bool force, CancellationToken ct)
    {
        EnsureConfigured();
        var observedGeneration = Volatile.Read(ref _generation);

        await _refreshLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            OAuthTokenState? state;
            lock (_sync)
            {
                state = _tokens;
            }

            if (state is null || string.IsNullOrWhiteSpace(state.RefreshToken))
            {
                await ClearTokensAsync().ConfigureAwait(false);
                throw new ApiException(OAuthErrors.Required());
            }

            var now = _timeProvider.GetUtcNow();
            var freshEnough = state.ExpiresAt - now > RefreshSkew;
            if (freshEnough && (!force || observedGeneration != Volatile.Read(ref _generation)))
            {
                // Another caller refreshed while we were waiting for the single-flight lock.
                return state.AccessToken;
            }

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
                    await ClearTokensAsync().ConfigureAwait(false);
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
                RefreshToken = string.IsNullOrWhiteSpace(response.RefreshToken) ? state.RefreshToken : response.RefreshToken!,
                ExpiresAt = now.AddSeconds(response.ExpiresIn > 0 ? response.ExpiresIn : 900),
                Scope = string.IsNullOrWhiteSpace(response.Scope) ? state.Scope : response.Scope!,
                TokenType = string.IsNullOrWhiteSpace(response.TokenType) ? state.TokenType : response.TokenType!,
                User = state.User,
            };

            try
            {
                _store.Save(updated);
            }
            catch (Exception ex)
            {
                _logger?.LogWarning("OAuth token save failed: {ErrorType}", ex.GetType().Name);
                throw new ApiException(OAuthErrors.Storage());
            }

            lock (_sync)
            {
                _tokens = updated;
                _generation++;
            }

            _logger?.LogInformation("OAuth token refreshed ok");
            return updated.AccessToken;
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

        try
        {
            _store.Save(state);
        }
        catch (Exception ex)
        {
            _logger?.LogWarning("OAuth token save failed: {ErrorType}", ex.GetType().Name);
            throw new ApiException(OAuthErrors.Storage());
        }

        lock (_sync)
        {
            _tokens = state;
            _generation++;
            if (ReferenceEquals(_pending, pending))
            {
                _pending = null;
            }
        }

        _logger?.LogInformation("OAuth login ok");
    }

    private async Task ClearTokensAsync(bool clearPending = false)
    {
        lock (_sync)
        {
            _tokens = null;
            _generation++;
            if (clearPending)
            {
                _pending = null;
            }
        }

        _store.Clear();
        await Task.CompletedTask.ConfigureAwait(false);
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
