using System.Net;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using ReadyStackGo.Application.Services.IdentityProviders;
using ReadyStackGo.Application.Services.Oidc;
using ReadyStackGo.Infrastructure.Security.IdentityProviders;
using ReadyStackGo.UnitTests.TestSupport;

namespace ReadyStackGo.UnitTests.Infrastructure.IdentityProviders;

/// <summary>
/// Registration kind "ams-identity" against a fake ams.identity tenant: inputs and suggestion,
/// the four calls of the management API, "own or foreign", every error and that account name
/// and password never leave the sign-in request.
/// </summary>
public class AmsIdentityRegistrationMethodTests
{
    private const string Tenant = "https://identity.test/identity/main";
    private const string Authority = Tenant + "/oidc";
    private const string TokenEndpoint = Authority + "/token";
    private const string BaseUrl = "https://rsgo.example.com";
    private const string RedirectUri = BaseUrl + "/api/auth/oidc/ams-identity/callback";
    private const string Name = "rsgo.example.com";
    private const string Username = "alex.admin";
    private const string Password = "S3cret-Passw0rd!";
    private const string Secret = "client-secret-from-ams";

    private static readonly string DeploymentUrl = $"{Tenant}/api/v5/deployments/rsgo%3A{Name}";
    private static readonly string RegisterUrl = $"{DeploymentUrl}/register";
    private static readonly string SecretUrl = $"{Tenant}/api/v5/clients/rsgo%3A{Name}%3Aweb/client-secret";

    private readonly FakeHttpHandler _http = new();
    private readonly FakeHttpClientFactory _factory;
    private readonly AmsIdentityRegistrationMethod _method;

    public AmsIdentityRegistrationMethodTests()
    {
        _factory = new FakeHttpClientFactory(_http);
        _method = new AmsIdentityRegistrationMethod(
            new AmsIdentityManagementClient(_factory, NullLogger<AmsIdentityManagementClient>.Instance),
            NullLogger<AmsIdentityRegistrationMethod>.Instance);

        _http.MapJson($"{Authority}/.well-known/openid-configuration", $$"""{"issuer":"{{Authority}}","token_endpoint":"{{TokenEndpoint}}"}""");
        _http.MapJson(TokenEndpoint, """{"access_token":"mgmt-token","token_type":"Bearer","expires_in":300}""");
        _http.Map(DeploymentUrl, _ => new HttpResponseMessage(HttpStatusCode.NotFound));
        _http.Map(RegisterUrl, _ => new HttpResponseMessage(HttpStatusCode.NoContent));
        _http.MapJson(SecretUrl, JsonSerializer.Serialize(Secret));
    }

    private static RegistrationContext Context(
        string? username = Username, string? password = Password, string? name = Name,
        string authority = Authority, IReadOnlyCollection<string>? registeredInSession = null)
    {
        var values = new Dictionary<string, string>();
        if (username != null) values["username"] = username;
        if (password != null) values["password"] = password;
        if (name != null) values["registrationName"] = name;
        return new RegistrationContext(authority, "ams-identity", "ReadyStackGo (rsgo.example.com)", BaseUrl, RedirectUri,
            BaseUrl + "/api/sso/registration/callback", "state-1", new RegistrationInputValues(values), registeredInSession);
    }

    private static string Deployment(params (string id, string? homeUrl, string[] uris)[] services) => JsonSerializer.Serialize(new
    {
        id = $"rsgo:{Name}",
        productId = "rsgo",
        owner = "uid-someone",
        createdAt = "2026-11-01T10:00:00Z",
        updatedAt = "2026-11-01T10:00:00Z",
        services = services.Select(s => new { id = s.id, type = "Server", homeUrl = s.homeUrl, browserFlow = "Code", browserFlowLoginRedirectUris = s.uris })
    });

    private async Task<ClientRegistrationException> FailAsync(RegistrationContext? context = null)
    {
        var act = () => _method.StartAsync(context ?? Context(), CancellationToken.None);
        return (await act.Should().ThrowAsync<ClientRegistrationException>()).Which;
    }

    private bool Sent(string url, HttpMethod method) => _http.Requests.Any(r => r.Method == method && r.Uri.GetLeftPart(UriPartial.Path) == url);

    #region Kind and form

    [Fact]
    public void Kind_IsCredentials_AndObtainsCredentials()
    {
        _method.Kind.Should().Be(RegistrationKinds.AmsIdentity);
        _method.Interaction.Should().Be(RegistrationInteraction.Credentials);
        _method.ObtainsCredentials.Should().BeTrue();
    }

    [Fact]
    public void DescribeForm_NamesTheInputsInOrder_PasswordSecret_NameNamesTheRegistration()
    {
        var form = _method.DescribeForm(BaseUrl)!;

        form.Inputs.Select(i => i.Id).Should().Equal("username", "password", "registrationName");
        form.Inputs.Should().OnlyContain(i => i.Required);
        form.Inputs.Where(i => i.Secret).Select(i => i.Id).Should().Equal("password");
        form.NamingInput!.Id.Should().Be("registrationName");
        form.NamingInput.Suggestion.Should().Be("rsgo.example.com");
        form.Texts.WhatHappens.Should().Contain(l => l.Contains("{redirectUri}"));
    }

    [Theory]
    [InlineData("https://rsgo.example.com", "rsgo.example.com")]
    [InlineData("https://rsgo.example.com/", "rsgo.example.com")]
    [InlineData("http://server:8080", "server-8080")]
    [InlineData("http://localhost:5000", "localhost-5000")]
    [InlineData("https://RSGO.Example.COM", "rsgo.example.com")]
    [InlineData("http://[::1]:8080", "--1-8080")]
    [InlineData("https://rsgo.example.com:443", "rsgo.example.com")]
    public void SuggestName_HostInLowerCase_WithNonDefaultPort(string baseUrl, string expected)
    {
        AmsIdentityRegistrationMethod.SuggestName(baseUrl).Should().Be(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not a url")]
    [InlineData("ftp://files.example.com")]
    public void SuggestName_WithoutUsableBaseUrl_IsNull(string? baseUrl)
    {
        AmsIdentityRegistrationMethod.SuggestName(baseUrl).Should().BeNull();
    }

    [Fact]
    public void SuggestName_LongHost_IsCutTo60Characters()
    {
        var host = new string('a', 70) + ".example.com";

        var name = AmsIdentityRegistrationMethod.SuggestName($"https://{host}");

        name.Should().HaveLength(60);
        AmsIdentityRegistrationMethod.IsValidName(name).Should().BeTrue();
    }

    [Theory]
    [InlineData("rsgo.example.com", true)]
    [InlineData("server-8080", true)]
    [InlineData("-leading-dash", true)]
    [InlineData("a", true)]
    [InlineData("", false)]
    [InlineData("Upper", false)]
    [InlineData("with space", false)]
    [InlineData("with:colon", false)]
    [InlineData("umlaut-ä", false)]
    [InlineData(null, false)]
    public void IsValidName_FollowsTheDeploymentIdRule(string? name, bool valid)
    {
        AmsIdentityRegistrationMethod.IsValidName(name).Should().Be(valid);
    }

    [Fact]
    public void IsValidName_60CharactersValid_61Not()
    {
        AmsIdentityRegistrationMethod.IsValidName(new string('a', 60)).Should().BeTrue();
        AmsIdentityRegistrationMethod.IsValidName(new string('a', 61)).Should().BeFalse();
    }

    #endregion

    #region Success

    [Fact]
    public async Task Start_NewRegistration_SignsIn_Finds_Creates_ReadsSecret()
    {
        var start = await _method.StartAsync(Context(), CancellationToken.None);

        start.Kind.Should().Be(RegistrationStartKind.Completed);
        start.Client!.ClientId.Should().Be($"rsgo:{Name}:web");
        start.Client.ClientSecret.Should().Be(Secret);
        start.Client.RegistrationName.Should().Be(Name);
        start.Client.ConfirmedBy.Should().BeNull("the account name is never stored");

        _http.Requests.Select(r => $"{r.Method} {r.Uri.GetLeftPart(UriPartial.Path)}").Should().Equal(
            $"GET {Authority}/.well-known/openid-configuration",
            $"POST {TokenEndpoint}",
            $"GET {DeploymentUrl}",
            $"PUT {RegisterUrl}",
            $"GET {SecretUrl}");
    }

    [Fact]
    public async Task Start_SignIn_IsAPasswordGrantForTheCliClient_WithoutScopeOrSecret()
    {
        await _method.StartAsync(Context(), CancellationToken.None);

        var form = _http.RequestsTo(TokenEndpoint).Single().Form;
        form.Should().BeEquivalentTo(new Dictionary<string, string>
        {
            ["grant_type"] = "password",
            ["client_id"] = "ams.identity:cli",
            ["username"] = Username,
            ["password"] = Password
        });
    }

    [Fact]
    public async Task Start_ManagementCalls_CarryTheBearerToken_AndEscapeTheIds()
    {
        await _method.StartAsync(Context(), CancellationToken.None);

        var management = _http.Requests.Where(r => r.Uri.AbsolutePath.Contains("/api/v5/")).ToList();
        management.Should().HaveCount(3);
        management.Should().OnlyContain(r => r.Authorization == "Bearer mgmt-token");
        management.Should().OnlyContain(r => r.Uri.AbsoluteUri.Contains("rsgo%3A"), "the client library escapes the ids");
    }

    [Fact]
    public async Task Start_NewRegistration_PutsTheJsonBody_WithoutForceNewSecrets()
    {
        await _method.StartAsync(Context(), CancellationToken.None);

        var put = _http.Requests.Single(r => r.Method == HttpMethod.Put);
        put.Uri.Query.Should().BeEmpty();
        using var body = JsonDocument.Parse(put.Body!);
        var service = body.RootElement.GetProperty("services").EnumerateArray().Single();
        service.GetProperty("id").GetString().Should().Be("web");
        service.GetProperty("type").GetString().Should().Be("Server");
        service.GetProperty("name").GetString().Should().Be("ReadyStackGo");
        service.GetProperty("homeUrl").GetString().Should().Be(BaseUrl);
        service.GetProperty("browserFlow").GetString().Should().Be("Code");
        service.GetProperty("browserFlowLoginRedirectUris").EnumerateArray().Select(u => u.GetString()).Should().Equal(RedirectUri);
        service.GetProperty("directFlow").GetString().Should().Be("None");
        service.GetProperty("createScope").GetBoolean().Should().BeFalse();
        service.GetProperty("scopes").EnumerateArray()
            .Select(s => $"{s.GetProperty("name").GetString()}:{s.GetProperty("type").GetString()}")
            .Should().Equal("openid:Implicit", "profile:Implicit", "email:Implicit");
    }

    [Fact]
    public async Task Start_UsesTheRegistrationClientWithoutRedirects_ForEveryManagementCall()
    {
        await _method.StartAsync(Context(), CancellationToken.None);

        _factory.RequestedNames.Should().Equal(
            "Oidc",
            AmsIdentityManagementClient.HttpClientName,
            AmsIdentityManagementClient.HttpClientName,
            AmsIdentityManagementClient.HttpClientName,
            AmsIdentityManagementClient.HttpClientName);
    }

    [Fact]
    public async Task Start_TrimsAccountNameAndName_ButNotThePassword()
    {
        await _method.StartAsync(Context(username: "  alex.admin ", password: " pw with spaces ", name: " " + Name + " "), CancellationToken.None);

        var form = _http.RequestsTo(TokenEndpoint).Single().Form;
        form["username"].Should().Be("alex.admin");
        form["password"].Should().Be(" pw with spaces ");
        Sent(DeploymentUrl, HttpMethod.Get).Should().BeTrue();
    }

    [Fact]
    public async Task Start_AuthorityWithTrailingSlash_UsesTheSameTenant()
    {
        _http.MapJson($"{Authority}/.well-known/openid-configuration", $$"""{"token_endpoint":"{{TokenEndpoint}}"}""");

        var start = await _method.StartAsync(Context(authority: Authority + "/"), CancellationToken.None);

        start.Client!.ClientSecret.Should().Be(Secret);
        Sent(DeploymentUrl, HttpMethod.Get).Should().BeTrue();
    }

    #endregion

    #region Own or foreign

    [Fact]
    public async Task Start_ExistingWithThisRedirectUri_IsOwn_AndRenewsWithForceNewSecrets()
    {
        _http.MapJson(DeploymentUrl, Deployment(("web", BaseUrl, [RedirectUri])));

        var start = await _method.StartAsync(Context(), CancellationToken.None);

        start.Client!.ClientId.Should().Be($"rsgo:{Name}:web");
        _http.Requests.Single(r => r.Method == HttpMethod.Put).Uri.Query.Should().Be("?forceNewSecrets=true");
    }

    [Fact]
    public async Task Start_ExistingWithRelativeEntry_ResolvedAgainstHomeUrl_IsOwn()
    {
        _http.MapJson(DeploymentUrl, Deployment(("web", BaseUrl + "/", ["/api/auth/oidc/ams-identity/callback"])));

        await _method.StartAsync(Context(), CancellationToken.None);

        Sent(RegisterUrl, HttpMethod.Put).Should().BeTrue();
    }

    [Fact]
    public async Task Start_ExistingRegisteredInThisSession_IsOwn_EvenWithAnotherRedirectUri()
    {
        _http.MapJson(DeploymentUrl, Deployment(("web", "https://old.example.com", ["https://old.example.com/api/auth/oidc/ams-identity/callback"])));

        await _method.StartAsync(Context(registeredInSession: [$"rsgo:{Name}:web"]), CancellationToken.None);

        _http.Requests.Single(r => r.Method == HttpMethod.Put).Uri.Query.Should().Be("?forceNewSecrets=true");
    }

    public static TheoryData<string> ForeignDeployments => new()
    {
        Deployment(("web", "https://other.example.com", ["https://other.example.com/api/auth/oidc/ams-identity/callback"])),
        Deployment(("api", BaseUrl, [RedirectUri])),
        Deployment(("web", BaseUrl, ["https://rsgo.example.com/api/auth/oidc/*"])),
        Deployment(("web", BaseUrl, ["https://RSGO.example.com/api/auth/oidc/ams-identity/callback"])),
        Deployment(("web", BaseUrl, [])),
        Deployment()
    };

    [Theory]
    [MemberData(nameof(ForeignDeployments))]
    public async Task Start_ForeignDeployment_IsNameTaken_AndNothingIsChanged(string deployment)
    {
        _http.MapJson(DeploymentUrl, deployment);

        var ex = await FailAsync();

        ex.Code.Should().Be(ClientRegistrationErrors.RegistrationNameTaken);
        ex.Title.Should().Be($"The name {Name} is already taken");
        ex.InputMessages.Should().ContainKey("registrationName");
        _http.Requests.Should().NotContain(r => r.Method == HttpMethod.Put, "the PUT would replace a foreign deployment");
        Sent(SecretUrl, HttpMethod.Get).Should().BeFalse();
    }

    [Fact]
    public async Task Start_OtherClientIdInSession_DoesNotMakeAForeignDeploymentOwn()
    {
        _http.MapJson(DeploymentUrl, Deployment(("web", "https://other.example.com", ["https://other.example.com/cb"])));

        var ex = await FailAsync(Context(registeredInSession: ["rsgo:another-name:web"]));

        ex.Code.Should().Be(ClientRegistrationErrors.RegistrationNameTaken);
    }

    #endregion

    #region Errors before any call

    [Theory]
    [InlineData("https://identity.test/identity/main")]
    [InlineData("https://identity.test/identity/main/oidc/extra")]
    public async Task Start_AddressNotEndingInOidc_FailsBeforeAnyRequest(string authority)
    {
        var ex = await FailAsync(Context(authority: authority));

        ex.Code.Should().Be(ClientRegistrationErrors.RegistrationFailed);
        ex.Message.Should().Contain("/oidc");
        _http.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Start_TokenEndpointOnAnotherHost_FailsBeforeThePasswordIsSent()
    {
        _http.MapJson($"{Authority}/.well-known/openid-configuration", """{"token_endpoint":"https://evil.test/token"}""");

        var ex = await FailAsync();

        ex.Code.Should().Be(ClientRegistrationErrors.RegistrationFailed);
        _http.Requests.Should().ContainSingle("only the discovery was read");
    }

    [Fact]
    public async Task Start_DiscoveryWithoutTokenEndpoint_IsRegistrationFailed()
    {
        _http.MapJson($"{Authority}/.well-known/openid-configuration", """{"issuer":"x"}""");

        (await FailAsync()).Code.Should().Be(ClientRegistrationErrors.RegistrationFailed);
    }

    [Theory]
    [InlineData(null, Password, Name, "username")]
    [InlineData(Username, null, Name, "password")]
    [InlineData(Username, "   ", Name, "password")]
    [InlineData(Username, Password, null, "registrationName")]
    public async Task Start_MissingInput_IsInputMissing_WithoutRequest(string? username, string? password, string? name, string field)
    {
        var ex = await FailAsync(Context(username, password, name));

        ex.Code.Should().Be(ClientRegistrationErrors.InputMissing);
        ex.InputMessages.Should().ContainKey(field);
        _http.Requests.Should().BeEmpty();
    }

    [Theory]
    [InlineData("Upper.Case")]
    [InlineData("has space")]
    [InlineData("has:colon")]
    public async Task Start_InvalidName_IsInputsInvalid_WithoutRequest(string name)
    {
        var ex = await FailAsync(Context(name: name));

        ex.Code.Should().Be(ClientRegistrationErrors.InputsInvalid);
        ex.InputMessages["registrationName"].Should().Contain("lower-case");
        _http.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Start_UnknownInput_IsInputsInvalid()
    {
        var context = Context() with
        {
            Inputs = new RegistrationInputValues(new Dictionary<string, string>
            {
                ["username"] = Username, ["password"] = Password, ["registrationName"] = Name, ["extra"] = "x"
            })
        };

        (await FailAsync(context)).Code.Should().Be(ClientRegistrationErrors.InputsInvalid);
        _http.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Start_TooLongInput_IsInputsInvalid()
    {
        (await FailAsync(Context(password: new string('p', RegistrationInputValues.MaxLength + 1)))).Code
            .Should().Be(ClientRegistrationErrors.InputsInvalid);
    }

    #endregion

    #region Errors of the calls

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, """{"error":"invalid_grant","error_description":"bad credentials for alex.admin"}""")]
    [InlineData(HttpStatusCode.Unauthorized, """{"error":"invalid_grant"}""")]
    [InlineData(HttpStatusCode.Unauthorized, "")]
    // An unknown account, as a real tenant answers it.
    [InlineData(HttpStatusCode.BadRequest, """{"error":"invalid_request","error_description":"The specified username does not exist."}""")]
    public async Task Start_RejectedCredentials_IsCredentialsRejected(HttpStatusCode status, string body)
    {
        _http.Map(TokenEndpoint, _ => FakeHttpHandler.Json(body, status));

        var ex = await FailAsync();

        ex.Code.Should().Be(ClientRegistrationErrors.CredentialsRejected);
        ex.Title.Should().Be("ams.identity rejected the account name or password");
        ex.InputMessages.Keys.Should().BeEquivalentTo("username", "password");
        Sent(DeploymentUrl, HttpMethod.Get).Should().BeFalse();
    }

    [Theory]
    [InlineData("invalid_client")]
    [InlineData("unauthorized_client")]
    [InlineData("unsupported_grant_type")]
    public async Task Start_OtherOAuthError_IsRegistrationFailed_AndNeverShowsTheDescription(string error)
    {
        _http.Map(TokenEndpoint, _ => FakeHttpHandler.Json($$"""{"error":"{{error}}","error_description":"user alex.admin is not allowed"}""", HttpStatusCode.BadRequest));

        var ex = await FailAsync();

        ex.Code.Should().Be(ClientRegistrationErrors.RegistrationFailed);
        ex.Message.Should().Contain(error).And.NotContain("alex.admin");
    }

    [Fact]
    public async Task Start_SignInWithoutAccessToken_IsRegistrationFailed()
    {
        _http.MapJson(TokenEndpoint, """{"token_type":"Bearer"}""");

        (await FailAsync()).Code.Should().Be(ClientRegistrationErrors.RegistrationFailed);
    }

    [Theory]
    [InlineData(HttpStatusCode.MovedPermanently)]
    [InlineData(HttpStatusCode.TemporaryRedirect)]
    [InlineData(HttpStatusCode.PermanentRedirect)]
    public async Task Start_RedirectAtTheSignIn_IsRegistrationFailed_AndNothingFollows(HttpStatusCode status)
    {
        _http.Map(TokenEndpoint, _ =>
        {
            var response = new HttpResponseMessage(status);
            response.Headers.Location = new Uri("https://evil.test/token");
            return response;
        });

        var ex = await FailAsync();

        ex.Code.Should().Be(ClientRegistrationErrors.RegistrationFailed);
        _http.Requests.Should().HaveCount(2, "discovery and the sign-in; the redirect is not followed");
    }

    [Theory]
    [InlineData("deployment")]
    [InlineData("register")]
    [InlineData("secret")]
    public async Task Start_Forbidden_IsNotPermitted(string call)
    {
        var url = call switch { "deployment" => DeploymentUrl, "register" => RegisterUrl, _ => SecretUrl };
        _http.Map(url, _ => new HttpResponseMessage(HttpStatusCode.Forbidden));

        var ex = await FailAsync();

        ex.Code.Should().Be(ClientRegistrationErrors.NotPermitted);
        ex.Title.Should().Be("This account may not register clients");
        ex.Message.Should().Contain("manage deployments");
        ex.InputMessages.Should().ContainKey("username");
    }

    [Fact]
    public async Task Start_UnauthorizedAtTheManagementApi_IsRegistrationFailed()
    {
        _http.Map(DeploymentUrl, _ => new HttpResponseMessage(HttpStatusCode.Unauthorized));

        (await FailAsync()).Code.Should().Be(ClientRegistrationErrors.RegistrationFailed);
    }

    [Fact]
    public async Task Start_UnreadableDeployment_IsRegistrationFailed_WithoutPut()
    {
        _http.Map(DeploymentUrl, _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<html>", Encoding.UTF8, "text/html") });

        (await FailAsync()).Code.Should().Be(ClientRegistrationErrors.RegistrationFailed);
        _http.Requests.Should().NotContain(r => r.Method == HttpMethod.Put);
    }

    [Fact]
    public async Task Start_RefusedRegistration_ShowsTheReasonOfAmsIdentity()
    {
        _http.Map(RegisterUrl, _ => FakeHttpHandler.Json("""{"title":"Bad Request","detail":"The redirect uri is not allowed."}""", HttpStatusCode.BadRequest));

        var ex = await FailAsync();

        ex.Code.Should().Be(ClientRegistrationErrors.RegistrationFailed);
        ex.Message.Should().Contain("It refused the registration: The redirect uri is not allowed.");
    }

    [Fact]
    public async Task Start_RefusedRegistration_PlainTextReason_IsShown()
    {
        _http.Map(RegisterUrl, _ => new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = new StringContent("Redirect URI refused") });

        (await FailAsync()).Message.Should().Contain("Redirect URI refused");
    }

    [Fact]
    public async Task Start_RefusedRegistration_ReasonWithAnInputValue_IsDropped()
    {
        _http.Map(RegisterUrl, _ => new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = new StringContent($"user {Username} may not do this") });

        var ex = await FailAsync();

        ex.Message.Should().StartWith("It refused the registration. ").And.NotContain(Username);
    }

    [Fact]
    public async Task Start_RefusedRegistration_LongReason_IsCut()
    {
        _http.Map(RegisterUrl, _ => new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = new StringContent(new string('x', 500)) });

        var ex = await FailAsync();

        ex.Message.Should().Contain(new string('x', 200) + "…").And.NotContain(new string('x', 201));
    }

    /// <summary>
    /// The kind's texts name no way out: it depends on the place (a client ID and secret under
    /// Settings, the built-in sign-in in the wizard), so the UI adds it (E14).
    /// </summary>
    [Theory]
    [InlineData("oauth-error", "It does not allow this sign-in for registrations (invalid_client).")]
    [InlineData("refused-with-reason", "It refused the registration: The redirect uri is not allowed. Check the address of this installation.")]
    [InlineData("refused-without-reason", "It refused the registration. Check the address of this installation.")]
    [InlineData("unexpected-status", "It answered unexpectedly (409). Try again later.")]
    [InlineData("address", "The provider address must end with /oidc, and its token endpoint must be at the same address. Check the provider address.")]
    [InlineData("token-endpoint", "The provider address must end with /oidc, and its token endpoint must be at the same address. Check the provider address.")]
    [InlineData("not-permitted", "It needs the right to manage deployments in ams.identity.")]
    public async Task Start_FailureTexts_NameNoWayOut(string failure, string text)
    {
        RegistrationContext? context = null;
        switch (failure)
        {
            case "oauth-error":
                _http.Map(TokenEndpoint, _ => FakeHttpHandler.Json("""{"error":"invalid_client"}""", HttpStatusCode.BadRequest));
                break;
            case "refused-with-reason":
                _http.Map(RegisterUrl, _ => FakeHttpHandler.Json("""{"detail":"The redirect uri is not allowed."}""", HttpStatusCode.BadRequest));
                break;
            case "refused-without-reason":
                _http.Map(RegisterUrl, _ => new HttpResponseMessage(HttpStatusCode.BadRequest));
                break;
            case "unexpected-status":
                _http.Map(RegisterUrl, _ => new HttpResponseMessage(HttpStatusCode.Conflict));
                break;
            case "address":
                context = Context(authority: "https://identity.test/identity/main");
                break;
            case "token-endpoint":
                _http.MapJson($"{Authority}/.well-known/openid-configuration",
                    $$"""{"issuer":"{{Authority}}","token_endpoint":"https://elsewhere.test/token"}""");
                break;
            case "not-permitted":
                _http.Map(DeploymentUrl, _ => new HttpResponseMessage(HttpStatusCode.Forbidden));
                break;
        }

        var ex = await FailAsync(context);

        ex.Message.Should().Be(text);
        ex.Message.Should().NotContainAny("client ID", "instead", "This installation”");
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task Start_ServerError_IsUnreachable(HttpStatusCode status)
    {
        _http.Map(RegisterUrl, _ => new HttpResponseMessage(status));

        var ex = await FailAsync();

        ex.Code.Should().Be(ClientRegistrationErrors.Unreachable);
        ex.Title.Should().Be("ams.identity is not reachable");
    }

    [Fact]
    public async Task Start_NetworkError_IsUnreachable()
    {
        _http.MapThrow(TokenEndpoint, new HttpRequestException("connection refused"));

        (await FailAsync()).Code.Should().Be(ClientRegistrationErrors.Unreachable);
    }

    [Fact]
    public async Task Start_Timeout_IsUnreachable()
    {
        _http.MapThrow(DeploymentUrl, new TaskCanceledException("timeout"));

        (await FailAsync()).Code.Should().Be(ClientRegistrationErrors.Unreachable);
    }

    [Fact]
    public async Task Start_DiscoveryUnreachable_IsUnreachable_AndNoPasswordIsSent()
    {
        _http.MapThrow($"{Authority}/.well-known/openid-configuration", new HttpRequestException("no route"));

        (await FailAsync()).Code.Should().Be(ClientRegistrationErrors.Unreachable);
        Sent(TokenEndpoint, HttpMethod.Post).Should().BeFalse();
    }

    [Fact]
    public async Task Start_RegisterNotFound_IsRegistrationFailed()
    {
        _http.Map(RegisterUrl, _ => new HttpResponseMessage(HttpStatusCode.NotFound));

        (await FailAsync()).Code.Should().Be(ClientRegistrationErrors.RegistrationFailed);
    }

    [Fact]
    public async Task Start_Conflict_IsRegistrationFailed()
    {
        _http.Map(RegisterUrl, _ => new HttpResponseMessage(HttpStatusCode.Conflict));

        (await FailAsync()).Code.Should().Be(ClientRegistrationErrors.RegistrationFailed);
    }

    [Theory]
    [InlineData("""{"secret":"x"}""")]
    [InlineData("\"\"")]
    [InlineData("not json")]
    [InlineData("")]
    public async Task Start_SecretNotAJsonString_IsRegistrationFailed(string body)
    {
        _http.Map(SecretUrl, _ => FakeHttpHandler.Json(body));

        (await FailAsync()).Code.Should().Be(ClientRegistrationErrors.RegistrationFailed);
    }

    [Fact]
    public async Task Start_SecretAsPlainText_IsTakenAsIs()
    {
        _http.Map(SecretUrl, _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Secret + Environment.NewLine) });

        var start = await _method.StartAsync(Context(), CancellationToken.None);

        start.Client!.ClientSecret.Should().Be(Secret);
    }

    [Fact]
    public async Task Start_EmptyPlainTextSecret_IsRegistrationFailed()
    {
        _http.Map(SecretUrl, _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("  ") });

        (await FailAsync()).Code.Should().Be(ClientRegistrationErrors.RegistrationFailed);
    }

    [Fact]
    public async Task Start_RegisterAnswers201_IsSuccess()
    {
        _http.Map(RegisterUrl, _ => new HttpResponseMessage(HttpStatusCode.Created));

        (await _method.StartAsync(Context(), CancellationToken.None)).Client!.ClientSecret.Should().Be(Secret);
    }

    [Fact]
    public async Task Start_ManagementCalls_AskForJson()
    {
        await _method.StartAsync(Context(), CancellationToken.None);

        _http.Requests.Where(r => r.Uri.AbsolutePath.Contains("/api/v5/")).Should().OnlyContain(r => r.Accept == "application/json");
    }

    [Fact]
    public async Task Start_CancelledByTheCaller_StaysACancellation()
    {
        using var cts = new CancellationTokenSource();
        _http.Map(TokenEndpoint, _ =>
        {
            cts.Cancel();
            throw new TaskCanceledException();
        });

        var act = () => _method.StartAsync(Context(), cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    #endregion

    #region Secrets

    [Fact]
    public async Task Start_ThePasswordGoesOnlyIntoTheSignInForm()
    {
        await _method.StartAsync(Context(), CancellationToken.None);

        _http.Requests.Where(r => r.Uri.GetLeftPart(UriPartial.Path) != TokenEndpoint)
            .Should().OnlyContain(r => (r.Body ?? string.Empty).IndexOf(Password, StringComparison.Ordinal) < 0);
        _http.Requests.Should().OnlyContain(r => !r.Uri.AbsoluteUri.Contains(Password) && !r.Uri.AbsoluteUri.Contains(Username));
    }

    public static TheoryData<string> FailingUrls => new() { TokenEndpoint, DeploymentUrl, RegisterUrl, SecretUrl };

    [Theory]
    [MemberData(nameof(FailingUrls))]
    public async Task Start_NoErrorMessageContainsThePassword(string url)
    {
        _http.Map(url, _ => FakeHttpHandler.Json($$"""{"error":"invalid_request","error_description":"{{Password}}","detail":"{{Password}}"}""", HttpStatusCode.BadRequest));

        var ex = await FailAsync();

        ex.Message.Should().NotContain(Password);
        (ex.Title ?? string.Empty).Should().NotContain(Password);
        ex.InputMessages.Values.Should().OnlyContain(v => !v.Contains(Password));
    }

    [Fact]
    public void InputValues_ToString_NamesTheCountOnly()
    {
        var context = Context();

        context.Inputs!.ToString().Should().Be("3 registration input(s)");
        context.ToString().Should().NotContain(Password).And.NotContain(Username);
    }

    #endregion
}
