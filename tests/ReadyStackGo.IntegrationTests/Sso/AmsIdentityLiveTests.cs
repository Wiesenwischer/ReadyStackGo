using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using ReadyStackGo.Application.Services.IdentityProviders;
using ReadyStackGo.Application.Services.Oidc;
using ReadyStackGo.Infrastructure.Security.IdentityProviders;

namespace ReadyStackGo.IntegrationTests.Sso;

/// <summary>
/// The built-in template "ams.identity" against a real ams.identity. Skipped unless the address
/// of a tenant is given; never part of a CI run. Two stages, none of them needs a user (stage 1
/// also checks the registration with credentials with an invented account):
/// <list type="number">
/// <item><c>RSGO_LIVE_AMS_IDENTITY_AUTHORITY</c> (e.g. https://host/identity/tenant/oidc): the
/// discovery fits the template (issuer, endpoints, a UserInfo endpoint, no forced PAR) and
/// offers what ReadyStackGo needs from any provider (PKCE S256, the client secret in the form
/// of the token request, a signature algorithm it validates, the scopes of the template).</item>
/// <item>plus <c>RSGO_LIVE_AMS_IDENTITY_CLIENT_ID</c> and, if the redirect URI was not
/// registered for http://localhost:5000, <c>RSGO_LIVE_AMS_IDENTITY_BASE_URL</c>: the provider
/// accepts the authorization request ReadyStackGo builds (client, redirect URI, scopes).</item>
/// </list>
/// The sign-in itself is a browser test: e2e/live-ams-identity.spec.ts. It also tells from which
/// source the claims came (id token or UserInfo).
/// </summary>
[Trait("Category", "Live")]
public class AmsIdentityLiveTests
{
    public const string AuthorityVariable = "RSGO_LIVE_AMS_IDENTITY_AUTHORITY";
    public const string ClientIdVariable = "RSGO_LIVE_AMS_IDENTITY_CLIENT_ID";
    public const string BaseUrlVariable = "RSGO_LIVE_AMS_IDENTITY_BASE_URL";

    private const string TemplateId = "ams-identity";
    private const string ProviderName = "ams-identity";

    private static string? Variable(string name) =>
        Environment.GetEnvironmentVariable(name) is { } value && !string.IsNullOrWhiteSpace(value) ? value.Trim() : null;

    [SkippableFact]
    public async Task Stage1_TheDiscoveryOfTheRealProvider_FitsTheTemplate()
    {
        var authority = Variable(AuthorityVariable);
        Skip.If(authority == null, $"Set {AuthorityVariable} to the OpenID Connect address of an ams.identity tenant.");

        await using var ctx = await StartAsync();
        var browser = ctx.Browser;

        // Step "Provider address" of the setup flow, as the administrator runs it.
        var id = (await Expect(browser.PostJsonAsync("/api/settings/oidc/setup", new { templateId = TemplateId }))).GetProperty("id").GetString();
        var session = await Expect(browser.PostJsonAsync($"/api/settings/oidc/setup/{id}/discovery", new { authority }));
        var discovery = session.GetProperty("discovery");
        discovery.GetProperty("passed").GetBoolean().Should().BeTrue($"discovery, issuer and endpoints must pass: {discovery}");

        // All checks with the settings of the template, before any client exists.
        var template = ctx.Services.GetRequiredService<IIdentityProviderTemplateCatalog>().GetTemplate(TemplateId)!;
        using var scope = ctx.Services.CreateScope();
        var report = await scope.ServiceProvider.GetRequiredService<IOidcConnectionChecker>().CheckAsync(
            new OidcCheckRequest(authority!, null, null, template.Scopes, null, template.RequirePar, template.ClaimsFromUserInfo),
            OidcCheckScope.Full);
        var checks = string.Join("; ", report.Items.Select(i => $"{i.Id}={i.Status} ({i.Detail})"));
        report.Items.Single(i => i.Id == OidcCheckIds.UserInfo).Status.Should().Be(OidcCheckStatus.Passed, checks);
        report.Items.Single(i => i.Id == OidcCheckIds.Par).Status.Should().NotBe(OidcCheckStatus.Failed, checks);
        report.ParRequired.Should().BeFalse("the template uses no PAR; a provider that forces it needs requirePar in the template");

        // What the sign-in relies on beyond the checks.
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        var document = JsonDocument.Parse(await http.GetStringAsync($"{authority!.TrimEnd('/')}/.well-known/openid-configuration")).RootElement;
        Values(document, "code_challenge_methods_supported").Should().Contain("S256", "ReadyStackGo always sends PKCE with S256");
        Values(document, "response_types_supported").Should().Contain("code");
        if (document.TryGetProperty("token_endpoint_auth_methods_supported", out _))
        {
            Values(document, "token_endpoint_auth_methods_supported").Should().Contain("client_secret_post",
                "ReadyStackGo sends the client secret in the form of the token request");
        }
        if (document.TryGetProperty("id_token_signing_alg_values_supported", out _))
        {
            Values(document, "id_token_signing_alg_values_supported").Should().IntersectWith(["RS256", "ES256", "PS256"],
                "the id token must be signed with an algorithm ReadyStackGo validates");
        }
        if (document.TryGetProperty("scopes_supported", out _))
        {
            Values(document, "scopes_supported").Should().Contain(["profile", "email"], "the template requests these scopes");
        }
    }

    [SkippableFact]
    public async Task Stage2_TheRealProvider_AcceptsTheAuthorizationRequestOfReadyStackGo()
    {
        var authority = Variable(AuthorityVariable);
        var clientId = Variable(ClientIdVariable);
        Skip.If(authority == null || clientId == null,
            $"Set {AuthorityVariable} and {ClientIdVariable} (and {BaseUrlVariable} if the redirect URI was registered for another address than {TestIdentityProviderHost.RsgoBaseUrl}).");
        var baseUrl = (Variable(BaseUrlVariable) ?? TestIdentityProviderHost.RsgoBaseUrl).TrimEnd('/');

        await using var ctx = await StartAsync();
        var template = ctx.Services.GetRequiredService<IIdentityProviderTemplateCatalog>().GetTemplate(TemplateId)!;
        await ctx.SystemConfig.SetBaseUrlAsync(baseUrl);
        await ctx.OidcSettings.AddAsync(new OidcProviderSettings
        {
            Name = ProviderName,
            DisplayName = template.ProviderDisplayName ?? template.Name,
            Authority = authority!,
            ClientId = clientId!,
            // The secret is not sent to the authorization endpoint; the token exchange needs it.
            ClientSecret = null,
            Scopes = template.Scopes,
            Enabled = true,
            Template = template.Id,
            Registration = template.RegistrationKind,
            RequirePar = template.RequirePar,
            Claims = template.Claims,
            ClaimsFromUserInfo = template.ClaimsFromUserInfo
        });

        // The challenge of the sign-in page: ReadyStackGo redirects to the provider.
        var challenge = await ctx.Browser.GetAsync($"{TestIdentityProviderHost.RsgoBaseUrl}/api/auth/oidc/{ProviderName}/challenge");
        challenge.StatusCode.Should().Be(HttpStatusCode.Redirect, await challenge.Content.ReadAsStringAsync());
        var authorizeUrl = challenge.Headers.Location!;
        var redirectUri = $"{baseUrl}/api/auth/oidc/{ProviderName}/callback";
        System.Web.HttpUtility.ParseQueryString(authorizeUrl.Query)["redirect_uri"].Should().Be(redirectUri);

        // RFC 6749, 4.1.2.1: with an unknown client or redirect URI an authorization server does
        // not redirect back but reports the error itself. So without anyone signing in, a
        // success or a redirect elsewhere means client and redirect URI are accepted.
        using var handler = new HttpClientHandler { AllowAutoRedirect = false };
        using var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(15) };
        using var response = await http.GetAsync(authorizeUrl);
        var body = await response.Content.ReadAsStringAsync();

        ((int)response.StatusCode).Should().BeInRange(200, 399,
            $"the provider must accept client {clientId} with the redirect URI {redirectUri}. It answered: {body}");
        if (response.Headers.Location is { } next)
        {
            next.ToString().Should().NotStartWith(redirectUri,
                "a return to ReadyStackGo without a sign-in carries an error (for example an unregistered scope)");
        }
    }

    /// <summary>
    /// Stage 1 of the registration with credentials, without an account: the token endpoint of
    /// the tenant accepts the password grant for ams.identity:cli and rejects an invented account
    /// as "credentials rejected" (not "unreachable" or "registration failed"), and the management
    /// API exists under the tenant address (401 without a token).
    /// </summary>
    [SkippableFact]
    public async Task Stage1_TheRegistration_RejectsAnInventedAccount_AndTheManagementApiExists()
    {
        var authority = Variable(AuthorityVariable);
        Skip.If(authority == null, $"Set {AuthorityVariable} to the OpenID Connect address of an ams.identity tenant.");

        var method = new AmsIdentityRegistrationMethod(
            new AmsIdentityManagementClient(new RealHttpClientFactory(), NullLogger<AmsIdentityManagementClient>.Instance),
            NullLogger<AmsIdentityRegistrationMethod>.Instance);
        var context = new RegistrationContext(authority!, ProviderName, "ReadyStackGo (live test)", "http://localhost:5000",
            "http://localhost:5000/api/auth/oidc/ams-identity/callback", "http://localhost:5000/api/sso/registration/callback", "state",
            new RegistrationInputValues(new Dictionary<string, string>
            {
                ["username"] = $"rsgo-live-probe-{Guid.NewGuid():N}",
                ["password"] = Guid.NewGuid().ToString("N"),
                ["registrationName"] = "rsgo-live-probe"
            }));

        var act = () => method.StartAsync(context, CancellationToken.None);

        var rejected = (await act.Should().ThrowAsync<ClientRegistrationException>()).Which;
        rejected.Code.Should().Be(ClientRegistrationErrors.CredentialsRejected, rejected.Message);

        var tenant = AmsIdentityManagementClient.TenantAddress(authority!)!;
        using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(15) };
        using var response = await http.GetAsync($"{tenant}/api/v5/deployments/{Uri.EscapeDataString("rsgo:rsgo-live-probe")}");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized, "the management API answers without a token, so it exists at the tenant address");
    }

    private sealed class RealHttpClientFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) =>
            new(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(15) };
    }

    private static async Task<SsoTestContext> StartAsync()
    {
        var ctx = await SsoTestContext.StartAsync(
            writeTemplates: _ => { },
            realNetwork: true);
        ctx.Browser.Token = await ctx.CreatePasswordAdminAsync();
        return ctx;
    }

    private static Task<JsonElement> Expect(Task<HttpResponseMessage> call) => SsoBrowser.ExpectAsync(call, HttpStatusCode.OK);

    private static List<string?> Values(JsonElement document, string name) =>
        document.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array
            ? value.EnumerateArray().Select(v => v.GetString()).ToList()
            : [];
}
