namespace ReadyStackGo.Application.Services.Oidc;

/// <summary>
/// Drives the OIDC authorization-code flow against a provider's discovery document:
/// builds the authorize URL (with pushed authorization requests where required) and
/// exchanges the authorization code for a validated id token. Never throws for network or
/// provider errors; the results carry an <see cref="OidcErrorCodes"/> code instead.
/// </summary>
public interface IOidcService
{
    /// <summary>The name of the HttpClient used for all calls to identity providers.</summary>
    public const string HttpClientName = "Oidc";

    /// <summary>
    /// Builds the provider authorize URL for the authorization-code + PKCE flow. Uses PAR
    /// when the discovery requires it or the provider has <see cref="OidcProviderSettings.RequirePar"/>;
    /// the redirect then carries only client_id and request_uri.
    /// </summary>
    Task<OidcAuthorizeResult> BuildAuthorizeUrlAsync(
        OidcProviderSettings provider,
        string redirectUri,
        string state,
        string nonce,
        string codeChallenge,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Exchanges the authorization code for tokens, validates the id token (signature,
    /// issuer, audience, expiry, nonce) and returns the user info. With
    /// <see cref="OidcProviderSettings.ClaimsFromUserInfo"/> the claims the id token lacks are
    /// read from the provider's UserInfo endpoint, whose subject must match the id token; an id
    /// token that carries all of them needs no UserInfo call.
    /// </summary>
    Task<OidcExchangeResult> ExchangeCodeAsync(
        OidcProviderSettings provider,
        string code,
        string redirectUri,
        string codeVerifier,
        string expectedNonce,
        CancellationToken cancellationToken = default);
}

/// <summary>Machine-readable reasons of failed OIDC calls.</summary>
public static class OidcErrorCodes
{
    /// <summary>The provider could not be reached (DNS, connection, timeout, HTTP 5xx).</summary>
    public const string Unreachable = "unreachable";

    /// <summary>The discovery document is missing or invalid.</summary>
    public const string InvalidDiscovery = "invalid_discovery";

    /// <summary>PAR is required but the provider offers no PAR endpoint.</summary>
    public const string ParNotSupported = "par_not_supported";

    /// <summary>Claims are read from the UserInfo endpoint, but the provider offers none.</summary>
    public const string UserInfoNotSupported = "userinfo_not_supported";

    /// <summary>The provider rejected client ID or secret.</summary>
    public const string InvalidClient = "invalid_client";

    /// <summary>The provider rejected the request (PAR, token or UserInfo), for example the redirect URI.</summary>
    public const string Rejected = "rejected";

    /// <summary>
    /// The id token is missing or invalid (signature, issuer, audience, nonce), or the UserInfo
    /// response is unusable (no JSON object, another subject).
    /// </summary>
    public const string InvalidToken = "invalid_token";
}

public sealed record OidcAuthorizeResult(string? Url, string? Error, string? ErrorDescription = null)
{
    public bool Succeeded => Url != null;

    public static OidcAuthorizeResult Success(string url) => new(url, null);

    public static OidcAuthorizeResult Failure(string error, string? description = null) => new(null, error, description);
}

public sealed record OidcExchangeResult(OidcUserInfo? UserInfo, string? Error, string? ErrorDescription = null)
{
    public bool Succeeded => UserInfo != null;

    /// <summary>Where the claims of <see cref="UserInfo"/> came from; null on failure.</summary>
    public OidcClaimSources? ClaimSources { get; init; }

    public static OidcExchangeResult Success(OidcUserInfo userInfo, OidcClaimSources? claimSources = null) =>
        new(userInfo, null) { ClaimSources = claimSources };

    public static OidcExchangeResult Failure(string error, string? description = null) => new(null, error, description);
}
