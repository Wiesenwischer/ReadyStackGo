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
}
