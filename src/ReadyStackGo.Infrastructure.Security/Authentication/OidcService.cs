using System.Collections.Concurrent;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using ReadyStackGo.Application.Services.Oidc;

namespace ReadyStackGo.Infrastructure.Security.Authentication;

/// <summary>
/// Generic OIDC authorization-code + PKCE client with pushed authorization requests
/// (RFC 9126). Uses each provider's discovery document for endpoints and signing keys, and
/// issues no session of its own — the caller mints the ReadyStackGo JWT after a successful
/// exchange. Identity claims come from the id token and, for providers with
/// <see cref="OidcProviderSettings.ClaimsFromUserInfo"/>, from the UserInfo endpoint.
/// All HTTP goes through the named client <see cref="IOidcService.HttpClientName"/>.
/// </summary>
public class OidcService : IOidcService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<OidcService> _logger;

    // One cached discovery manager per metadata address (refreshes signing keys automatically).
    private readonly ConcurrentDictionary<string, ConfigurationManager<OpenIdConnectConfiguration>> _configManagers = new();

    public OidcService(IHttpClientFactory httpClientFactory, ILogger<OidcService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<OidcAuthorizeResult> BuildAuthorizeUrlAsync(
        OidcProviderSettings provider,
        string redirectUri,
        string state,
        string nonce,
        string codeChallenge,
        CancellationToken cancellationToken = default)
    {
        var discovery = await GetConfigurationAsync(provider, cancellationToken);
        if (discovery.Configuration is not { } config)
        {
            return OidcAuthorizeResult.Failure(discovery.Error!, discovery.Description);
        }

        var parameters = new Dictionary<string, string>
        {
            ["client_id"] = provider.ClientId,
            ["response_type"] = "code",
            ["scope"] = provider.Scopes,
            ["redirect_uri"] = redirectUri,
            ["state"] = state,
            ["nonce"] = nonce,
            ["code_challenge"] = codeChallenge,
            ["code_challenge_method"] = "S256"
        };

        if (!OidcEndpointUrls.IsHttp(config.AuthorizationEndpoint))
        {
            return OidcAuthorizeResult.Failure(
                OidcErrorCodes.InvalidDiscovery,
                "The discovery document names no absolute http or https authorization endpoint.");
        }

        var usePar = provider.RequirePar || config.RequirePushedAuthorizationRequests;
        if (!usePar)
        {
            return OidcAuthorizeResult.Success($"{config.AuthorizationEndpoint}?{ToQuery(parameters)}");
        }

        if (!OidcEndpointUrls.IsHttp(config.PushedAuthorizationRequestEndpoint))
        {
            return OidcAuthorizeResult.Failure(
                OidcErrorCodes.ParNotSupported,
                "Pushed authorization requests are required, but the provider offers no PAR endpoint.");
        }

        var par = await PushAuthorizationRequestAsync(
            config.PushedAuthorizationRequestEndpoint, provider, parameters, cancellationToken);
        if (par.RequestUri == null)
        {
            return OidcAuthorizeResult.Failure(par.Error!, par.Description);
        }

        var query = ToQuery(new Dictionary<string, string>
        {
            ["client_id"] = provider.ClientId,
            ["request_uri"] = par.RequestUri
        });
        return OidcAuthorizeResult.Success($"{config.AuthorizationEndpoint}?{query}");
    }

    public async Task<OidcExchangeResult> ExchangeCodeAsync(
        OidcProviderSettings provider,
        string code,
        string redirectUri,
        string codeVerifier,
        string expectedNonce,
        CancellationToken cancellationToken = default)
    {
        var discovery = await GetConfigurationAsync(provider, cancellationToken);
        if (discovery.Configuration is not { } config)
        {
            return OidcExchangeResult.Failure(discovery.Error!, discovery.Description);
        }

        if (!OidcEndpointUrls.IsHttp(config.TokenEndpoint))
        {
            return OidcExchangeResult.Failure(OidcErrorCodes.InvalidDiscovery,
                "The discovery document names no absolute http or https token endpoint.");
        }

        var form = new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["redirect_uri"] = redirectUri,
            ["client_id"] = provider.ClientId,
            ["code_verifier"] = codeVerifier
        };
        if (!string.IsNullOrEmpty(provider.ClientSecret))
        {
            form["client_secret"] = provider.ClientSecret;
        }

        string json;
        try
        {
            using var response = await CreateClient().PostAsync(
                config.TokenEndpoint, new FormUrlEncodedContent(form), cancellationToken);
            json = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var (error, description) = ReadError(json);
                if ((int)response.StatusCode >= 500)
                {
                    return OidcExchangeResult.Failure(OidcErrorCodes.Unreachable, $"The token endpoint answered {(int)response.StatusCode}.");
                }
                return OidcExchangeResult.Failure(
                    error == "invalid_client" ? OidcErrorCodes.InvalidClient : OidcErrorCodes.Rejected,
                    description ?? error);
            }
        }
        catch (Exception ex) when (IsNetworkError(ex, cancellationToken))
        {
            _logger.LogWarning(ex, "OIDC provider {Provider}: token endpoint not reachable", provider.Name);
            return OidcExchangeResult.Failure(OidcErrorCodes.Unreachable, "The token endpoint could not be reached.");
        }

        string? idToken;
        string? accessToken;
        try
        {
            using var doc = JsonDocument.Parse(json);
            idToken = StringProperty(doc.RootElement, "id_token");
            accessToken = StringProperty(doc.RootElement, "access_token");
        }
        catch (JsonException)
        {
            return OidcExchangeResult.Failure(OidcErrorCodes.InvalidToken, "The token response is not valid JSON.");
        }

        if (string.IsNullOrEmpty(idToken))
        {
            return OidcExchangeResult.Failure(OidcErrorCodes.InvalidToken, "The token response contains no id_token.");
        }

        var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
        var validationParameters = new TokenValidationParameters
        {
            ValidIssuer = config.Issuer,
            ValidAudience = provider.ClientId,
            IssuerSigningKeys = config.SigningKeys,
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ClockSkew = TimeSpan.FromMinutes(5)
        };

        string subject;
        IdentityClaims claims;
        try
        {
            var principal = handler.ValidateToken(idToken, validationParameters, out _);

            // Replay protection: the nonce must match the one we sent in the challenge.
            if (principal.FindFirst("nonce")?.Value != expectedNonce)
            {
                return OidcExchangeResult.Failure(OidcErrorCodes.InvalidToken, "The nonce of the id token does not match.");
            }

            if (principal.FindFirst("sub")?.Value is not { Length: > 0 } sub)
            {
                return OidcExchangeResult.Failure(OidcErrorCodes.InvalidToken, "The id token has no subject.");
            }

            subject = sub;
            claims = IdentityClaims.FromIdToken(principal, provider.Claims);
        }
        catch (Exception ex) when (ex is SecurityTokenException or ArgumentException)
        {
            _logger.LogWarning(ex, "OIDC provider {Provider}: id token rejected", provider.Name);
            return OidcExchangeResult.Failure(OidcErrorCodes.InvalidToken, "The id token could not be validated.");
        }

        // UserInfo fills what the id token lacks; an id token with every claim needs no call.
        if (provider.ClaimsFromUserInfo && !claims.IsComplete)
        {
            var userInfo = await FetchUserInfoAsync(config.UserInfoEndpoint, provider, accessToken, subject, cancellationToken);
            if (userInfo.Claims is not { } fromUserInfo)
            {
                return OidcExchangeResult.Failure(userInfo.Error!, userInfo.Description);
            }
            claims = claims.CompletedBy(fromUserInfo);
        }

        return OidcExchangeResult.Success(
            new OidcUserInfo(
                subject,
                claims.Email?.Value,
                claims.EmailVerified?.Value ?? false,
                claims.Username?.Value,
                claims.DisplayName?.Value),
            claims.Sources);
    }

    /// <summary>
    /// Reads the claims of the signed-in user from the UserInfo endpoint (OpenID Connect Core
    /// 5.3) with the access token of the code exchange. The response only counts if its subject
    /// is the subject of the validated id token (5.3.2). The access token is used once and
    /// neither stored nor logged.
    /// </summary>
    private async Task<UserInfoResult> FetchUserInfoAsync(
        string? endpoint,
        OidcProviderSettings provider,
        string? accessToken,
        string subject,
        CancellationToken cancellationToken)
    {
        if (!OidcEndpointUrls.IsHttp(endpoint))
        {
            return UserInfoResult.Failure(OidcErrorCodes.UserInfoNotSupported,
                "Claims are read from the UserInfo endpoint, but the provider offers none.");
        }

        if (string.IsNullOrEmpty(accessToken))
        {
            return UserInfoResult.Failure(OidcErrorCodes.InvalidToken,
                "The token response contains no access_token for the UserInfo request.");
        }

        string json;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var response = await CreateClient().SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var status = (int)response.StatusCode;
                return UserInfoResult.Failure(
                    status >= 500 ? OidcErrorCodes.Unreachable : OidcErrorCodes.Rejected,
                    $"The UserInfo endpoint answered {status}.");
            }
            json = await response.Content.ReadAsStringAsync(cancellationToken);
        }
        catch (Exception ex) when (IsNetworkError(ex, cancellationToken))
        {
            _logger.LogWarning(ex, "OIDC provider {Provider}: UserInfo endpoint not reachable", provider.Name);
            return UserInfoResult.Failure(OidcErrorCodes.Unreachable, "The UserInfo endpoint could not be reached.");
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return UserInfoResult.Failure(OidcErrorCodes.InvalidToken, "The UserInfo response is not a JSON object.");
            }

            if (!string.Equals(StringProperty(root, "sub"), subject, StringComparison.Ordinal))
            {
                _logger.LogWarning("OIDC provider {Provider}: UserInfo response is about another subject than the id token", provider.Name);
                return UserInfoResult.Failure(OidcErrorCodes.InvalidToken,
                    "The UserInfo response is about another subject than the id token.");
            }

            return UserInfoResult.Success(IdentityClaims.FromUserInfo(root, provider.Claims));
        }
        catch (JsonException)
        {
            return UserInfoResult.Failure(OidcErrorCodes.InvalidToken, "The UserInfo response is not a JSON object.");
        }
    }

    private async Task<ParResult> PushAuthorizationRequestAsync(
        string endpoint,
        OidcProviderSettings provider,
        Dictionary<string, string> parameters,
        CancellationToken cancellationToken)
    {
        var form = new Dictionary<string, string>(parameters);
        if (!string.IsNullOrEmpty(provider.ClientSecret))
        {
            form["client_secret"] = provider.ClientSecret;
        }

        try
        {
            using var response = await CreateClient().PostAsync(endpoint, new FormUrlEncodedContent(form), cancellationToken);
            var json = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                try
                {
                    using var doc = JsonDocument.Parse(json);
                    if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                        doc.RootElement.TryGetProperty("request_uri", out var requestUri) &&
                        requestUri.ValueKind == JsonValueKind.String &&
                        requestUri.GetString() is { Length: > 0 } value)
                    {
                        return new ParResult(value, null, null);
                    }
                }
                catch (JsonException)
                {
                    // Fall through to the error below.
                }
                return new ParResult(null, OidcErrorCodes.Rejected, "The PAR endpoint returned no request_uri.");
            }

            if ((int)response.StatusCode >= 500)
            {
                return new ParResult(null, OidcErrorCodes.Unreachable, $"The PAR endpoint answered {(int)response.StatusCode}.");
            }

            var (error, description) = ReadError(json);
            return new ParResult(
                null,
                error == "invalid_client" || response.StatusCode == HttpStatusCode.Unauthorized
                    ? OidcErrorCodes.InvalidClient
                    : OidcErrorCodes.Rejected,
                description ?? error);
        }
        catch (Exception ex) when (IsNetworkError(ex, cancellationToken))
        {
            _logger.LogWarning(ex, "OIDC provider {Provider}: PAR endpoint not reachable", provider.Name);
            return new ParResult(null, OidcErrorCodes.Unreachable, "The PAR endpoint could not be reached.");
        }
    }

    private async Task<DiscoveryResult> GetConfigurationAsync(OidcProviderSettings provider, CancellationToken cancellationToken)
    {
        var metadataAddress = DiscoveryAddress(provider.Authority);

        var manager = _configManagers.GetOrAdd(metadataAddress, address =>
            new ConfigurationManager<OpenIdConnectConfiguration>(
                address,
                new OpenIdConnectConfigurationRetriever(),
                new HttpDocumentRetriever(CreateClient()) { RequireHttps = false }));

        try
        {
            return new DiscoveryResult(await manager.GetConfigurationAsync(cancellationToken), null, null);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // A failed fetch must not stick: the next call retries.
            _configManagers.TryRemove(metadataAddress, out _);
            // An HTTP answer below 500 (e.g. 404) means the document is missing, not that the
            // provider is unreachable; the retriever reports the status in the exception data.
            var status = HttpStatusOf(ex);
            var unreachable = status.HasValue
                ? (int)status.Value >= 500
                : HasInner<HttpRequestException>(ex) || HasInner<TaskCanceledException>(ex) || HasInner<IOException>(ex);
            _logger.LogWarning(ex, "OIDC provider {Provider}: discovery {Address} failed", provider.Name, metadataAddress);
            return unreachable
                ? new DiscoveryResult(null, OidcErrorCodes.Unreachable, "The provider could not be reached.")
                : new DiscoveryResult(null, OidcErrorCodes.InvalidDiscovery, "The discovery document could not be read.");
        }
    }

    internal static string DiscoveryAddress(string authority) =>
        $"{authority.TrimEnd('/')}/.well-known/openid-configuration";

    private HttpClient CreateClient() => _httpClientFactory.CreateClient(IOidcService.HttpClientName);

    private static string ToQuery(Dictionary<string, string> parameters) =>
        string.Join("&", parameters.Select(kvp => $"{Uri.EscapeDataString(kvp.Key)}={Uri.EscapeDataString(kvp.Value)}"));

    /// <summary>A string property of a JSON object; null for other JSON values (an array, a number, ...).</summary>
    private static string? StringProperty(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static (string? Error, string? Description) ReadError(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            return (StringProperty(root, "error"), StringProperty(root, "error_description"));
        }
        catch (JsonException)
        {
            return (null, null);
        }
    }

    private static bool IsNetworkError(Exception ex, CancellationToken cancellationToken) =>
        ex is HttpRequestException or IOException ||
        (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested);

    private static HttpStatusCode? HttpStatusOf(Exception ex)
    {
        for (var current = ex; current != null; current = current.InnerException)
        {
            if (current.Data.Contains(HttpDocumentRetriever.StatusCode) &&
                current.Data[HttpDocumentRetriever.StatusCode] is HttpStatusCode status)
            {
                return status;
            }
        }
        return null;
    }

    private static bool HasInner<T>(Exception ex) where T : Exception
    {
        for (var current = ex; current != null; current = current.InnerException)
        {
            if (current is T)
            {
                return true;
            }
        }
        return false;
    }

    private sealed record DiscoveryResult(OpenIdConnectConfiguration? Configuration, string? Error, string? Description);

    private sealed record UserInfoResult(IdentityClaims? Claims, string? Error, string? Description)
    {
        public static UserInfoResult Success(IdentityClaims claims) => new(claims, null, null);

        public static UserInfoResult Failure(string error, string description) => new(null, error, description);
    }

    /// <summary>A claim value and the source it was read from (<see cref="OidcClaimSource"/>).</summary>
    private readonly record struct Sourced<T>(T Value, string Source);

    /// <summary>
    /// The identity claims of one source (id token or UserInfo response), read by the claim names
    /// of the provider, or the claims of both merged. A claim is null when no source carries it;
    /// <see cref="EmailVerified"/> is null when no source says.
    /// </summary>
    private sealed record IdentityClaims(
        Sourced<string>? Email,
        Sourced<bool>? EmailVerified,
        Sourced<string>? Username,
        Sourced<string>? DisplayName)
    {
        private const string EmailVerifiedClaim = "email_verified";

        /// <summary>Every claim is there: asking another source could add nothing.</summary>
        public bool IsComplete => Email != null && EmailVerified != null && Username != null && DisplayName != null;

        public OidcClaimSources Sources => new(Email?.Source, EmailVerified?.Source, Username?.Source, DisplayName?.Source);

        public static IdentityClaims FromIdToken(ClaimsPrincipal principal, OidcClaimNames names)
        {
            Sourced<string>? Text(string name) =>
                principal.FindFirst(name)?.Value is { Length: > 0 } value ? new(value, OidcClaimSource.IdToken) : null;

            Sourced<bool>? verified = principal.FindFirst(EmailVerifiedClaim) is { } claim
                ? new(IsTrue(claim.Value), OidcClaimSource.IdToken)
                : null;
            return new IdentityClaims(Text(names.Email), verified, Text(names.Username), Text(names.DisplayName));
        }

        public static IdentityClaims FromUserInfo(JsonElement response, OidcClaimNames names)
        {
            Sourced<string>? Text(string name) =>
                StringProperty(response, name) is { Length: > 0 } value ? new(value, OidcClaimSource.UserInfo) : null;

            bool? value = response.TryGetProperty(EmailVerifiedClaim, out var element)
                ? element.ValueKind switch
                {
                    JsonValueKind.True => true,
                    JsonValueKind.False => false,
                    JsonValueKind.String => IsTrue(element.GetString()),
                    _ => null
                }
                : null;
            Sourced<bool>? verified = value is { } flag ? new(flag, OidcClaimSource.UserInfo) : null;
            return new IdentityClaims(Text(names.Email), verified, Text(names.Username), Text(names.DisplayName));
        }

        /// <summary>
        /// These claims win; <paramref name="other"/> fills what is missing. The email address and
        /// its "verified" flag always come from the same source: the other source may only
        /// confirm an address it names itself.
        /// </summary>
        public IdentityClaims CompletedBy(IdentityClaims other)
        {
            var (email, verified) = Email is not { } own
                ? (other.Email, other.EmailVerified)
                : (Email, EmailVerified ?? (SameAddress(own, other.Email) ? other.EmailVerified : null));
            return new IdentityClaims(email, verified, Username ?? other.Username, DisplayName ?? other.DisplayName);
        }

        private static bool SameAddress(Sourced<string> own, Sourced<string>? other) =>
            other is { } theirs && string.Equals(own.Value, theirs.Value, StringComparison.OrdinalIgnoreCase);

        private static bool IsTrue(string? value) => string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
    }

    private sealed record ParResult(string? RequestUri, string? Error, string? Description);
}
