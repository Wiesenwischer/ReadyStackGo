using System.Net;
using System.Text.Json;
using FluentAssertions;
using ReadyStackGo.Application.Services.Oidc;
using ReadyStackGo.Domain.IdentityAccess.Roles;

namespace ReadyStackGo.IntegrationTests.Sso;

/// <summary>
/// The setup wizard with the built-in template "ams.identity": the first administrator enters
/// the tenant address and an account that may manage deployments, ReadyStackGo registers itself
/// at the management API of the test identity provider (UserInfo issuer), and the sign-in that
/// follows creates the administrator. Afterwards the login page signs in through the same
/// provider. Covers the errors before the sign-in, which leave no run and no provider behind.
/// </summary>
public class WizardAmsIdentityIntegrationTests : IAsyncLifetime
{
    private const string BaseUrl = TestIdentityProviderHost.RsgoBaseUrl;
    private const string Authority = TestIdentityProviderHost.UserInfoIssuer;
    private const string TemplateId = "ams-identity";
    private const string ProviderName = "ams-identity";
    private const string AdminAccount = "alex.admin";
    private const string AdminPassword = "alex-admin-password";
    private const string ViewerAccount = "victor.viewer";
    private const string ViewerPassword = "victor-viewer-password";
    private const string RegistrationName = "rsgo-wizard-test";

    private readonly List<SsoTestContext> _contexts = [];

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        foreach (var ctx in _contexts)
        {
            await ctx.DisposeAsync();
        }
    }

    private async Task<SsoTestContext> StartAsync()
    {
        var ctx = await SsoTestContext.StartAsync();
        _contexts.Add(ctx);
        return ctx;
    }

    private static object StartRequest(string? username = AdminAccount, string? password = AdminPassword,
        string? name = RegistrationName, string? authority = Authority, string baseUrl = BaseUrl)
    {
        var inputs = new Dictionary<string, string>();
        if (username != null) inputs["username"] = username;
        if (password != null) inputs["password"] = password;
        if (name != null) inputs["registrationName"] = name;
        return new { templateId = TemplateId, baseUrl, authority, inputs };
    }

    private static Task<JsonElement> Expect(Task<HttpResponseMessage> call, HttpStatusCode status = HttpStatusCode.OK) =>
        SsoBrowser.ExpectAsync(call, status);

    // ------------------------------------------------------------------ offered

    [Fact]
    public async Task Templates_OfferAmsIdentity_WithTheRegistrationForm()
    {
        var ctx = await StartAsync();

        var templates = (await Expect(ctx.Browser.GetAsync("/api/wizard/sso/templates"))).EnumerateArray().ToList();

        var template = templates.Single(t => t.GetProperty("id").GetString() == TemplateId);
        template.GetProperty("interaction").GetString().Should().Be("credentials");
        template.GetProperty("hasFixedAuthority").GetBoolean().Should().BeFalse();
        template.GetProperty("providerName").GetString().Should().Be(ProviderName);
        template.GetProperty("registrationForm").GetProperty("inputs").EnumerateArray()
            .Select(i => i.GetProperty("id").GetString()).Should().Equal("username", "password", "registrationName");
    }

    [Theory]
    [InlineData("https://rsgo.example.com", "rsgo.example.com")]
    [InlineData("http://localhost:5000", "localhost-5000")]
    public async Task RegistrationForm_SuggestsTheNameFromTheAddress(string baseUrl, string suggestion)
    {
        var ctx = await StartAsync();

        var form = await Expect(ctx.Browser.GetAsync(
            $"/api/wizard/sso/registration-form?templateId={TemplateId}&baseUrl={Uri.EscapeDataString(baseUrl)}"));

        var naming = form.GetProperty("inputs").EnumerateArray().Single(i => i.GetProperty("namesRegistration").GetBoolean());
        naming.GetProperty("suggestion").GetString().Should().Be(suggestion);
    }

    [Theory]
    [InlineData("wysch")]
    [InlineData("generic-oidc")]
    [InlineData("unknown")]
    public async Task RegistrationForm_OfATemplateWithoutCredentials_Is404(string templateId)
    {
        var ctx = await StartAsync();

        await Expect(ctx.Browser.GetAsync($"/api/wizard/sso/registration-form?templateId={templateId}&baseUrl=https%3A%2F%2Fx.example"),
            HttpStatusCode.NotFound);
    }

    // ------------------------------------------------------------------ the whole run

    [Fact]
    public async Task WholeRun_RegistersSignsIn_CreatesTheAdmin_AndTheLoginPageSignsInLater()
    {
        var ctx = await StartAsync();
        var browser = ctx.Browser;

        var started = await Expect(browser.PostJsonAsync("/api/wizard/sso/start", StartRequest()));

        started.GetProperty("signIn").GetBoolean().Should().BeTrue();
        started.GetProperty("start").ValueKind.Should().Be(JsonValueKind.Null, "nothing to post: the server registered");
        var run = started.GetProperty("run");
        run.GetProperty("state").GetString().Should().Be("registered");
        run.GetProperty("providerName").GetString().Should().Be(ProviderName);

        var saved = await ctx.OidcSettings.GetByNameAsync(ProviderName);
        saved!.Enabled.Should().BeFalse("the provider stays disabled until the sign-in succeeded");
        saved.Authority.Should().Be(Authority);
        saved.Registration.Should().Be(RegistrationKinds.AmsIdentity);
        saved.ClientId.Should().Be($"rsgo:{RegistrationName}:web");
        saved.RegisteredAs.Should().Be(RegistrationName);
        saved.PairedAt.Should().NotBeNull();
        saved.PairedBy.Should().BeNull("the account name is never stored");
        saved.ClaimsFromUserInfo.Should().BeTrue();

        var final = await browser.SignInThroughAsync($"{BaseUrl}/api/wizard/sso/sign-in", "alex");
        final.Should().StartWith($"{BaseUrl}/wizard?sso=returned#token=");

        var status = await Expect(browser.GetAsync("/api/wizard/sso/status"));
        status.GetProperty("state").GetString().Should().Be("signedIn");
        status.GetProperty("signedInUsername").GetString().Should().Be("alex");
        status.GetProperty("signedInEmail").GetString().Should().Be("alex@example.com");

        var admin = ctx.FindUser("alex")!;
        admin.HasPassword.Should().BeFalse();
        admin.HasRole(RoleId.SystemAdmin).Should().BeTrue();
        admin.FindExternalIdentity(ProviderName)!.Subject.Should().Be("sub-alex-verified");

        var provider = await ctx.OidcSettings.GetByNameAsync(ProviderName);
        provider!.Enabled.Should().BeTrue();
        provider.HasPassedTestSignInForCurrentConnection.Should().BeTrue();
        (await Expect(browser.GetAsync("/api/wizard/status"))).GetProperty("isCompleted").GetBoolean().Should().BeTrue();

        // The token from the fragment works.
        browser.Token = Uri.UnescapeDataString(final.Split("#token=")[1]);
        (await Expect(browser.GetAsync("/api/user/profile"))).GetProperty("hasPassword").GetBoolean().Should().BeFalse();

        // Signing in later from the login page works through the same provider.
        using var later = ctx.NewBrowser();
        (await later.SignInThroughAsync($"{BaseUrl}/api/auth/oidc/{ProviderName}/challenge", "alex"))
            .Should().StartWith($"{BaseUrl}/oidc-callback#token=");

        // Neither account name nor password were stored.
        var config = await File.ReadAllTextAsync(ctx.OidcConfigFile);
        config.Should().NotContain(AdminPassword).And.NotContain(AdminAccount);
        config.Should().Contain("\"registeredAs\"");
    }

    [Fact]
    public async Task SecondRunWithTheSameName_RenewsTheOwnRegistration_WithANewSecret()
    {
        var ctx = await StartAsync();
        await Expect(ctx.Browser.PostJsonAsync("/api/wizard/sso/start", StartRequest()));
        var first = (await ctx.OidcSettings.GetByNameAsync(ProviderName))!.ClientSecret;

        // The browser starts over (e.g. after "Back"): the disabled provider is reused, the
        // registration under the same name and redirect URI is its own and is renewed.
        await ctx.Browser.DeleteAsync("/api/wizard/sso");
        await Expect(ctx.Browser.PostJsonAsync("/api/wizard/sso/start", StartRequest()));

        var second = await ctx.OidcSettings.GetByNameAsync(ProviderName);
        second!.ClientId.Should().Be($"rsgo:{RegistrationName}:web");
        second.ClientSecret.Should().NotBe(first, "Reconnect sends forceNewSecrets");
        (await ctx.OidcSettings.GetAllAsync()).Should().ContainSingle(p => p.Template == TemplateId);
    }

    [Fact]
    public async Task CancelledAtTheSignIn_TryAgain_SignsInAgain_WithoutRegisteringAgain()
    {
        var ctx = await StartAsync();
        var browser = ctx.Browser;
        await Expect(browser.PostJsonAsync("/api/wizard/sso/start", StartRequest()));
        var secret = (await ctx.OidcSettings.GetByNameAsync(ProviderName))!.ClientSecret;

        var (authorizeUrl, _) = await browser.NavigateAsync($"{BaseUrl}/api/wizard/sso/sign-in");
        (await browser.SignInAtProviderAsync(authorizeUrl, null)).Should().Be($"{BaseUrl}/wizard?sso=returned");
        (await Expect(browser.GetAsync("/api/wizard/sso/status"))).GetProperty("failureReason").GetString().Should().Be("cancelled");

        var retried = await Expect(browser.PostJsonAsync("/api/wizard/sso/retry"));
        retried.GetProperty("signIn").GetBoolean().Should().BeTrue();
        retried.GetProperty("run").GetProperty("state").GetString().Should().Be("registered");

        (await browser.SignInThroughAsync($"{BaseUrl}/api/wizard/sso/sign-in", "alex")).Should().StartWith($"{BaseUrl}/wizard?sso=returned#token=");
        (await ctx.OidcSettings.GetByNameAsync(ProviderName))!.ClientSecret.Should().Be(secret, "no second registration");
    }

    // ------------------------------------------------------------------ errors before the sign-in

    [Fact]
    public async Task WrongPassword_IsCredentialsRejected_WithTitleAndFieldTexts_AndLeavesNothingBehind()
    {
        var ctx = await StartAsync();

        var error = await Expect(ctx.Browser.PostJsonAsync("/api/wizard/sso/start", StartRequest(password: "wrong")),
            HttpStatusCode.UnprocessableEntity);

        error.GetProperty("code").GetString().Should().Be("credentials_rejected");
        error.GetProperty("title").GetString().Should().Be("ams.identity rejected the account name or password");
        error.GetProperty("inputErrors").EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo("username", "password");
        (await ctx.Browser.GetAsync("/api/wizard/sso/status")).StatusCode.Should().Be(HttpStatusCode.NotFound, "a failed registration starts no run");
        (await ctx.OidcSettings.GetAllAsync()).Should().BeEmpty();

        // The form stays usable: the right password registers.
        await Expect(ctx.Browser.PostJsonAsync("/api/wizard/sso/start", StartRequest()));
    }

    [Fact]
    public async Task UnknownAccount_IsCredentialsRejected_LikeAWrongPassword()
    {
        var ctx = await StartAsync();

        var error = await Expect(ctx.Browser.PostJsonAsync("/api/wizard/sso/start", StartRequest(username: "nobody.here")),
            HttpStatusCode.UnprocessableEntity);

        error.GetProperty("code").GetString().Should().Be("credentials_rejected");
        error.GetProperty("message").GetString().Should().NotContain("nobody.here");
    }

    [Fact]
    public async Task AccountWithoutTheRight_IsNotPermitted_Never403()
    {
        var ctx = await StartAsync();

        var error = await Expect(ctx.Browser.PostJsonAsync("/api/wizard/sso/start", StartRequest(ViewerAccount, ViewerPassword)),
            HttpStatusCode.UnprocessableEntity);

        error.GetProperty("code").GetString().Should().Be("not_permitted");
        error.GetProperty("message").GetString().Should().Contain("manage deployments");
        error.GetProperty("inputErrors").GetProperty("username").GetString().Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task NameOfAnotherInstallation_IsNameTaken_AndTheForeignRegistrationStays()
    {
        var ctx = await StartAsync();

        var error = await Expect(ctx.Browser.PostJsonAsync("/api/wizard/sso/start", StartRequest(name: "taken.example.com")),
            HttpStatusCode.Conflict);

        error.GetProperty("code").GetString().Should().Be("registration_name_taken");
        error.GetProperty("inputErrors").GetProperty("registrationName").GetString().Should().Be("Already registered by another installation.");
        (await ctx.OidcSettings.GetAllAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task AddressWithoutDiscovery_MarksTheAddressField_BeforeAnyCredentialsAreSent()
    {
        var ctx = await StartAsync();

        var error = await Expect(ctx.Browser.PostJsonAsync("/api/wizard/sso/start", StartRequest(authority: "http://localhost:9090/identity/nope/oidc")),
            HttpStatusCode.BadGateway);

        error.GetProperty("code").GetString().Should().Be("unreachable");
        error.GetProperty("inputErrors").GetProperty("authority").GetString().Should().Contain("No OpenID Connect discovery");
        ctx.Idp.ServerCalls.Should().NotContain(path => path.EndsWith("/token"), "no account name or password left this installation");
        ctx.Idp.ServerCalls.Should().NotContain(path => path.Contains("/api/"), "no management call either");
        (await ctx.Browser.GetAsync("/api/wizard/sso/status")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    // ------------------------------------------------------------------ one registration at a time (E24)

    /// <summary>
    /// Holds the registration at its sign-in for registrations (V1) until the returned source
    /// completes; the first task completes once a registration waits there.
    /// </summary>
    private static (Task Arrived, TaskCompletionSource Release) HoldAtTheRegistrationSignIn(SsoTestContext ctx)
    {
        var arrived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var held = 0;
        ctx.Idp.BeforeServerCall = async (request, ct) =>
        {
            if (request.RequestUri!.AbsolutePath == "/identity/main/oidc/token" && Interlocked.Exchange(ref held, 1) == 0)
            {
                arrived.TrySetResult();
                await release.Task.WaitAsync(ct);
            }
        };
        return (arrived.Task.WaitAsync(TimeSpan.FromSeconds(30)), release);
    }

    [Fact]
    public async Task SecondStartWhileARegistrationRuns_Is409RegistrationRunning_AndAnotherAttemptLaterWorks()
    {
        var ctx = await StartAsync();
        var (arrived, release) = HoldAtTheRegistrationSignIn(ctx);

        var first = ctx.Browser.PostJsonAsync("/api/wizard/sso/start", StartRequest());
        await arrived;

        // A second tab (another browser, no shared cookie) while the first registration runs.
        using var secondTab = ctx.NewBrowser();
        var error = await Expect(secondTab.PostJsonAsync("/api/wizard/sso/start", StartRequest()), HttpStatusCode.Conflict);
        error.GetProperty("code").GetString().Should().Be("registration_running");
        error.GetProperty("title").GetString().Should().Be("A registration is already running");
        (await secondTab.GetAsync("/api/wizard/sso/status")).StatusCode.Should().Be(HttpStatusCode.NotFound, "the second start left no run");

        release.SetResult();
        (await Expect(first)).GetProperty("signIn").GetBoolean().Should().BeTrue();
        var registered = (await ctx.OidcSettings.GetByNameAsync(ProviderName))!.ClientSecret;

        // The lock is released: the second tab may start now and renews the same registration.
        await Expect(secondTab.PostJsonAsync("/api/wizard/sso/start", StartRequest()));
        (await ctx.OidcSettings.GetAllAsync()).Should().ContainSingle(p => p.Template == TemplateId);
        (await ctx.OidcSettings.GetByNameAsync(ProviderName))!.ClientSecret.Should().NotBe(registered);
    }

    [Fact]
    public async Task ProviderSetUpElsewhereDuringTheRegistration_Is409RegistrationFailed_AndLeavesNoRun()
    {
        var ctx = await StartAsync();
        var (arrived, release) = HoldAtTheRegistrationSignIn(ctx);

        var start = ctx.Browser.PostJsonAsync("/api/wizard/sso/start", StartRequest());
        await arrived;

        // The provider name was chosen before the registration; now another provider takes it.
        await ctx.AddProviderAsync(name: ProviderName, enabled: true);
        release.SetResult();

        var error = await Expect(start, HttpStatusCode.Conflict);
        error.GetProperty("code").GetString().Should().Be("registration_failed");
        error.GetProperty("message").GetString().Should().Contain("set up elsewhere");

        // No run: a reload shows the card again, not the pairing's address view.
        (await ctx.Browser.GetAsync("/api/wizard/sso/status")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        var provider = await ctx.OidcSettings.GetByNameAsync(ProviderName);
        provider!.Template.Should().Be(OidcProviderSettings.GenericTemplateId, "the other provider stays as it was");
        provider.ClientId.Should().Be(TestIdentityProviderHost.ManualClientId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("identity.example.com/identity/main/oidc")]
    [InlineData("ftp://identity.example.com/identity/main/oidc")]
    public async Task InvalidAddress_Is400_WithTheField(string? authority)
    {
        var ctx = await StartAsync();

        var error = await Expect(ctx.Browser.PostJsonAsync("/api/wizard/sso/start", StartRequest(authority: authority)), HttpStatusCode.BadRequest);

        error.GetProperty("code").GetString().Should().Be("authority_invalid");
        error.GetProperty("inputErrors").GetProperty("authority").ValueKind.Should().Be(JsonValueKind.String);
    }

    [Theory]
    [InlineData(null, AdminPassword, RegistrationName, "username")]
    [InlineData(AdminAccount, null, RegistrationName, "password")]
    [InlineData(AdminAccount, AdminPassword, "", "registrationName")]
    public async Task MissingInput_Is400_InputMissing(string? username, string? password, string? name, string field)
    {
        var ctx = await StartAsync();

        var error = await Expect(ctx.Browser.PostJsonAsync("/api/wizard/sso/start", StartRequest(username, password, name)), HttpStatusCode.BadRequest);

        error.GetProperty("code").GetString().Should().Be("input_missing");
        error.GetProperty("inputErrors").TryGetProperty(field, out _).Should().BeTrue();
    }

    [Fact]
    public async Task InvalidRegistrationName_Is400()
    {
        var ctx = await StartAsync();

        var error = await Expect(ctx.Browser.PostJsonAsync("/api/wizard/sso/start", StartRequest(name: "Has Upper")), HttpStatusCode.BadRequest);

        error.GetProperty("code").GetString().Should().Be("inputs_invalid");
    }

    [Fact]
    public async Task WithExistingSystemAdmin_IsRejected_BeforeAnyRegistration()
    {
        var ctx = await StartAsync();
        await ctx.CreatePasswordAdminAsync();

        var error = await Expect(ctx.Browser.PostJsonAsync("/api/wizard/sso/start", StartRequest()), HttpStatusCode.Conflict);

        error.GetProperty("code").GetString().Should().Be("completed_elsewhere");
        (await ctx.OidcSettings.GetAllAsync()).Should().BeEmpty();
    }
}
