using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using ReadyStackGo.Application.Services.IdentityProviders;
using ReadyStackGo.Application.Services.Oidc;
using ReadyStackGo.Infrastructure.Security.Authentication;

namespace ReadyStackGo.Infrastructure.Security.IdentityProviders;

/// <summary>
/// The calls of the ams.identity management API (v5) a registration needs. <c>{tenant}</c> is
/// the provider address without its trailing <c>/oidc</c>:
/// <list type="number">
/// <item>V1, sign in: password grant for the public client <c>ams.identity:cli</c> at the token
/// endpoint from the discovery.</item>
/// <item>V2, find: <c>GET {tenant}/api/v5/deployments/{deploymentId}</c>.</item>
/// <item>V3 create and V4 renew: <c>PUT {tenant}/api/v5/deployments/{deploymentId}/register</c>
/// with a JSON body (V4 with <c>forceNewSecrets=true</c>), then
/// <c>GET {tenant}/api/v5/clients/{clientId}/client-secret</c>.</item>
/// </list>
/// The account needs the right <c>ManageDeployments</c>. IDs in the path are escaped like the
/// ams.identity client library does. Requests go only to scheme, host and port of the provider
/// address, through the named client <see cref="HttpClientName"/>, which never follows a redirect
/// (a 307 or 308 would resend the form with the password to another address).
/// </summary>
public class AmsIdentityManagementClient
{
    /// <summary>Named HTTP client for registrations: 10 s per call, no automatic redirects.</summary>
    public const string HttpClientName = "OidcRegistration";

    /// <summary>Public client of ams.identity for its command line and management sign-ins.</summary>
    public const string CliClientId = "ams.identity:cli";

    public const string Product = "rsgo";
    public const string ServiceId = "web";

    private const int MaxReasonLength = 200;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<AmsIdentityManagementClient> _logger;

    public AmsIdentityManagementClient(IHttpClientFactory httpClientFactory, ILogger<AmsIdentityManagementClient> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public static string DeploymentId(string registrationName) => $"{Product}:{registrationName}";

    public static string ClientId(string registrationName) => $"{DeploymentId(registrationName)}:{ServiceId}";

    /// <summary>The tenant address (provider address without <c>/oidc</c>), or null if the address does not end with it.</summary>
    public static string? TenantAddress(string authority)
    {
        var trimmed = authority.Trim().TrimEnd('/');
        if (!trimmed.EndsWith("/oidc", StringComparison.OrdinalIgnoreCase) ||
            !Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return null;
        }
        return trimmed[..^"/oidc".Length];
    }

    /// <summary>Reads the token endpoint from the discovery of <paramref name="authority"/>.</summary>
    public async Task<string> GetTokenEndpointAsync(string authority, CancellationToken ct)
    {
        var client = _httpClientFactory.CreateClient(IOidcService.HttpClientName);
        var address = OidcService.DiscoveryAddress(authority);
        string json;
        try
        {
            using var response = await client.GetAsync(address, ct);
            if ((int)response.StatusCode >= 500)
            {
                throw Unreachable(authority);
            }
            if (!response.IsSuccessStatusCode)
            {
                throw Failed($"The discovery document of {authority} answered {(int)response.StatusCode}.",
                    "The provider address must end with /oidc, and its token endpoint must be at the same address. Check the provider address, or enter a client ID and secret instead.");
            }
            json = await response.Content.ReadAsStringAsync(ct);
        }
        catch (Exception ex) when (IsTransportFailure(ex, ct))
        {
            _logger.LogWarning("Discovery {Address} not reachable for a registration: {Error}", address, ex.Message);
            throw Unreachable(authority, ex);
        }

        using var doc = TryParse(json);
        var tokenEndpoint = Str(doc?.RootElement, "token_endpoint");
        if (!OidcEndpointUrls.IsHttp(tokenEndpoint) || !SameOrigin(tokenEndpoint!, authority))
        {
            throw Failed("The token endpoint is missing or not at the provider address.",
                "The provider address must end with /oidc, and its token endpoint must be at the same address. Check the provider address, or enter a client ID and secret instead.");
        }
        return tokenEndpoint!;
    }

    /// <summary>V1: signs in with name and password and returns the access token.</summary>
    public async Task<string> SignInAsync(string authority, string tokenEndpoint, string username, string password, CancellationToken ct)
    {
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "password",
            ["client_id"] = CliClientId,
            ["username"] = username,
            ["password"] = password
        });

        using var response = await SendAsync(authority, () => new HttpRequestMessage(HttpMethod.Post, tokenEndpoint) { Content = content }, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        using var doc = TryParse(body);
        var error = Str(doc?.RootElement, "error");

        if (response.IsSuccessStatusCode)
        {
            var token = Str(doc?.RootElement, "access_token");
            if (string.IsNullOrEmpty(token))
            {
                throw Failed("The sign-in returned no access token.", Unexpected((int)response.StatusCode));
            }
            return token;
        }

        // ams.identity answers an unknown account with invalid_request ("The specified username does
        // not exist.", seen at a tenant on 03.12.2026) and a wrong password with invalid_grant. The
        // request itself is checked before it is sent, so both mean the account was rejected.
        if (error is "invalid_grant" or "invalid_request" ||
            (response.StatusCode == HttpStatusCode.Unauthorized && string.IsNullOrEmpty(error)))
        {
            throw new ClientRegistrationException(ClientRegistrationErrors.CredentialsRejected,
                "Nothing was registered. Check both and try again.",
                "ams.identity rejected the account name or password",
                new Dictionary<string, string>
                {
                    [AmsIdentityRegistrationMethod.UsernameInput] = "Check the account name.",
                    [AmsIdentityRegistrationMethod.PasswordInput] = "Enter the password again."
                });
        }

        if (!string.IsNullOrEmpty(error) && IsOAuthErrorCode(error))
        {
            // The tenant does not allow this sign-in (client, grant type); the password may be right.
            // Only the code is shown: error_description could repeat the account name.
            throw Failed($"The sign-in for registrations was refused ({error}).",
                $"It does not allow this sign-in for registrations ({error}). Enter a client ID and secret instead.");
        }

        throw Failed($"The sign-in answered {(int)response.StatusCode}.", Unexpected((int)response.StatusCode));
    }

    /// <summary>V2: the deployment under <paramref name="deploymentId"/>, or null if there is none.</summary>
    public async Task<AmsIdentityDeployment?> GetDeploymentAsync(string authority, string tenant, string accessToken, string deploymentId, CancellationToken ct)
    {
        var url = $"{tenant}/api/v5/deployments/{Uri.EscapeDataString(deploymentId)}";
        using var response = await SendAsync(authority, () => Authorized(HttpMethod.Get, url, accessToken), ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
        ThrowForManagementStatus(response);

        var json = await response.Content.ReadAsStringAsync(ct);
        using var doc = TryParse(json);
        if (doc?.RootElement is not { ValueKind: JsonValueKind.Object } root)
        {
            throw Failed("The deployment could not be read.", Unexpected((int)response.StatusCode));
        }

        var services = new List<AmsIdentityService>();
        if (root.TryGetProperty("services", out var list) && list.ValueKind == JsonValueKind.Array)
        {
            foreach (var service in list.EnumerateArray())
            {
                var redirectUris = new List<string>();
                if (service.ValueKind == JsonValueKind.Object &&
                    service.TryGetProperty("browserFlowLoginRedirectUris", out var uris) && uris.ValueKind == JsonValueKind.Array)
                {
                    redirectUris.AddRange(uris.EnumerateArray().Where(u => u.ValueKind == JsonValueKind.String).Select(u => u.GetString()!));
                }
                services.Add(new AmsIdentityService(Str(service, "id") ?? string.Empty, Str(service, "homeUrl"), redirectUris));
            }
        }
        return new AmsIdentityDeployment(Str(root, "id") ?? deploymentId, services);
    }

    /// <summary>V3 and V4: creates or replaces the deployment; V4 renews the secrets.</summary>
    public async Task RegisterAsync(
        string authority, string tenant, string accessToken, string deploymentId, string homeUrl, string redirectUri,
        bool forceNewSecrets, RegistrationInputValues inputs, CancellationToken ct)
    {
        var url = $"{tenant}/api/v5/deployments/{Uri.EscapeDataString(deploymentId)}/register" +
                  (forceNewSecrets ? "?forceNewSecrets=true" : string.Empty);
        var body = JsonSerializer.Serialize(RegistrationBody(homeUrl, redirectUri), JsonOptions);

        using var response = await SendAsync(authority, () =>
        {
            var request = Authorized(HttpMethod.Put, url, accessToken);
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");
            return request;
        }, ct);

        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            var reason = Reason(await response.Content.ReadAsStringAsync(ct), inputs);
            throw Failed("ams.identity refused the registration.",
                reason == null
                    ? "It refused the registration. Check the address of this installation in the step “This installation”, or enter a client ID and secret instead."
                    : $"It refused the registration: {reason}. Check the address of this installation in the step “This installation”, or enter a client ID and secret instead.");
        }
        ThrowForManagementStatus(response);
    }

    /// <summary>Reads the current secret of a client.</summary>
    public async Task<string> GetClientSecretAsync(string authority, string tenant, string accessToken, string clientId, CancellationToken ct)
    {
        var url = $"{tenant}/api/v5/clients/{Uri.EscapeDataString(clientId)}/client-secret";
        using var response = await SendAsync(authority, () => Authorized(HttpMethod.Get, url, accessToken), ct);
        ThrowForManagementStatus(response);

        var body = await response.Content.ReadAsStringAsync(ct);
        string? secret;
        if (string.Equals(response.Content.Headers.ContentType?.MediaType, "text/plain", StringComparison.OrdinalIgnoreCase))
        {
            // The API may answer a string result as plain text.
            secret = body.Trim();
        }
        else
        {
            using var doc = TryParse(body);
            secret = doc?.RootElement is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;
        }
        if (string.IsNullOrEmpty(secret))
        {
            throw Failed("ams.identity returned no client secret.", Unexpected((int)response.StatusCode));
        }
        return secret;
    }

    /// <summary>The body of the registration: one confidential browser-flow client "web".</summary>
    public static object RegistrationBody(string homeUrl, string redirectUri) => new
    {
        services = new[]
        {
            new
            {
                id = ServiceId,
                type = "Server",
                name = "ReadyStackGo",
                homeUrl,
                browserFlow = "Code",
                browserFlowLoginRedirectUris = new[] { redirectUri },
                directFlow = "None",
                createScope = false,
                scopes = new[]
                {
                    new { name = "openid", type = "Implicit" },
                    new { name = "profile", type = "Implicit" },
                    new { name = "email", type = "Implicit" }
                }
            }
        }
    };

    /// <summary>Sends a request to the provider's origin; transport failures and 5xx become "unreachable", 3xx "registration_failed".</summary>
    private async Task<HttpResponseMessage> SendAsync(string authority, Func<HttpRequestMessage> create, CancellationToken ct)
    {
        using var request = create();
        if (request.RequestUri == null || !SameOrigin(request.RequestUri.ToString(), authority))
        {
            throw Failed("A management call would leave the provider address.",
                "The provider address must end with /oidc, and its token endpoint must be at the same address. Check the provider address, or enter a client ID and secret instead.");
        }

        var client = _httpClientFactory.CreateClient(HttpClientName);
        HttpResponseMessage response;
        try
        {
            response = await client.SendAsync(request, ct);
        }
        catch (Exception ex) when (IsTransportFailure(ex, ct))
        {
            _logger.LogWarning("ams.identity management call {Method} {Path} failed: {Error}",
                request.Method, request.RequestUri.AbsolutePath, ex.Message);
            throw Unreachable(authority, ex);
        }

        var status = (int)response.StatusCode;
        _logger.LogInformation("ams.identity management call {Method} {Path} answered {Status}",
            request.Method, request.RequestUri.AbsolutePath, status);
        if (status >= 500)
        {
            response.Dispose();
            throw Unreachable(authority);
        }
        if (status is >= 300 and < 400)
        {
            response.Dispose();
            throw Failed($"ams.identity answered with a redirect ({status}).", Unexpected(status));
        }
        return response;
    }

    private static HttpRequestMessage Authorized(HttpMethod method, string url, string accessToken)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        // The API offers several formats; without Accept a string result may come as plain text.
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return request;
    }

    private static void ThrowForManagementStatus(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }
        if (response.StatusCode == HttpStatusCode.Forbidden)
        {
            throw new ClientRegistrationException(ClientRegistrationErrors.NotPermitted,
                "It needs the right to manage deployments in ams.identity.",
                "This account may not register clients",
                new Dictionary<string, string>
                {
                    [AmsIdentityRegistrationMethod.UsernameInput] = "This account may not manage deployments."
                });
        }
        throw Failed($"ams.identity answered {(int)response.StatusCode}.", Unexpected((int)response.StatusCode));
    }

    /// <summary>The reason of a refused registration as text: at most 200 characters, dropped if it repeats an input.</summary>
    private static string? Reason(string body, RegistrationInputValues inputs)
    {
        string? text = null;
        using (var doc = TryParse(body))
        {
            var root = doc?.RootElement;
            text = root switch
            {
                { ValueKind: JsonValueKind.String } s => s.GetString(),
                { ValueKind: JsonValueKind.Object } => Str(root, "detail") ?? Str(root, "message") ?? Str(root, "title") ?? Str(root, "error_description"),
                _ => null
            };
        }
        text ??= PlainText(body);
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        text = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).TrimEnd('.');
        if (inputs.OccursIn(text))
        {
            return null;
        }
        return text.Length > MaxReasonLength ? text[..MaxReasonLength] + "…" : text;

        // A body that is not JSON, HTML or XML is the reason itself.
        static string? PlainText(string value)
        {
            var start = value.TrimStart();
            return start.StartsWith('{') || start.StartsWith('[') || start.StartsWith('<') ? null : value;
        }
    }

    private static bool IsOAuthErrorCode(string error) =>
        error.Length <= 64 && error.All(c => c is >= 'a' and <= 'z' or '_');

    private static bool SameOrigin(string url, string authority) =>
        Uri.TryCreate(url, UriKind.Absolute, out var a) &&
        Uri.TryCreate(authority.Trim(), UriKind.Absolute, out var b) &&
        string.Equals(a.Scheme, b.Scheme, StringComparison.OrdinalIgnoreCase) &&
        string.Equals(a.IdnHost, b.IdnHost, StringComparison.OrdinalIgnoreCase) &&
        a.Port == b.Port;

    private static bool IsTransportFailure(Exception ex, CancellationToken ct) =>
        ex is HttpRequestException or IOException ||
        (ex is TaskCanceledException && !ct.IsCancellationRequested);

    private static string Unexpected(int status) =>
        $"It answered unexpectedly ({status}). Try again later, or enter a client ID and secret instead.";

    private static ClientRegistrationException Unreachable(string authority, Exception? inner = null) =>
        new(ClientRegistrationErrors.Unreachable,
            $"ReadyStackGo could not reach {authority}. Check the provider address and the network, then try again.",
            "ams.identity is not reachable", null, inner);

    private static ClientRegistrationException Failed(string logMessage, string text) =>
        new(ClientRegistrationErrors.RegistrationFailed, text, "ams.identity did not register this installation",
            null, new InvalidOperationException(logMessage));

    private static JsonDocument? TryParse(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }
        try
        {
            return JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? Str(JsonElement? element, string name) =>
        element is { ValueKind: JsonValueKind.Object } e && e.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}

/// <summary>A deployment as V2 returns it, reduced to what decides "own or foreign".</summary>
public sealed record AmsIdentityDeployment(string Id, IReadOnlyList<AmsIdentityService> Services);

public sealed record AmsIdentityService(string Id, string? HomeUrl, IReadOnlyList<string> BrowserFlowLoginRedirectUris);
