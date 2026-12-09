using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using Microsoft.IdentityModel.Tokens;

namespace ReadyStackGo.TestIdentityProvider;

/// <summary>
/// A second issuer of the test identity provider, at <c>{issuer}identity/main/oidc</c>. It
/// differs from the main issuer in everything a template can express or the client must cope
/// with:
/// <list type="bullet">
/// <item>the issuer has a path and no trailing slash,</item>
/// <item>no pushed authorization requests: the authorization request travels in the address,</item>
/// <item>the id token carries only the subject and is signed with ES256,</item>
/// <item>email and profile claims come from <c>/userinfo</c>, depending on the granted scopes.</item>
/// </list>
/// With <see cref="ProviderState.IdTokenCarriesClaims"/> the id token carries these claims as
/// well, like a provider that does not need its UserInfo endpoint for a sign-in.
/// Clients and test users are shared with the main issuer.
/// </summary>
internal static class UserInfoIssuer
{
    /// <summary>Path of the issuer below the base address of the provider.</summary>
    public const string Path = "/identity/main/oidc";

    public static void Map(WebApplication app, ProviderState state)
    {
        var issuer = state.UserInfoIssuer;
        var group = app.MapGroup(Path);

        group.MapGet("/.well-known/openid-configuration", () => Results.Json(new Dictionary<string, object>
        {
            ["issuer"] = issuer,
            ["authorization_endpoint"] = $"{issuer}/authorize",
            ["token_endpoint"] = $"{issuer}/token",
            ["userinfo_endpoint"] = $"{issuer}/userinfo",
            ["jwks_uri"] = $"{issuer}/.well-known/jwks",
            ["grant_types_supported"] = new[] { "authorization_code" },
            ["response_types_supported"] = new[] { "code" },
            ["response_modes_supported"] = new[] { "query" },
            ["id_token_signing_alg_values_supported"] = new[] { SecurityAlgorithms.EcdsaSha256 },
            ["code_challenge_methods_supported"] = new[] { "S256" },
            ["subject_types_supported"] = new[] { "public" },
            ["token_endpoint_auth_methods_supported"] = new[] { "client_secret_post" },
            // Not every provider lists "openid" among its scopes.
            ["scopes_supported"] = new[] { "email", "profile" },
            ["require_pushed_authorization_requests"] = false,
            ["authorization_response_iss_parameter_supported"] = true
        }));

        group.MapGet("/.well-known/jwks", () =>
        {
            var key = state.EcPublicKey;
            return Results.Json(new
            {
                keys = new[]
                {
                    new Dictionary<string, string>
                    {
                        ["kty"] = "EC",
                        ["use"] = "sig",
                        ["alg"] = SecurityAlgorithms.EcdsaSha256,
                        ["crv"] = "P-256",
                        ["kid"] = state.EcKeyId,
                        ["x"] = Base64UrlEncoder.Encode(key.Q.X!),
                        ["y"] = Base64UrlEncoder.Encode(key.Q.Y!)
                    }
                }
            });
        });

        group.MapGet("/authorize", (HttpRequest request) =>
        {
            var query = request.Query;
            string clientId = query["client_id"].ToString();
            string redirectUri = query["redirect_uri"].ToString();

            // An unknown client or redirect URI is never redirected to.
            if (!state.Clients.TryGetValue(clientId, out var client) || client.Revoked)
            {
                return Program.ErrorPage("The client_id is unknown.");
            }
            if (string.IsNullOrEmpty(redirectUri) || !client.RedirectUris.Contains(redirectUri, StringComparer.Ordinal))
            {
                return Program.ErrorPage($"The redirect_uri {redirectUri} is not registered for this client.");
            }
            if (query["response_type"] != "code")
            {
                return Program.ErrorPage("Only response_type=code is supported.");
            }

            string scope = query["scope"].ToString();
            if (!Scopes(scope).Contains("openid", StringComparer.Ordinal))
            {
                return Program.ErrorPage("The scope must contain openid.");
            }

            string challenge = query["code_challenge"].ToString();
            if (string.IsNullOrEmpty(challenge) || query["code_challenge_method"] != "S256")
            {
                return Program.ErrorPage("PKCE with code_challenge_method S256 is required.");
            }

            var requestId = ProviderState.NewToken();
            state.AuthorizationRequests[requestId] = new PushedRequest(
                client.ClientId, redirectUri, scope, Program.NullIfEmpty(query["state"]), Program.NullIfEmpty(query["nonce"]), challenge,
                DateTimeOffset.UtcNow + ProviderState.PushedRequestLifetime);

            return Program.SignInPage($"{issuer}/authorize/decision", "request", requestId, clientId);
        });

        group.MapPost("/authorize/decision", async (HttpRequest request) =>
        {
            var form = await request.ReadFormAsync();
            if (!state.AuthorizationRequests.TryRemove(form["request"].ToString(), out var pending) || pending.ExpiresAt < DateTimeOffset.UtcNow)
            {
                return Program.ErrorPage("The authorization request is unknown, expired or was already used.");
            }

            var parameters = new Dictionary<string, string?>();
            if (form["cancel"] == "true")
            {
                parameters["error"] = "access_denied";
            }
            else
            {
                var user = TestUsers.Find(form["user"]);
                if (user == null)
                {
                    return Program.ErrorPage("Unknown test user.");
                }

                var code = ProviderState.NewToken();
                state.UserInfoCodes[code] = new UserInfoGrant(pending.ClientId, pending.RedirectUri, pending.Scope, pending.Nonce,
                    pending.CodeChallenge, user, DateTimeOffset.UtcNow + ProviderState.CodeLifetime);
                parameters["code"] = code;
            }
            parameters["state"] = pending.State;
            parameters["iss"] = issuer;
            return Results.Redirect(Program.AppendQuery(pending.RedirectUri, parameters));
        });

        group.MapPost("/token", async (HttpRequest request) =>
        {
            var form = await request.ReadFormAsync();
            // Sign-ins of the management API (registration with credentials) come first.
            if (AmsIdentityManagement.TryPasswordGrant(form, state) is { } passwordGrant)
            {
                return passwordGrant;
            }

            var client = state.Authenticate(form["client_id"], form["client_secret"]);
            if (client == null)
            {
                return Program.OAuthError("invalid_client", "Client authentication failed.", StatusCodes.Status401Unauthorized);
            }

            if (form["grant_type"] != "authorization_code")
            {
                return Program.OAuthError("unsupported_grant_type", "Only authorization_code is supported.");
            }

            string code = form["code"].ToString();
            if (string.IsNullOrEmpty(code) || !state.UserInfoCodes.TryRemove(code, out var grant) || grant.ExpiresAt < DateTimeOffset.UtcNow)
            {
                return Program.OAuthError("invalid_grant", "The code is unknown, expired or was already used.");
            }

            if (!string.Equals(grant.ClientId, client.ClientId, StringComparison.Ordinal) ||
                !string.Equals(grant.RedirectUri, form["redirect_uri"].ToString(), StringComparison.Ordinal))
            {
                return Program.OAuthError("invalid_grant", "The code was issued to another client or redirect_uri.");
            }

            string verifier = form["code_verifier"].ToString();
            if (string.IsNullOrEmpty(verifier) || ProviderState.PkceChallenge(verifier) != grant.CodeChallenge)
            {
                return Program.OAuthError("invalid_grant", "The code_verifier does not match the code_challenge.");
            }

            var accessToken = ProviderState.NewToken();
            state.AccessTokens[accessToken] = new AccessGrant(grant.User, grant.Scope, DateTimeOffset.UtcNow + ProviderState.AccessTokenLifetime);

            return Results.Json(new
            {
                access_token = accessToken,
                token_type = "Bearer",
                expires_in = (int)ProviderState.AccessTokenLifetime.TotalSeconds,
                scope = grant.Scope,
                id_token = CreateIdToken(state, issuer, client.ClientId, grant)
            });
        });

        group.MapGet("/userinfo", (HttpRequest request) =>
        {
            var token = AuthenticationHeaderValue.TryParse(request.Headers.Authorization, out var header) &&
                        string.Equals(header.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase)
                ? header.Parameter
                : null;
            if (string.IsNullOrEmpty(token) || !state.AccessTokens.TryGetValue(token, out var grant) || grant.ExpiresAt < DateTimeOffset.UtcNow)
            {
                request.HttpContext.Response.Headers.WWWAuthenticate = "Bearer error=\"invalid_token\"";
                return Program.OAuthError("invalid_token", "The access token is missing, unknown or expired.", StatusCodes.Status401Unauthorized);
            }

            return Results.Json(IdentityClaims(grant.User, grant.Scope));
        });
    }

    private static string[] Scopes(string scope) => scope.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>The subject and, depending on the granted scopes, the profile and email claims of a user.</summary>
    private static Dictionary<string, object> IdentityClaims(TestUser user, string scope)
    {
        var scopes = Scopes(scope);
        var claims = new Dictionary<string, object> { ["sub"] = user.Subject };
        if (scopes.Contains("profile", StringComparer.Ordinal))
        {
            claims["name"] = user.Name;
            claims["nickname"] = user.Nickname;
            if (user.PreferredUsername != null)
            {
                claims["preferred_username"] = user.PreferredUsername;
            }
        }
        if (scopes.Contains("email", StringComparer.Ordinal))
        {
            claims["email"] = user.Email;
            claims["email_verified"] = user.EmailVerified;
        }
        return claims;
    }

    /// <summary>
    /// An id token with the subject only: no email, no profile claims, unless
    /// <see cref="ProviderState.IdTokenCarriesClaims"/> is switched on.
    /// </summary>
    private static string CreateIdToken(ProviderState state, string issuer, string clientId, UserInfoGrant grant)
    {
        var claims = state.IdTokenCarriesClaims
            ? IdentityClaims(grant.User, grant.Scope)
            : new Dictionary<string, object> { ["sub"] = grant.User.Subject };
        if (grant.Nonce != null)
        {
            claims["nonce"] = grant.Nonce;
        }

        var now = DateTime.UtcNow;
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = clientId,
            IssuedAt = now,
            NotBefore = now,
            Expires = now.AddMinutes(5),
            Claims = claims,
            SigningCredentials = new SigningCredentials(state.EcSigningKey, SecurityAlgorithms.EcdsaSha256)
        };
        return new JwtSecurityTokenHandler().CreateEncodedJwt(descriptor);
    }
}
