using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using FluentAssertions;
using Microsoft.IdentityModel.Tokens;

namespace ReadyStackGo.IntegrationTests.Sso;

/// <summary>
/// The second issuer of the test identity provider: no PAR, an id token with the subject only
/// (ES256) and the identity claims at the UserInfo endpoint, depending on the granted scopes.
/// The sign-in tests of UserInfo templates rely on these rules.
/// </summary>
public partial class UserInfoIssuerTests : IAsyncLifetime
{
    private const string Issuer = TestIdentityProviderHost.UserInfoIssuer;
    private static readonly string RedirectUri = TestIdentityProviderHost.RedirectUri("ams-identity");

    private TestIdentityProviderHost _idp = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _idp = await TestIdentityProviderHost.StartAsync();
        _client = _idp.CreateBrowserClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _idp.DisposeAsync();
    }

    [Fact]
    public async Task Discovery_HasPathIssuerWithoutSlash_UserInfo_AndNoPar()
    {
        var doc = await _client.GetFromJsonAsync<JsonElement>($"{Issuer}/.well-known/openid-configuration");

        doc.GetProperty("issuer").GetString().Should().Be(Issuer).And.NotEndWith("/");
        doc.GetProperty("authorization_endpoint").GetString().Should().Be($"{Issuer}/authorize");
        doc.GetProperty("token_endpoint").GetString().Should().Be($"{Issuer}/token");
        doc.GetProperty("userinfo_endpoint").GetString().Should().Be($"{Issuer}/userinfo");
        doc.GetProperty("jwks_uri").GetString().Should().Be($"{Issuer}/.well-known/jwks");
        doc.TryGetProperty("pushed_authorization_request_endpoint", out _).Should().BeFalse();
        doc.GetProperty("require_pushed_authorization_requests").GetBoolean().Should().BeFalse();
        doc.GetProperty("id_token_signing_alg_values_supported").EnumerateArray().Select(a => a.GetString()).Should().Equal("ES256");
        doc.GetProperty("token_endpoint_auth_methods_supported").EnumerateArray().Select(a => a.GetString()).Should().Equal("client_secret_post");
        doc.GetProperty("scopes_supported").EnumerateArray().Select(s => s.GetString()).Should().NotContain("openid");
    }

    [Fact]
    public async Task Jwks_ContainsOnlyThePublicEcKey()
    {
        var jwks = await _client.GetFromJsonAsync<JsonElement>($"{Issuer}/.well-known/jwks");

        var key = jwks.GetProperty("keys").EnumerateArray().Should().ContainSingle().Subject;
        key.GetProperty("kty").GetString().Should().Be("EC");
        key.GetProperty("crv").GetString().Should().Be("P-256");
        key.TryGetProperty("d", out _).Should().BeFalse("the private key never leaves the provider");
    }

    [Fact]
    public async Task Authorize_ShowsTestUsersAndCancel()
    {
        var page = await _client.GetAsync(AuthorizeUrl("challenge"));

        var html = await page.Content.ReadAsStringAsync();
        page.StatusCode.Should().Be(HttpStatusCode.OK, html);
        html.Should().Contain(">Sign in as Alex Verified</button>")
            .And.Contain(">Sign in as Uma Unverified</button>")
            .And.Contain(">Cancel</button>")
            .And.Contain($"action=\"{Issuer}/authorize/decision\"");
    }

    [Theory]
    [InlineData("client_id", "unknown-client", "client_id is unknown")]
    [InlineData("redirect_uri", "http://localhost:5000/api/auth/oidc/other/callback", "not registered")]
    [InlineData("response_type", "token", "response_type=code")]
    [InlineData("scope", "profile email", "must contain openid")]
    [InlineData("code_challenge_method", "plain", "S256")]
    [InlineData("code_challenge", "", "S256")]
    public async Task Authorize_WithAnInvalidRequest_ShowsAnErrorAndNeverRedirects(string parameter, string value, string expected)
    {
        var page = await _client.GetAsync(AuthorizeUrl("challenge", change: (parameter, value)));

        page.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await page.Content.ReadAsStringAsync()).Should().Contain(expected);
    }

    [Fact]
    public async Task FullCodeFlow_IdTokenCarriesOnlyTheSubject_SignedWithEs256()
    {
        var (verifier, challenge) = Pkce();
        var code = await SignInAsync(challenge, "alex", nonce: "n-123", state: "s-1");

        var response = await RedeemAsync(code, verifier);

        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("access_token").GetString().Should().NotBeNullOrEmpty();
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(body.GetProperty("id_token").GetString()!);
        jwt.Header.Alg.Should().Be(SecurityAlgorithms.EcdsaSha256);
        jwt.Issuer.Should().Be(Issuer);
        jwt.Audiences.Should().Equal(TestIdentityProviderHost.ManualClientId);
        jwt.Claims.First(c => c.Type == "sub").Value.Should().Be("sub-alex-verified");
        jwt.Claims.First(c => c.Type == "nonce").Value.Should().Be("n-123");
        jwt.Claims.Select(c => c.Type).Should().NotContain(["email", "email_verified", "preferred_username", "name", "nickname"]);
    }

    [Fact]
    public async Task UserInfo_WithProfileAndEmailScopes_ReturnsAllClaims()
    {
        var claims = await UserInfoOfAsync("alex", "openid profile email");

        claims.GetProperty("sub").GetString().Should().Be("sub-alex-verified");
        claims.GetProperty("email").GetString().Should().Be("alex@example.com");
        claims.GetProperty("email_verified").ValueKind.Should().Be(JsonValueKind.True);
        claims.GetProperty("preferred_username").GetString().Should().Be("alex");
        claims.GetProperty("name").GetString().Should().Be("Alex Verified");
        claims.GetProperty("nickname").GetString().Should().Be("Alex V.");
    }

    [Fact]
    public async Task UserInfo_ForUnverifiedUser_SaysNotVerified_AndUserWithoutUsernameHasNone()
    {
        (await UserInfoOfAsync("uma", "openid profile email")).GetProperty("email_verified").ValueKind.Should().Be(JsonValueKind.False);
        (await UserInfoOfAsync("noah", "openid profile email")).TryGetProperty("preferred_username", out _).Should().BeFalse();
    }

    [Theory]
    [InlineData("openid", new string[0], new[] { "email", "email_verified", "name", "preferred_username" })]
    [InlineData("openid profile", new[] { "name", "preferred_username" }, new[] { "email", "email_verified" })]
    [InlineData("openid email", new[] { "email", "email_verified" }, new[] { "name", "preferred_username" })]
    public async Task UserInfo_ReturnsOnlyTheClaimsOfTheGrantedScopes(string scope, string[] present, string[] absent)
    {
        var claims = await UserInfoOfAsync("alex", scope);

        claims.GetProperty("sub").GetString().Should().Be("sub-alex-verified");
        var names = claims.EnumerateObject().Select(p => p.Name).ToList();
        present.Should().BeSubsetOf(names);
        names.Should().NotContain(absent);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Bearer unknown-token")]
    [InlineData("Token some-other-scheme")]
    public async Task UserInfo_WithoutAValidBearerToken_Returns401(string? authorization)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{Issuer}/userinfo");
        if (authorization != null)
        {
            request.Headers.Authorization = AuthenticationHeaderValue.Parse(authorization);
        }

        var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.ToString().Should().Contain("invalid_token");
    }

    [Fact]
    public async Task Token_WithWrongVerifier_IsInvalidGrant_AndTheCodeIsSingleUse()
    {
        var (verifier, challenge) = Pkce();

        (await ErrorOf(await RedeemAsync(await SignInAsync(challenge, "alex"), "wrong-verifier"))).Should().Be("invalid_grant");

        var code = await SignInAsync(challenge, "alex");
        (await RedeemAsync(code, verifier)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await ErrorOf(await RedeemAsync(code, verifier))).Should().Be("invalid_grant");
    }

    [Fact]
    public async Task Token_WithWrongSecret_IsInvalidClient()
    {
        var (verifier, challenge) = Pkce();
        var code = await SignInAsync(challenge, "alex");

        var response = await RedeemAsync(code, verifier, secret: "wrong");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await ErrorOf(response)).Should().Be("invalid_client");
    }

    [Fact]
    public async Task IdTokenCarriesClaims_PutsTheClaimsOfTheGrantedScopesIntoTheIdToken_AndUserInfoStillAnswers()
    {
        _idp.IdTokenCarriesClaims = true;
        var (verifier, challenge) = Pkce();

        var response = await RedeemAsync(await SignInAsync(challenge, "alex", "openid email", nonce: "n-1"), verifier);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(body.GetProperty("id_token").GetString()!);
        jwt.Claims.First(c => c.Type == "email").Value.Should().Be("alex@example.com");
        jwt.Claims.First(c => c.Type == "email_verified").Value.Should().Be("true");
        jwt.Claims.First(c => c.Type == "nonce").Value.Should().Be("n-1");
        jwt.Claims.Select(c => c.Type).Should().NotContain(["name", "preferred_username"], "the scope profile was not granted");
        (await UserInfoOfAsync("alex", "openid profile email")).GetProperty("email").GetString().Should().Be("alex@example.com");
    }

    [Fact]
    public async Task Cancel_RedirectsWithAccessDeniedStateAndIssuer()
    {
        var request = await RequestIdAsync(AuthorizeUrl("challenge", state: "s-9"));

        var response = await _client.PostAsync($"{Issuer}/authorize/decision", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["request"] = request,
            ["cancel"] = "true"
        }));

        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        var query = System.Web.HttpUtility.ParseQueryString(response.Headers.Location!.Query);
        query["error"].Should().Be("access_denied");
        query["state"].Should().Be("s-9");
        query["iss"].Should().Be(Issuer);
        query["code"].Should().BeNull();
    }

    [Fact]
    public async Task AuthorizationRequest_IsSingleUse()
    {
        var request = await RequestIdAsync(AuthorizeUrl("challenge"));
        var form = new Dictionary<string, string> { ["request"] = request, ["user"] = "alex" };

        (await _client.PostAsync($"{Issuer}/authorize/decision", new FormUrlEncodedContent(form))).StatusCode.Should().Be(HttpStatusCode.Redirect);
        (await _client.PostAsync($"{Issuer}/authorize/decision", new FormUrlEncodedContent(form))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task MainIssuer_IsUnchanged_StillRequiresParAndHasNoUserInfo()
    {
        var doc = await _client.GetFromJsonAsync<JsonElement>(".well-known/openid-configuration");

        doc.GetProperty("issuer").GetString().Should().Be(TestIdentityProviderHost.Issuer);
        doc.GetProperty("require_pushed_authorization_requests").GetBoolean().Should().BeTrue();
        doc.TryGetProperty("userinfo_endpoint", out _).Should().BeFalse();
    }

    // ------------------------------------------------------------------ helpers

    private static string AuthorizeUrl(string challenge, string scope = "openid profile email", string? nonce = null, string? state = null,
        (string Name, string Value)? change = null)
    {
        var parameters = new Dictionary<string, string>
        {
            ["client_id"] = TestIdentityProviderHost.ManualClientId,
            ["response_type"] = "code",
            ["scope"] = scope,
            ["redirect_uri"] = RedirectUri,
            ["code_challenge"] = challenge,
            ["code_challenge_method"] = "S256"
        };
        if (nonce != null) parameters["nonce"] = nonce;
        if (state != null) parameters["state"] = state;
        if (change is { } c) parameters[c.Name] = c.Value;
        return $"{Issuer}/authorize?" + string.Join("&", parameters.Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value)}"));
    }

    private async Task<string> RequestIdAsync(string authorizeUrl)
    {
        var page = await _client.GetAsync(authorizeUrl);
        var html = await page.Content.ReadAsStringAsync();
        page.StatusCode.Should().Be(HttpStatusCode.OK, html);
        var id = RequestField().Match(html).Groups[1].Value;
        id.Should().NotBeEmpty();
        return id;
    }

    /// <summary>Opens the authorize page, picks a user and returns the authorization code.</summary>
    private async Task<string> SignInAsync(string challenge, string user, string scope = "openid profile email", string? nonce = null, string? state = null)
    {
        var request = await RequestIdAsync(AuthorizeUrl(challenge, scope, nonce, state));
        var response = await _client.PostAsync($"{Issuer}/authorize/decision", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["request"] = request,
            ["user"] = user
        }));
        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        response.Headers.Location!.GetLeftPart(UriPartial.Path).Should().Be(RedirectUri);
        var query = System.Web.HttpUtility.ParseQueryString(response.Headers.Location!.Query);
        query["state"].Should().Be(state);
        query["iss"].Should().Be(Issuer);
        return query["code"]!;
    }

    private Task<HttpResponseMessage> RedeemAsync(string code, string verifier, string secret = TestIdentityProviderHost.ManualClientSecret) =>
        _client.PostAsync($"{Issuer}/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["redirect_uri"] = RedirectUri,
            ["client_id"] = TestIdentityProviderHost.ManualClientId,
            ["client_secret"] = secret,
            ["code_verifier"] = verifier
        }));

    private async Task<JsonElement> UserInfoOfAsync(string user, string scope)
    {
        var (verifier, challenge) = Pkce();
        var token = await RedeemAsync(await SignInAsync(challenge, user, scope), verifier);
        token.StatusCode.Should().Be(HttpStatusCode.OK, await token.Content.ReadAsStringAsync());
        var accessToken = (await token.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("access_token").GetString()!;

        using var request = new HttpRequestMessage(HttpMethod.Get, $"{Issuer}/userinfo");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        var response = await _client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<string?> ErrorOf(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetString();

    private static (string Verifier, string Challenge) Pkce()
    {
        var verifier = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));
        return (verifier, Base64UrlEncoder.Encode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))));
    }

    [GeneratedRegex("name=\"request\" value=\"([^\"]+)\"")]
    private static partial Regex RequestField();
}
