using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using ReadyStackGo.Application.Services.Oidc;
using ReadyStackGo.Domain.IdentityAccess.Invitations;
using ReadyStackGo.Domain.IdentityAccess.Roles;
using ReadyStackGo.Domain.IdentityAccess.Users;

namespace ReadyStackGo.IntegrationTests.Sso;

/// <summary>
/// The built-in template "ams.identity" through the real endpoints: catalog, setup flow with
/// client ID and secret entered by hand (address, registration, checks, test sign-in, save) and
/// sign-in from the login page. The provider is the UserInfo issuer of the test identity provider: no PAR, an id token
/// with the subject only (ES256), claims at the UserInfo endpoint.
/// </summary>
public class AmsIdentityTemplateIntegrationTests : IAsyncLifetime
{
    private const string BaseUrl = TestIdentityProviderHost.RsgoBaseUrl;
    private const string Authority = TestIdentityProviderHost.UserInfoIssuer;
    private const string TemplateId = "ams-identity";
    private const string ProviderName = "ams-identity";
    private const string Challenge = $"{BaseUrl}/api/auth/oidc/{ProviderName}/challenge";

    private SsoTestContext _ctx = null!;
    private SsoBrowser Browser => _ctx.Browser;

    public async Task InitializeAsync()
    {
        _ctx = await SsoTestContext.StartAsync(writeTemplates: WriteTemplates);
        Browser.Token = await _ctx.CreatePasswordAdminAsync();
    }

    public async Task DisposeAsync() => await _ctx.DisposeAsync();

    private static void WriteTemplates(string directory)
    {
        // The built-in template "ams.identity" is there without a directory; next to it the same
        // provider with every field set to another value than the built-in uses.
        SsoTestContext.WriteTemplate(directory, "corp-login", """
            {
              "id": "corp-login",
              "name": "Corp Login",
              "description": "A template from the directory with its own names.",
              "order": 30,
              "provider": { "name": "oidc-2", "displayName": "Corp" },
              "authority": { "input": { "hint": "Ask the IT department.", "example": "https://login.corp.example/oidc" } },
              "registration": { "kind": "manual" },
              "scopes": "openid email profile",
              "claims": { "username": "nickname", "displayName": "nickname", "email": "email" },
              "claimsFromUserInfo": true
            }
            """);
    }

    // ------------------------------------------------------------------ catalog

    [Fact]
    public async Task Catalog_OffersTheBuiltInTemplate_WithTheAddressHint_AndTheRegistrationWithCredentials()
    {
        var templates = (await Expect(Browser.GetAsync("/api/settings/oidc/templates"))).EnumerateArray().ToList();

        templates.Select(t => t.GetProperty("id").GetString()).Should().Equal("wysch", TemplateId, "corp-login", "generic-oidc");
        var template = templates.Single(t => t.GetProperty("id").GetString() == TemplateId);
        template.GetProperty("name").GetString().Should().Be("ams.identity");
        template.GetProperty("hasFixedAuthority").GetBoolean().Should().BeFalse();
        template.GetProperty("authorityHint").GetString().Should().Contain("/identity/<tenant>/oidc");
        template.GetProperty("authorityExample").GetString().Should().EndWith("/oidc");
        template.GetProperty("interaction").GetString().Should().Be("credentials");
        template.GetProperty("registrationForm").GetProperty("inputs").GetArrayLength().Should().Be(3);
        template.GetProperty("requireHttps").GetBoolean().Should().BeFalse();
        template.GetProperty("iconUrl").ValueKind.Should().Be(JsonValueKind.Null, "the template ships without a logo; the tile shows the key");
        template.GetProperty("helpUrl").GetString().Should().StartWith("https://");
    }

    [Fact]
    public async Task SetupWizard_OffersTheTemplate()
    {
        using var anonymous = _ctx.NewBrowser();

        var offered = (await Expect(anonymous.GetAsync("/api/wizard/sso/templates"))).EnumerateArray();

        offered.Select(t => t.GetProperty("id").GetString()).Should().Contain(TemplateId);
    }

    // ------------------------------------------------------------------ setup flow

    [Fact]
    public async Task Setup_SuggestsNameAndDisplayName_AndBuildsTheRedirectUri()
    {
        var session = await NewSessionAsync();
        session.GetProperty("name").GetString().Should().Be(ProviderName);
        session.GetProperty("displayName").GetString().Should().Be("ams.identity");
        session.GetProperty("scopes").GetString().Should().Be("openid profile email");
        session.GetProperty("authority").ValueKind.Should().Be(JsonValueKind.Null, "the operator enters the address of the tenant");

        var id = session.GetProperty("id").GetString()!;
        await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/discovery", new { authority = Authority }));
        var installed = await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/installation", new { baseUrl = BaseUrl, name = ProviderName }));

        installed.GetProperty("redirectUri").GetString().Should().Be($"{BaseUrl}/api/auth/oidc/{ProviderName}/callback");
    }

    [Theory]
    [InlineData(Authority)]
    [InlineData(Authority + "/")]
    public async Task Setup_Discovery_AcceptsTheTenantAddress(string authority)
    {
        var id = await IdAsync(NewSessionAsync());

        var session = await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/discovery", new { authority }));

        session.GetProperty("discovery").GetProperty("passed").GetBoolean().Should().BeTrue(session.GetProperty("discovery").ToString());
    }

    [Theory]
    // The base address of the tenant instead of its OpenID Connect address.
    [InlineData("http://localhost:9090/identity/main", "not_found")]
    // Another tenant than the one the address belongs to.
    [InlineData("http://localhost:9090/identity/other/oidc", "not_found")]
    public async Task Setup_Discovery_WrongTenantAddress_HasOwnCode(string authority, string code)
    {
        var id = await IdAsync(NewSessionAsync());

        var session = await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/discovery", new { authority }));

        var discovery = session.GetProperty("discovery");
        discovery.GetProperty("passed").GetBoolean().Should().BeFalse();
        Item(discovery, OidcCheckIds.Discovery).GetProperty("code").GetString().Should().Be(code);
    }

    [Fact]
    public async Task Setup_Checks_PassWithTheUserInfoEndpoint_ParAndClientAreSkipped()
    {
        var id = await PrepareSessionAsync();

        var checks = (await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/checks"))).GetProperty("checks");

        checks.GetProperty("passed").GetBoolean().Should().BeTrue(checks.ToString());
        checks.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetString()).Should().Equal(
            OidcCheckIds.Discovery, OidcCheckIds.Issuer, OidcCheckIds.Endpoints, OidcCheckIds.Par, OidcCheckIds.UserInfo, OidcCheckIds.Client);
        Item(checks, OidcCheckIds.UserInfo).GetProperty("status").GetString().Should().Be(OidcCheckStatus.Passed);
        Item(checks, OidcCheckIds.Par).GetProperty("status").GetString().Should().Be(OidcCheckStatus.Skipped);
        Item(checks, OidcCheckIds.Client).GetProperty("status").GetString().Should().Be(OidcCheckStatus.Skipped);
        checks.GetProperty("executedCount").GetInt32().Should().Be(4);
    }

    [Fact]
    public async Task Setup_Checks_AgainstAProviderWithoutUserInfoEndpoint_FailWithOwnCode()
    {
        // The main issuer of the test provider has no UserInfo endpoint (like WYSCH).
        var id = await PrepareSessionAsync(authority: TestIdentityProviderHost.Issuer);

        var checks = (await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/checks"))).GetProperty("checks");

        checks.GetProperty("passed").GetBoolean().Should().BeFalse();
        checks.GetProperty("failedCount").GetInt32().Should().Be(1);
        var item = Item(checks, OidcCheckIds.UserInfo);
        item.GetProperty("status").GetString().Should().Be(OidcCheckStatus.Failed);
        item.GetProperty("code").GetString().Should().Be(OidcErrorCodes.UserInfoNotSupported);
        (await Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/test-sign-in")).StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Setup_TestSignIn_ShowsTheClaimsThatArriveThroughUserInfo()
    {
        var id = await PrepareCheckedSessionAsync();

        var back = await TestSignInAsync(id, "alex");

        back.Should().Be($"{BaseUrl}/settings/oidc/add?session={id}");
        var session = await Expect(Browser.GetAsync($"/api/settings/oidc/setup/{id}"));
        var test = session.GetProperty("testSignIn");
        test.GetProperty("passed").GetBoolean().Should().BeTrue(test.ToString());
        test.GetProperty("signedInAs").GetString().Should().Be("alex@example.com");
        Claim(test, "sub").GetProperty("value").GetString().Should().Be("sub-alex-verified");
        Claim(test, "email").GetProperty("status").GetString().Should().Be("verified");
        Claim(test, "preferred_username").GetProperty("value").GetString().Should().Be("alex");
        Claim(test, "name").GetProperty("value").GetString().Should().Be("Alex Verified");
        Sources(test).Should().Equal(OidcClaimSource.UserInfo, OidcClaimSource.UserInfo, OidcClaimSource.UserInfo, OidcClaimSource.UserInfo);
        session.GetProperty("canEnable").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task Setup_TestSignIn_ProviderPutsTheClaimsIntoTheIdToken_WorksToo_AndNamesTheIdTokenAsSource()
    {
        // The template does not depend on where the provider delivers the claims.
        _ctx.Idp.IdTokenCarriesClaims = true;
        var id = await PrepareCheckedSessionAsync();

        await TestSignInAsync(id, "alex");

        var test = (await Expect(Browser.GetAsync($"/api/settings/oidc/setup/{id}"))).GetProperty("testSignIn");
        test.GetProperty("passed").GetBoolean().Should().BeTrue(test.ToString());
        Claim(test, "email").GetProperty("status").GetString().Should().Be("verified");
        Claim(test, "preferred_username").GetProperty("value").GetString().Should().Be("alex");
        Sources(test).Should().Equal(OidcClaimSource.IdToken, OidcClaimSource.IdToken, OidcClaimSource.IdToken, OidcClaimSource.IdToken);
    }

    [Fact]
    public async Task Setup_TestSignIn_UnverifiedEmail_PassesWithWarning()
    {
        var id = await PrepareCheckedSessionAsync();

        await TestSignInAsync(id, "uma");

        var test = (await Expect(Browser.GetAsync($"/api/settings/oidc/setup/{id}"))).GetProperty("testSignIn");
        test.GetProperty("passed").GetBoolean().Should().BeTrue();
        test.GetProperty("warningTitle").GetString().Should().NotBeNullOrEmpty();
        Claim(test, "email").GetProperty("status").GetString().Should().Be("notVerified");
    }

    [Fact]
    public async Task Setup_TestSignIn_WithoutTheEmailScope_IsNotPassed_AndTheProviderCannotBeEnabled()
    {
        var id = await PrepareCheckedSessionAsync(scopes: "openid profile");

        await TestSignInAsync(id, "alex");

        var session = await Expect(Browser.GetAsync($"/api/settings/oidc/setup/{id}"));
        var test = session.GetProperty("testSignIn");
        test.GetProperty("passed").GetBoolean().Should().BeFalse();
        test.GetProperty("error").GetString().Should().Be("The provider sends no email address");
        Claim(test, "preferred_username").GetProperty("status").GetString().Should().Be("received");
        session.GetProperty("canEnable").GetBoolean().Should().BeFalse();
        (await Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/save", new { enabled = true })).StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Setup_UserInfoUnavailableDuringTheTestSignIn_IsNotPassed()
    {
        var id = await PrepareCheckedSessionAsync();
        _ctx.Idp.UserInfoUnavailable = true;

        await TestSignInAsync(id, "alex");

        var test = (await Expect(Browser.GetAsync($"/api/settings/oidc/setup/{id}"))).GetProperty("testSignIn");
        test.GetProperty("passed").GetBoolean().Should().BeFalse();
        test.GetProperty("errorDetail").GetString().Should().Contain("UserInfo endpoint answered 503");
    }

    [Fact]
    public async Task Setup_Save_StoresTheProviderWithTheSettingsOfTheTemplate_AndNeverReturnsTheSecret()
    {
        await SetUpProviderAsync();

        var provider = (await _ctx.OidcSettings.GetByNameAsync(ProviderName))!;
        provider.Enabled.Should().BeTrue();
        provider.Template.Should().Be(TemplateId);
        provider.DisplayName.Should().Be("ams.identity");
        provider.Authority.Should().Be(Authority);
        // Client ID and secret entered by hand ("Enter client ID and secret instead"): a manually
        // registered provider of the template, without the fields of an automatic registration.
        provider.Registration.Should().Be(RegistrationKinds.Manual);
        provider.RegisteredAs.Should().BeNull();
        provider.PairedAt.Should().BeNull();
        provider.Scopes.Should().Be("openid profile email");
        provider.Claims.Should().Be(new OidcClaimNames());
        provider.ClaimsFromUserInfo.Should().BeTrue();
        provider.RequirePar.Should().BeFalse();
        provider.TrustUnverifiedEmail.Should().BeFalse("new providers do not trust unconfirmed addresses");
        provider.HasPassedTestSignInForCurrentConnection.Should().BeTrue();

        var file = await File.ReadAllTextAsync(_ctx.OidcConfigFile);
        file.Should().Contain("\"claimsFromUserInfo\": true").And.NotContain(TestIdentityProviderHost.ManualClientSecret);
        Browser.RsgoResponses.Should().NotContain(body => body.Contains(TestIdentityProviderHost.ManualClientSecret));

        var listed = (await Expect(Browser.GetAsync("/api/settings/oidc"))).GetProperty("providers").EnumerateArray().Single();
        listed.GetProperty("name").GetString().Should().Be(ProviderName);
        listed.GetProperty("templateName").GetString().Should().Be("ams.identity");
        listed.GetProperty("hasPassedTestSignIn").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task Setup_ProviderPage_KeepsTheSettingOfTheTemplate()
    {
        await SetUpProviderAsync();

        // A session on the existing provider (its page: test, changed connection) runs the same checks.
        var id = await IdAsync(Expect(Browser.PostJsonAsync("/api/settings/oidc/setup", new { provider = ProviderName })));
        var checks = (await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/checks"))).GetProperty("checks");

        Item(checks, OidcCheckIds.UserInfo).GetProperty("status").GetString().Should().Be(OidcCheckStatus.Passed);
        (await TestSignInAsync(id, "alex")).Should().StartWith($"{BaseUrl}/settings/oidc/providers/{ProviderName}");
        var test = (await Expect(Browser.GetAsync($"/api/settings/oidc/setup/{id}"))).GetProperty("testSignIn");
        Claim(test, "email").GetProperty("status").GetString().Should().Be("verified");
    }

    // ------------------------------------------------------------------ sign-in

    [Fact]
    public async Task SignIn_Challenge_GoesToTheAuthorizeEndpoint_WithPkce_AndWithoutPar()
    {
        await SetUpProviderAsync();
        using var browser = _ctx.NewBrowser();

        var response = await browser.GetAsync(Challenge);

        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        var location = response.Headers.Location!;
        location.GetLeftPart(UriPartial.Path).Should().Be($"{Authority}/authorize");
        var query = System.Web.HttpUtility.ParseQueryString(location.Query);
        query.AllKeys.Should().BeEquivalentTo(
            "client_id", "response_type", "scope", "redirect_uri", "state", "nonce", "code_challenge", "code_challenge_method");
        query["client_id"].Should().Be(TestIdentityProviderHost.ManualClientId);
        query["response_type"].Should().Be("code");
        query["scope"].Should().Be("openid profile email");
        query["redirect_uri"].Should().Be($"{BaseUrl}/api/auth/oidc/{ProviderName}/callback");
        query["code_challenge_method"].Should().Be("S256");
        query["code_challenge"].Should().NotBeNullOrEmpty();
        location.Query.Should().NotContain(TestIdentityProviderHost.ManualClientSecret);
    }

    [Fact]
    public async Task SignIn_VerifiedEmail_LinksTheExistingUser_AndTheTokenOfReadyStackGoWorks()
    {
        await SetUpProviderAsync();
        _ctx.AddUser("alexuser", "alex@example.com", systemAdmin: false, password: "Password123!x", emailVerified: false);
        using var browser = _ctx.NewBrowser();

        var final = await browser.SignInThroughAsync(Challenge, "alex");

        final.Should().StartWith($"{BaseUrl}/oidc-callback#token=");
        browser.Token = Uri.UnescapeDataString(final.Split("#token=")[1]);
        var profile = await Expect(browser.GetAsync("/api/user/profile"));
        profile.GetProperty("username").GetString().Should().Be("alexuser");
        profile.GetProperty("email").GetString().Should().Be("alex@example.com");
        var user = _ctx.FindUser("alexuser")!;
        user.FindExternalIdentity(ProviderName)!.Subject.Should().Be("sub-alex-verified", "the link uses the subject of the id token");
        user.IsEmailVerified.Should().BeTrue("the provider confirmed the address at UserInfo");
        (await _ctx.OidcSettings.GetByNameAsync(ProviderName))!.LastResult!.Kind.Should().Be(OidcResultKinds.TestSignIn,
            "a sign-in that works leaves the last result alone");
    }

    [Fact]
    public async Task SignIn_SecondTime_MapsThroughTheLink()
    {
        await SetUpProviderAsync();
        _ctx.AddUser("alexuser", "alex@example.com", systemAdmin: false, password: "Password123!x");
        using var first = _ctx.NewBrowser();
        (await first.SignInThroughAsync(Challenge, "alex")).Should().StartWith($"{BaseUrl}/oidc-callback#token=");

        using var second = _ctx.NewBrowser();
        var final = await second.SignInThroughAsync(Challenge, "alex");

        final.Should().StartWith($"{BaseUrl}/oidc-callback#token=");
        second.Token = Uri.UnescapeDataString(final.Split("#token=")[1]);
        (await Expect(second.GetAsync("/api/user/profile"))).GetProperty("username").GetString().Should().Be("alexuser");
        _ctx.AllUsers().Should().HaveCount(2, "the admin and Alex; no account is created twice");
    }

    [Fact]
    public async Task SignIn_UnverifiedEmail_IsNotMappedToTheAccount()
    {
        await SetUpProviderAsync();
        _ctx.AddUser("umauser", "uma@example.com", systemAdmin: false, password: "Password123!x");
        using var browser = _ctx.NewBrowser();

        var final = await browser.SignInThroughAsync(Challenge, "uma");

        final.Should().Be($"{BaseUrl}/login?error={OidcSignInErrors.EmailUnverified}");
        _ctx.FindUser("umauser")!.FindExternalIdentity(ProviderName).Should().BeNull();
    }

    [Fact]
    public async Task SignIn_WithAnInvitation_CreatesTheUserFromTheUserInfoClaims()
    {
        await SetUpProviderAsync();
        AddInvitation("alex@example.com", RoleId.Operator);
        using var browser = _ctx.NewBrowser();

        var final = await browser.SignInThroughAsync(Challenge, "alex");

        final.Should().StartWith($"{BaseUrl}/oidc-callback#token=");
        var user = _ctx.FindUser("alex");
        user.Should().NotBeNull("the username comes from preferred_username at UserInfo");
        user!.Email.Value.Should().Be("alex@example.com");
        user.IsEmailVerified.Should().BeTrue();
        user.HasPassword.Should().BeFalse();
        user.FindExternalIdentity(ProviderName)!.Subject.Should().Be("sub-alex-verified");
        user.RoleAssignments.Should().ContainSingle(r => r.RoleId == RoleId.Operator);
    }

    [Fact]
    public async Task SignIn_WithoutAccountOrInvitation_IsRejected()
    {
        await SetUpProviderAsync();
        using var browser = _ctx.NewBrowser();

        var final = await browser.SignInThroughAsync(Challenge, "noah");

        final.Should().Be($"{BaseUrl}/login?error={OidcSignInErrors.NoAccount}");
        _ctx.AllUsers().Should().ContainSingle("only the admin exists");
    }

    [Fact]
    public async Task SignIn_CancelledAtTheProvider_RedirectsWithFailed()
    {
        await SetUpProviderAsync();
        using var browser = _ctx.NewBrowser();

        var final = await browser.SignInThroughAsync(Challenge, userId: null);

        final.Should().Be($"{BaseUrl}/login?error={OidcSignInErrors.Failed}");
    }

    [Fact]
    public async Task SignIn_UserInfoUnavailable_RedirectsWithUnreachable_AndRecordsTheFailure()
    {
        await SetUpProviderAsync();
        _ctx.AddUser("alexuser", "alex@example.com", systemAdmin: false, password: "Password123!x");
        _ctx.Idp.UserInfoUnavailable = true;
        using var browser = _ctx.NewBrowser();

        var final = await browser.SignInThroughAsync(Challenge, "alex");

        final.Should().Be($"{BaseUrl}/login?error={OidcSignInErrors.Unreachable}");
        _ctx.FindUser("alexuser")!.FindExternalIdentity(ProviderName).Should().BeNull("nobody is linked on half a sign-in");
        var provider = (await _ctx.OidcSettings.GetByNameAsync(ProviderName))!;
        provider.LastResult!.Passed.Should().BeFalse();
        provider.LastResult.Kind.Should().Be(OidcResultKinds.SignIn);
    }

    [Fact]
    public async Task SignIn_ProviderPutsTheClaimsIntoTheIdToken_SignsIn_EvenWhileUserInfoIsUnavailable()
    {
        await SetUpProviderAsync();
        _ctx.AddUser("alexuser", "alex@example.com", systemAdmin: false, password: "Password123!x", emailVerified: false);
        _ctx.Idp.IdTokenCarriesClaims = true;
        _ctx.Idp.UserInfoUnavailable = true;
        using var browser = _ctx.NewBrowser();

        var final = await browser.SignInThroughAsync(Challenge, "alex");

        final.Should().StartWith($"{BaseUrl}/oidc-callback#token=");
        var user = _ctx.FindUser("alexuser")!;
        user.FindExternalIdentity(ProviderName)!.Subject.Should().Be("sub-alex-verified");
        user.IsEmailVerified.Should().BeTrue("the id token confirmed the address");
    }

    [Fact]
    public async Task SignIn_IdTokenLacksAClaim_StillNeedsUserInfo()
    {
        // Noah has no preferred_username, so even an id token with claims is not complete.
        await SetUpProviderAsync();
        AddInvitation("noah.no-username@example.com", RoleId.Viewer);
        _ctx.Idp.IdTokenCarriesClaims = true;
        _ctx.Idp.UserInfoUnavailable = true;
        using var browser = _ctx.NewBrowser();

        var final = await browser.SignInThroughAsync(Challenge, "noah");

        final.Should().Be($"{BaseUrl}/login?error={OidcSignInErrors.Unreachable}");
    }

    [Fact]
    public async Task SignIn_ProviderGrantsNoEmailScope_RedirectsWithEmailMissing()
    {
        await AddProviderDirectlyAsync(claimsFromUserInfo: true, scopes: "openid profile");
        _ctx.AddUser("alexuser", "alex@example.com", systemAdmin: false, password: "Password123!x");
        using var browser = _ctx.NewBrowser();

        var final = await browser.SignInThroughAsync(Challenge, "alex");

        final.Should().Be($"{BaseUrl}/login?error={OidcSignInErrors.EmailMissing}");
    }

    [Fact]
    public async Task SignIn_ProviderGoesDown_RedirectsWithUnreachable_AndThePasswordSignInStillWorks()
    {
        await SetUpProviderAsync();
        _ctx.AddUser("alexuser", "alex@example.com", systemAdmin: false, password: "Password123!x");
        using var browser = _ctx.NewBrowser();
        // Without PAR the challenge needs no call to the provider; its absence shows at the token exchange.
        var (authorizeUrl, _) = await browser.NavigateAsync(Challenge);
        _ctx.Idp.Unreachable = true;

        var final = await browser.SignInAtProviderAsync(authorizeUrl, "alex");

        final.Should().Be($"{BaseUrl}/login?error={OidcSignInErrors.Unreachable}");
        // The local accounts are the way in while the provider is down (emergency access).
        (await _ctx.LoginAsync("admin", SsoTestContext.AdminPassword)).Should().NotBeNullOrEmpty();
        (await _ctx.LoginAsync("alexuser", "Password123!x")).Should().NotBeNullOrEmpty();
    }

    // ------------------------------------------------------------------ counter-checks

    [Fact]
    public async Task GenericOidc_AgainstTheSameProvider_FailsTheTestSignInForTheMissingEmail()
    {
        // Without claimsFromUserInfo the id token of this provider carries only the subject.
        var id = await PrepareSessionAsync(templateId: OidcProviderSettings.GenericTemplateId, name: "oidc");
        var checks = (await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/checks"))).GetProperty("checks");
        checks.GetProperty("passed").GetBoolean().Should().BeTrue(checks.ToString());
        checks.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetString()).Should().NotContain(OidcCheckIds.UserInfo);

        await TestSignInAsync(id, "alex");

        var session = await Expect(Browser.GetAsync($"/api/settings/oidc/setup/{id}"));
        var test = session.GetProperty("testSignIn");
        test.GetProperty("passed").GetBoolean().Should().BeFalse();
        test.GetProperty("error").GetString().Should().Be("The provider sends no email address");
        Claim(test, "sub").GetProperty("value").GetString().Should().Be("sub-alex-verified");
        Sources(test).Should().Equal(null, null, null, null);
        session.GetProperty("canEnable").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task ProviderWithoutClaimsFromUserInfo_SignInFailsWithEmailMissing()
    {
        await AddProviderDirectlyAsync(claimsFromUserInfo: false);
        _ctx.AddUser("alexuser", "alex@example.com", systemAdmin: false, password: "Password123!x");
        using var browser = _ctx.NewBrowser();

        var final = await browser.SignInThroughAsync(Challenge, "alex");

        final.Should().Be($"{BaseUrl}/login?error={OidcSignInErrors.EmailMissing}");
    }

    // ------------------------------------------------------------------ any template from the directory

    [Fact]
    public async Task DirectoryTemplate_EveryFieldReachesTheSavedProviderAndTheSignIn()
    {
        var session = await NewSessionAsync("corp-login");
        session.GetProperty("name").GetString().Should().Be("oidc-2");
        session.GetProperty("displayName").GetString().Should().Be("Corp");
        session.GetProperty("template").GetProperty("authorityHint").GetString().Should().Be("Ask the IT department.");
        var id = await PrepareSessionAsync(templateId: "corp-login", name: "oidc-2", sessionId: session.GetProperty("id").GetString());
        (await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/checks"))).GetProperty("checks").GetProperty("passed").GetBoolean().Should().BeTrue();

        await TestSignInAsync(id, "alex");

        // "nickname" is delivered by UserInfo only; the template maps username and display name to it.
        var test = (await Expect(Browser.GetAsync($"/api/settings/oidc/setup/{id}"))).GetProperty("testSignIn");
        test.GetProperty("claims").EnumerateArray()
            .Where(c => c.GetProperty("claim").GetString() == "nickname")
            .Select(c => c.GetProperty("value").GetString())
            .Should().Equal("Alex V.", "Alex V.");
        await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/save", new { enabled = true }));

        var provider = (await _ctx.OidcSettings.GetByNameAsync("oidc-2"))!;
        provider.Template.Should().Be("corp-login");
        provider.DisplayName.Should().Be("Corp");
        provider.Scopes.Should().Be("openid email profile");
        provider.Claims.Should().Be(new OidcClaimNames { Username = "nickname", DisplayName = "nickname", Email = "email" });
        provider.ClaimsFromUserInfo.Should().BeTrue();
        provider.Registration.Should().Be(RegistrationKinds.Manual);

        AddInvitation("alex@example.com", RoleId.Viewer);
        using var browser = _ctx.NewBrowser();
        (await browser.SignInThroughAsync($"{BaseUrl}/api/auth/oidc/oidc-2/challenge", "alex")).Should().StartWith($"{BaseUrl}/oidc-callback#token=");
        _ctx.FindUser("Alex_V_").Should().NotBeNull("the username is formed from the claim the template names");
    }

    // ------------------------------------------------------------------ helpers

    private static Task<JsonElement> Expect(Task<HttpResponseMessage> call, HttpStatusCode status = HttpStatusCode.OK) =>
        SsoBrowser.ExpectAsync(call, status);

    private static JsonElement Item(JsonElement report, string id) =>
        report.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("id").GetString() == id);

    private static JsonElement Claim(JsonElement testSignIn, string claim) =>
        testSignIn.GetProperty("claims").EnumerateArray().Single(c => c.GetProperty("claim").GetString() == claim);

    /// <summary>Where email, its verified flag, username and display name of a test sign-in came from.</summary>
    private static string?[] Sources(JsonElement testSignIn)
    {
        var sources = testSignIn.GetProperty("sources");
        return [.. new[] { "email", "emailVerified", "username", "displayName" }.Select(name => sources.GetProperty(name).GetString())];
    }

    private Task<JsonElement> NewSessionAsync(string templateId = TemplateId) =>
        Expect(Browser.PostJsonAsync("/api/settings/oidc/setup", new { templateId }));

    private static async Task<string> IdAsync(Task<JsonElement> session) => (await session).GetProperty("id").GetString()!;

    /// <summary>A session with address, installation and client: the steps before "Test".</summary>
    private async Task<string> PrepareSessionAsync(
        string templateId = TemplateId,
        string authority = Authority,
        string name = ProviderName,
        string? scopes = null,
        string? sessionId = null)
    {
        var id = sessionId ?? await IdAsync(NewSessionAsync(templateId));
        await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/discovery", new { authority }));
        await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/installation", new { baseUrl = BaseUrl, name }));
        await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/registration", new
        {
            clientId = TestIdentityProviderHost.ManualClientId,
            clientSecret = TestIdentityProviderHost.ManualClientSecret,
            scopes
        }));
        return id;
    }

    private async Task<string> PrepareCheckedSessionAsync(string? scopes = null)
    {
        var id = await PrepareSessionAsync(scopes: scopes);
        (await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/checks"))).GetProperty("checks")
            .GetProperty("passed").GetBoolean().Should().BeTrue();
        return id;
    }

    private async Task<string> TestSignInAsync(string sessionId, string? userId)
    {
        var start = await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{sessionId}/test-sign-in"));
        return await Browser.SignInThroughAsync(start.GetProperty("url").GetString()!, userId);
    }

    /// <summary>The whole setup flow with the template, as an administrator runs it: ends with an enabled provider.</summary>
    private async Task SetUpProviderAsync()
    {
        var id = await PrepareCheckedSessionAsync();
        await TestSignInAsync(id, "alex");
        var saved = await Expect(Browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/save", new { enabled = true }));
        saved.GetProperty("enabled").GetBoolean().Should().BeTrue();
    }

    /// <summary>A provider written straight to rsgo.oidc.json, for settings the setup flow would not let through.</summary>
    private async Task AddProviderDirectlyAsync(bool claimsFromUserInfo, string scopes = "openid profile email")
    {
        await _ctx.SystemConfig.SetBaseUrlAsync(BaseUrl);
        await _ctx.OidcSettings.AddAsync(new OidcProviderSettings
        {
            Name = ProviderName,
            DisplayName = "ams.identity",
            Authority = Authority,
            ClientId = TestIdentityProviderHost.ManualClientId,
            ClientSecret = TestIdentityProviderHost.ManualClientSecret,
            Scopes = scopes,
            Enabled = true,
            Template = TemplateId,
            ClaimsFromUserInfo = claimsFromUserInfo,
            TrustUnverifiedEmail = false
        });
    }

    private void AddInvitation(string email, RoleId role)
    {
        using var scope = _ctx.Services.CreateScope();
        var invitations = scope.ServiceProvider.GetRequiredService<IInvitationRepository>();
        var now = DateTime.UtcNow;
        invitations.Add(Invitation.Create(
            invitations.NextIdentity(), new EmailAddress(email), "plain-token", "token-hash",
            role, ScopeType.Global, null, UserId.Create(), now.AddDays(-1), now.AddDays(6)));
    }
}
