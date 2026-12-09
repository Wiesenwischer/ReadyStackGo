using System.Net;
using System.Text.Json;
using FluentAssertions;
using ReadyStackGo.Application.Services.Oidc;

namespace ReadyStackGo.IntegrationTests.Sso;

/// <summary>
/// "Add provider" with the built-in template "ams.identity" and its registration with entered
/// credentials, against the management API of the test identity provider: register, checks,
/// test sign-in, save, sign-in from the login page; the errors, the manual way out, and that
/// account name and password end up nowhere.
/// </summary>
public class CredentialsRegistrationIntegrationTests : IAsyncLifetime
{
    private const string BaseUrl = TestIdentityProviderHost.RsgoBaseUrl;
    private const string Authority = TestIdentityProviderHost.UserInfoIssuer;
    private const string TemplateId = "ams-identity";
    private const string ProviderName = "ams-identity";
    private const string AdminAccount = "alex.admin";
    private const string AdminPassword = "alex-admin-password";
    private const string RegistrationName = "rsgo-settings-test";

    private SsoTestContext _ctx = null!;
    private SsoBrowser Browser => _ctx.Browser;

    public async Task InitializeAsync()
    {
        _ctx = await SsoTestContext.StartAsync();
        Browser.Token = await _ctx.CreatePasswordAdminAsync();
    }

    public async Task DisposeAsync() => await _ctx.DisposeAsync();

    private static Task<JsonElement> Expect(Task<HttpResponseMessage> call, HttpStatusCode status = HttpStatusCode.OK) =>
        SsoBrowser.ExpectAsync(call, status);

    private static Dictionary<string, string> Inputs(string username = AdminAccount, string password = AdminPassword, string name = RegistrationName) =>
        new() { ["username"] = username, ["password"] = password, ["registrationName"] = name };

    /// <summary>A session up to the step "Register".</summary>
    private async Task<string> SessionReadyToRegisterAsync()
    {
        var session = await Expect(Browser.PostJsonAsync("/api/settings/oidc/setup", new { templateId = TemplateId }));
        var id = session.GetProperty("id").GetString()!;
        await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/discovery", new { authority = Authority }));
        await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/installation", new { baseUrl = BaseUrl, name = ProviderName }));
        return id;
    }

    [Fact]
    public async Task Session_CarriesTheRegistrationForm_WithTheSuggestion()
    {
        var id = await SessionReadyToRegisterAsync();

        var session = await Expect(Browser.GetAsync($"/api/settings/oidc/setup/{id}"));

        session.GetProperty("interaction").GetString().Should().Be("credentials");
        var inputs = session.GetProperty("registrationForm").GetProperty("inputs").EnumerateArray().ToList();
        inputs.Select(i => i.GetProperty("id").GetString()).Should().Equal("username", "password", "registrationName");
        inputs.Single(i => i.GetProperty("namesRegistration").GetBoolean()).GetProperty("suggestion").GetString().Should().Be("localhost-5000");
    }

    [Fact]
    public async Task Register_Checks_TestSignIn_Save_ThenTheLoginPageSignsIn()
    {
        var id = await SessionReadyToRegisterAsync();

        var registered = await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/registration", new { inputs = Inputs() }));

        var session = registered.GetProperty("session");
        session.GetProperty("registeredInSession").GetBoolean().Should().BeTrue();
        session.GetProperty("clientId").GetString().Should().Be($"rsgo:{RegistrationName}:web");
        session.GetProperty("registeredAs").GetString().Should().Be(RegistrationName);
        session.GetProperty("hasClientSecret").GetBoolean().Should().BeTrue();

        (await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/checks"))).GetProperty("checks").GetProperty("passed").GetBoolean().Should().BeTrue();
        var start = await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/test-sign-in"));
        await Browser.SignInThroughAsync(start.GetProperty("url").GetString()!, "alex");
        (await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/save", new { enabled = true }))).GetProperty("enabled").GetBoolean().Should().BeTrue();

        var provider = (await _ctx.OidcSettings.GetByNameAsync(ProviderName))!;
        provider.Registration.Should().Be(RegistrationKinds.AmsIdentity);
        provider.RegisteredAs.Should().Be(RegistrationName);
        provider.PairedAt.Should().NotBeNull();
        provider.PairedBy.Should().BeNull();

        // A user of ReadyStackGo with the confirmed address of the test user signs in through the provider.
        _ctx.AddUser("alex", "alex@example.com", systemAdmin: false, password: "LocalPassword123!");
        using var later = _ctx.NewBrowser();
        (await later.SignInThroughAsync($"{BaseUrl}/api/auth/oidc/{ProviderName}/challenge", "alex")).Should().StartWith($"{BaseUrl}/oidc-callback#token=");

        var config = await File.ReadAllTextAsync(_ctx.OidcConfigFile);
        config.Should().NotContain(AdminPassword).And.NotContain(AdminAccount);
    }

    [Fact]
    public async Task Register_WithoutACheckedAddress_RunsTheDiscoveryFirst()
    {
        var session = await Expect(Browser.PostJsonAsync("/api/settings/oidc/setup", new { templateId = TemplateId }));
        var id = session.GetProperty("id").GetString()!;
        await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/discovery", new { authority = "http://localhost:9090/identity/nope/oidc" }));
        await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/installation", new { baseUrl = BaseUrl, name = ProviderName }));

        var error = await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/registration", new { inputs = Inputs() }), HttpStatusCode.BadGateway);

        error.GetProperty("code").GetString().Should().Be("unreachable");
    }

    [Theory]
    [InlineData(AdminAccount, "wrong", HttpStatusCode.UnprocessableEntity, "credentials_rejected")]
    [InlineData("nobody.here", "whatever", HttpStatusCode.UnprocessableEntity, "credentials_rejected")]
    [InlineData("victor.viewer", "victor-viewer-password", HttpStatusCode.UnprocessableEntity, "not_permitted")]
    public async Task Register_Errors_HaveTheirCode_AndNeverAreA401Or403(string username, string password, HttpStatusCode status, string code)
    {
        var id = await SessionReadyToRegisterAsync();

        var error = await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/registration", new { inputs = Inputs(username, password) }), status);

        error.GetProperty("code").GetString().Should().Be(code);
        error.GetProperty("title").GetString().Should().NotBeNullOrEmpty();
        error.GetProperty("inputErrors").GetProperty("username").GetString().Should().NotBeNullOrEmpty();
        (await Expect(Browser.GetAsync($"/api/settings/oidc/setup/{id}"))).GetProperty("registeredInSession").GetBoolean().Should().BeFalse();

        // The session stays usable: the right account registers.
        await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/registration", new { inputs = Inputs() }));
    }

    [Fact]
    public async Task Register_NameOfAnotherInstallation_IsTaken_AndChangesNothingThere()
    {
        var id = await SessionReadyToRegisterAsync();

        var error = await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/registration", new { inputs = Inputs(name: "taken.example.com") }),
            HttpStatusCode.Conflict);

        error.GetProperty("code").GetString().Should().Be("registration_name_taken");
    }

    [Fact]
    public async Task Register_TwiceInTheSameSession_RenewsTheSameRegistration()
    {
        var id = await SessionReadyToRegisterAsync();
        await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/registration", new { inputs = Inputs() }));

        var again = await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/registration", new { inputs = Inputs() }));

        again.GetProperty("session").GetProperty("clientId").GetString().Should().Be($"rsgo:{RegistrationName}:web");
    }

    [Fact]
    public async Task InputsAndClientIdTogether_Are400()
    {
        var id = await SessionReadyToRegisterAsync();

        var error = await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/registration",
            new { inputs = Inputs(), clientId = "x", clientSecret = "y" }), HttpStatusCode.BadRequest);

        error.GetProperty("code").GetString().Should().Be("registration_ambiguous");
    }

    [Fact]
    public async Task ManualWayOut_SavesAManuallyRegisteredProvider()
    {
        var id = await SessionReadyToRegisterAsync();

        var result = await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/registration", new
        {
            clientId = TestIdentityProviderHost.ManualClientId,
            clientSecret = TestIdentityProviderHost.ManualClientSecret
        }));

        result.GetProperty("session").GetProperty("manualFallback").GetBoolean().Should().BeTrue();
        await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/checks"));
        var start = await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/test-sign-in"));
        await Browser.SignInThroughAsync(start.GetProperty("url").GetString()!, "alex");
        await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/save", new { enabled = true }));

        var provider = (await _ctx.OidcSettings.GetByNameAsync(ProviderName))!;
        provider.Registration.Should().Be(RegistrationKinds.Manual);
        provider.Template.Should().Be(TemplateId);
        provider.RegisteredAs.Should().BeNull();
    }

    // ------------------------------------------------------------------ Reconnect (E4, E7, E17, E18)

    private static string ClientId => $"rsgo:{RegistrationName}:web";

    /// <summary>Adds the provider through "Add provider": register, checks, test sign-in, save.</summary>
    private async Task SetUpProviderAsync(bool enabled = true)
    {
        var id = await SessionReadyToRegisterAsync();
        await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/registration", new { inputs = Inputs() }));
        await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/checks"));
        var start = await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/test-sign-in"));
        await Browser.SignInThroughAsync(start.GetProperty("url").GetString()!, "alex");
        await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/save", new { enabled }));
    }

    /// <summary>The client gets a new secret at the test provider, as if it was changed there.</summary>
    private async Task ChangeSecretAtTheProviderAsync()
    {
        using var idp = _ctx.Idp.CreateBrowserClient();
        (await idp.PostAsync($"test/clients/{Uri.EscapeDataString(ClientId)}/new-secret", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    private async Task<JsonElement> ProviderDtoAsync() =>
        (await Expect(Browser.GetAsync("/api/settings/oidc"))).GetProperty("providers").EnumerateArray()
            .Single(p => p.GetProperty("name").GetString() == ProviderName);

    private async Task<string> ReconnectSessionAsync() =>
        (await Expect(Browser.PostJsonAsync("/api/settings/oidc/setup", new { provider = ProviderName }))).GetProperty("id").GetString()!;

    [Fact]
    public async Task ProviderList_DescribesTheRegistration()
    {
        await SetUpProviderAsync();

        var dto = await ProviderDtoAsync();

        dto.GetProperty("registeredAutomatically").GetBoolean().Should().BeTrue();
        dto.GetProperty("registrationInteraction").GetString().Should().Be("credentials");
        dto.GetProperty("registeredAs").GetString().Should().Be(RegistrationName);
        dto.GetProperty("isPaired").GetBoolean().Should().BeFalse("isPaired stays for pairing only, so no Connect button appears");
    }

    [Fact]
    public async Task SignIn_ClientChangedAtTheProvider_SetsReconnectNeeded()
    {
        await SetUpProviderAsync();
        await ChangeSecretAtTheProviderAsync();
        _ctx.AddUser("alex", "alex@example.com", systemAdmin: false, password: "LocalPassword123!");

        using var signIn = _ctx.NewBrowser();
        var final = await signIn.SignInThroughAsync($"{BaseUrl}/api/auth/oidc/{ProviderName}/challenge", "alex");

        final.Should().Be($"{BaseUrl}/login?error={OidcSignInErrors.ProviderRejected}");
        (await _ctx.OidcSettings.GetByNameAsync(ProviderName))!.ReconnectNeeded.Should().BeTrue();
        (await ProviderDtoAsync()).GetProperty("reconnectNeeded").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task Reconnect_RenewsTheSameRegistration_TakesItOverRightAway_AndTheSignInWorksAgain()
    {
        await SetUpProviderAsync();
        await ChangeSecretAtTheProviderAsync();
        _ctx.AddUser("alex", "alex@example.com", systemAdmin: false, password: "LocalPassword123!");
        using (var failing = _ctx.NewBrowser())
        {
            await failing.SignInThroughAsync($"{BaseUrl}/api/auth/oidc/{ProviderName}/challenge", "alex");
        }
        var before = (await _ctx.OidcSettings.GetByNameAsync(ProviderName))!;
        before.ReconnectNeeded.Should().BeTrue();

        var id = await ReconnectSessionAsync();
        // Another name from the browser does not count: Reconnect renews the registration of this provider.
        var session = (await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/registration",
            new { inputs = Inputs(name: "another-name") }))).GetProperty("session");

        session.GetProperty("clientId").GetString().Should().Be(ClientId);
        session.GetProperty("registeredAs").GetString().Should().Be(RegistrationName);
        session.GetProperty("adoptedAfterPairing").GetBoolean().Should().BeTrue();
        var after = (await _ctx.OidcSettings.GetByNameAsync(ProviderName))!;
        after.ClientId.Should().Be(ClientId);
        after.ClientSecret.Should().NotBe(before.ClientSecret);
        after.ReconnectNeeded.Should().BeFalse();
        after.RegisteredAs.Should().Be(RegistrationName);
        after.Registration.Should().Be(RegistrationKinds.AmsIdentity);

        using var later = _ctx.NewBrowser();
        (await later.SignInThroughAsync($"{BaseUrl}/api/auth/oidc/{ProviderName}/challenge", "alex")).Should().StartWith($"{BaseUrl}/oidc-callback#token=");
        (await File.ReadAllTextAsync(_ctx.OidcConfigFile)).Should().NotContain(AdminPassword).And.NotContain("another-name");
    }

    [Fact]
    public async Task Reconnect_AsTheOnlySignInOfTheUser_TakesEffectOnlyAfterTheTestSignIn()
    {
        await SetUpProviderAsync();
        var before = (await _ctx.OidcSettings.GetByNameAsync(ProviderName))!;
        // An administrator without password who signs in only through this provider.
        Browser.Token = _ctx.AddUser("solo", "solo@example.com", systemAdmin: true, link: (ProviderName, "sub-solo"));

        var id = await ReconnectSessionAsync();
        var session = (await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/registration", new { inputs = Inputs() })))
            .GetProperty("session");

        session.GetProperty("adoptedAfterPairing").GetBoolean().Should().BeFalse();
        session.GetProperty("connectionPending").GetBoolean().Should().BeTrue();
        (await _ctx.OidcSettings.GetByNameAsync(ProviderName))!.ClientSecret.Should().Be(before.ClientSecret);

        await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/checks"));
        var start = await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/test-sign-in"));
        await Browser.SignInThroughAsync(start.GetProperty("url").GetString()!, "alex");

        (await _ctx.OidcSettings.GetByNameAsync(ProviderName))!.ClientSecret.Should().NotBe(before.ClientSecret);
    }

    [Fact]
    public async Task Reconnect_ConnectionChangedElsewhere_IsNotTakenOver()
    {
        await SetUpProviderAsync();
        var id = await ReconnectSessionAsync();
        var elsewhere = (await _ctx.OidcSettings.GetByNameAsync(ProviderName))!;
        elsewhere.Scopes = "openid profile email offline_access";
        await _ctx.OidcSettings.UpdateAsync(elsewhere);

        var session = (await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/registration", new { inputs = Inputs() })))
            .GetProperty("session");

        session.GetProperty("adoptedAfterPairing").GetBoolean().Should().BeFalse();
        session.GetProperty("providerChangedElsewhere").GetBoolean().Should().BeTrue();
        (await _ctx.OidcSettings.GetByNameAsync(ProviderName))!.ClientSecret.Should().Be(elsewhere.ClientSecret);
    }

    [Fact]
    public async Task Reconnect_OfADisabledProvider_TakesOver_ButEnablingStillNeedsATestSignIn()
    {
        await SetUpProviderAsync(enabled: false);
        var before = (await _ctx.OidcSettings.GetByNameAsync(ProviderName))!;

        var id = await ReconnectSessionAsync();
        var session = (await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/registration", new { inputs = Inputs() })))
            .GetProperty("session");

        session.GetProperty("adoptedAfterPairing").GetBoolean().Should().BeTrue();
        var after = (await _ctx.OidcSettings.GetByNameAsync(ProviderName))!;
        after.ClientSecret.Should().NotBe(before.ClientSecret);
        after.Enabled.Should().BeFalse();
        (await ProviderDtoAsync()).GetProperty("hasPassedTestSignIn").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task Reconnect_ManualWayOut_LeavesAManuallyRegisteredProvider_AfterTheTestSignIn()
    {
        await SetUpProviderAsync();

        var id = await ReconnectSessionAsync();
        await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/registration", new
        {
            clientId = TestIdentityProviderHost.ManualClientId,
            clientSecret = TestIdentityProviderHost.ManualClientSecret
        }));
        (await _ctx.OidcSettings.GetByNameAsync(ProviderName))!.Registration.Should().Be(RegistrationKinds.AmsIdentity,
            "an enabled provider keeps its connection until the test sign-in passed");
        await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/checks"));
        var start = await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/test-sign-in"));
        await Browser.SignInThroughAsync(start.GetProperty("url").GetString()!, "alex");

        var provider = (await _ctx.OidcSettings.GetByNameAsync(ProviderName))!;
        provider.Registration.Should().Be(RegistrationKinds.Manual);
        provider.RegisteredAs.Should().BeNull();
        var dto = await ProviderDtoAsync();
        dto.GetProperty("registeredAutomatically").GetBoolean().Should().BeFalse();
        dto.GetProperty("registrationInteraction").GetString().Should().Be("manualEntry");
    }
}
