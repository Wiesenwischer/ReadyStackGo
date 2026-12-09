using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentAssertions;

namespace ReadyStackGo.IntegrationTests.Sso;

/// <summary>
/// The management API of the UserInfo issuer (plan E19), which the registration with entered
/// credentials uses: the password grant for <c>ams.identity:cli</c>, reading and registering a
/// deployment, reading a client's secret. The rules here are the ones the kind relies on.
/// </summary>
public partial class UserInfoIssuerTests
{
    private static readonly string ManagementApi = Issuer[..^"/oidc".Length] + "/api/v5";
    private const string Name = "rsgo-idp-test";
    private const string DeploymentId = "rsgo%3A" + Name;
    private const string WebClientId = "rsgo:" + Name + ":web";

    private static object RegistrationBody(
        string redirectUri = "http://localhost:5000/api/auth/oidc/ams-identity/callback",
        string type = "Server",
        string browserFlow = "Code",
        string[]? scopes = null) => new
    {
        services = new[]
        {
            new
            {
                id = "web",
                type,
                name = "ReadyStackGo",
                homeUrl = "http://localhost:5000",
                browserFlow,
                browserFlowLoginRedirectUris = new[] { redirectUri },
                directFlow = "None",
                createScope = false,
                scopes = (scopes ?? ["openid", "profile", "email"]).Select(s => new { name = s, type = "Implicit" }).ToArray()
            }
        }
    };

    private Task<HttpResponseMessage> PasswordGrantAsync(string username, string password, string clientId = "ams.identity:cli") =>
        _client.PostAsync($"{Issuer}/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "password",
            ["client_id"] = clientId,
            ["username"] = username,
            ["password"] = password
        }));

    private async Task<string> ManagementTokenAsync(string username = "alex.admin", string password = "alex-admin-password")
    {
        var response = await PasswordGrantAsync(username, password);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("access_token").GetString()!;
    }

    private async Task<HttpResponseMessage> ManagementAsync(HttpMethod method, string path, string? token, HttpContent? content = null)
    {
        using var request = new HttpRequestMessage(method, $"{ManagementApi}/{path}") { Content = content };
        if (token != null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
        return await _client.SendAsync(request);
    }

    private Task<HttpResponseMessage> RegisterAsync(string token, object? body = null, bool forceNewSecrets = false) =>
        ManagementAsync(HttpMethod.Put, $"deployments/{DeploymentId}/register{(forceNewSecrets ? "?forceNewSecrets=true" : "")}", token,
            JsonContent.Create(body ?? RegistrationBody()));

    private async Task<string> SecretAsync(string token)
    {
        var response = await ManagementAsync(HttpMethod.Get, $"clients/{Uri.EscapeDataString(WebClientId)}/client-secret", token);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<string>())!;
    }

    /// <summary>
    /// True if the token endpoint accepts client ID and secret: with a made-up code the answer is
    /// invalid_grant then, not invalid_client.
    /// </summary>
    private async Task<bool> ClientAuthenticatesAsync(string secret)
    {
        var response = await _client.PostAsync($"{Issuer}/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = "made-up",
            ["redirect_uri"] = "http://localhost:5000/api/auth/oidc/ams-identity/callback",
            ["client_id"] = WebClientId,
            ["client_secret"] = secret,
            ["code_verifier"] = "made-up"
        }));
        return await ErrorOf(response) != "invalid_client";
    }

    [Fact]
    public async Task PasswordGrant_AnAccountThatMayManageDeployments_GetsAToken()
    {
        (await ManagementTokenAsync()).Should().NotBeNullOrEmpty();
    }

    [Theory]
    [InlineData("nobody.here", "whatever", "ams.identity:cli", "invalid_request")]
    [InlineData("alex.admin", "wrong", "ams.identity:cli", "invalid_grant")]
    [InlineData("alex.admin", "alex-admin-password", "rsgo-manual", "unauthorized_client")]
    public async Task PasswordGrant_Errors_LikeTheRealTenant(string username, string password, string clientId, string error)
    {
        var response = await PasswordGrantAsync(username, password, clientId);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ErrorOf(response)).Should().Be(error);
    }

    [Theory]
    [InlineData("GET", "deployments/rsgo%3Aany")]
    [InlineData("PUT", "deployments/rsgo%3Aany/register")]
    [InlineData("GET", "clients/rsgo%3Aany%3Aweb/client-secret")]
    public async Task ManagementRoutes_WithoutAToken_Are401_AndWithoutTheRight_403(string method, string path)
    {
        // A request disposes its content: one per request.
        HttpContent? Content() => method == "PUT" ? JsonContent.Create(RegistrationBody()) : null;
        (await ManagementAsync(new HttpMethod(method), path, null, Content())).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await ManagementAsync(new HttpMethod(method), path, "not-a-token", Content())).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var viewer = await ManagementTokenAsync("victor.viewer", "victor-viewer-password");
        (await ManagementAsync(new HttpMethod(method), path, viewer, Content())).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task UnknownDeploymentAndClient_Are404()
    {
        var token = await ManagementTokenAsync();

        (await ManagementAsync(HttpMethod.Get, "deployments/rsgo%3Anowhere", token)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ManagementAsync(HttpMethod.Get, "clients/rsgo%3Anowhere%3Aweb/client-secret", token)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ForeignDeployment_IsSeeded_WithTheRedirectUriOfAnotherInstallation()
    {
        var token = await ManagementTokenAsync();

        var response = await ManagementAsync(HttpMethod.Get, "deployments/rsgo%3Ataken.example.com", token);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var web = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("services")[0];
        web.GetProperty("browserFlowLoginRedirectUris")[0].GetString().Should().Be("https://other.example.com/api/auth/oidc/ams-identity/callback");
    }

    [Fact]
    public async Task Register_CreatesTheDeploymentAndItsClient_WithAJsonSecret()
    {
        var token = await ManagementTokenAsync();

        (await RegisterAsync(token)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var deployment = await ManagementAsync(HttpMethod.Get, $"deployments/{DeploymentId}", token);
        deployment.StatusCode.Should().Be(HttpStatusCode.OK);
        var web = (await deployment.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("services")[0];
        web.GetProperty("id").GetString().Should().Be("web");
        web.GetProperty("browserFlowLoginRedirectUris")[0].GetString().Should().Be("http://localhost:5000/api/auth/oidc/ams-identity/callback");
        var secret = await SecretAsync(token);
        secret.Should().NotBeNullOrEmpty();
        (await ClientAuthenticatesAsync(secret)).Should().BeTrue();
    }

    [Fact]
    public async Task Register_Again_KeepsTheSecret_UnlessNewSecretsAreForced()
    {
        var token = await ManagementTokenAsync();
        await RegisterAsync(token);
        var first = await SecretAsync(token);

        await RegisterAsync(token);
        (await SecretAsync(token)).Should().Be(first);

        await RegisterAsync(token, forceNewSecrets: true);
        var renewed = await SecretAsync(token);
        renewed.Should().NotBe(first);
        (await ClientAuthenticatesAsync(first)).Should().BeFalse("the old secret is replaced");
        (await ClientAuthenticatesAsync(renewed)).Should().BeTrue();
    }

    [Fact]
    public async Task Register_LiftsARevocation()
    {
        var token = await ManagementTokenAsync();
        await RegisterAsync(token);
        (await _client.PostAsync($"test/clients/{Uri.EscapeDataString(WebClientId)}/revoke", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ClientAuthenticatesAsync(await SecretAsync(token))).Should().BeFalse();

        await RegisterAsync(token, forceNewSecrets: true);

        (await ClientAuthenticatesAsync(await SecretAsync(token))).Should().BeTrue();
    }

    [Fact]
    public async Task Register_WithAnotherMediaType_Is415()
    {
        var token = await ManagementTokenAsync();
        var body = JsonSerializer.Serialize(RegistrationBody());

        var response = await ManagementAsync(HttpMethod.Put, $"deployments/{DeploymentId}/register", token,
            new StringContent(body, Encoding.UTF8, "application/x-yaml"));

        response.StatusCode.Should().Be(HttpStatusCode.UnsupportedMediaType);
    }

    private static object InvalidBody(string reason) => reason switch
    {
        "type spelled differently" => RegistrationBody(type: "server"),
        "browser flow spelled differently" => RegistrationBody(browserFlow: "code"),
        "without the scope openid" => RegistrationBody(scopes: ["profile", "email"]),
        "http outside loopback" => RegistrationBody(redirectUri: "http://rsgo.example.com/api/auth/oidc/ams-identity/callback"),
        "no services" => new { services = Array.Empty<object>() },
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, null)
    };

    [Theory]
    [InlineData("type spelled differently")]
    [InlineData("browser flow spelled differently")]
    [InlineData("without the scope openid")]
    [InlineData("http outside loopback")]
    [InlineData("no services")]
    public async Task Register_InvalidBody_Is400WithAReason_AndCreatesNothing(string reason)
    {
        var token = await ManagementTokenAsync();

        var response = await RegisterAsync(token, InvalidBody(reason));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest, reason);
        (await response.Content.ReadAsStringAsync()).Should().NotBeNullOrWhiteSpace();
        (await ManagementAsync(HttpMethod.Get, $"deployments/{DeploymentId}", token)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Register_NotJson_Is400()
    {
        var token = await ManagementTokenAsync();

        var response = await ManagementAsync(HttpMethod.Put, $"deployments/{DeploymentId}/register", token,
            new StringContent("services: [web]", Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
