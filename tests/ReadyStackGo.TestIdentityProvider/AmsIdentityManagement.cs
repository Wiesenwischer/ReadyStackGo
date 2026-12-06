using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ReadyStackGo.TestIdentityProvider;

/// <summary>An account of the management API: signs in with the password grant for <c>ams.identity:cli</c>.</summary>
public sealed record ManagementAccount(string Username, string Password, bool ManageDeployments, string UserId);

public static class ManagementAccounts
{
    /// <summary>May manage deployments (right <c>ManageDeployments</c>).</summary>
    public static readonly ManagementAccount AlexAdmin = new("alex.admin", "alex-admin-password", true, "uid-alex-admin");

    /// <summary>Signs in, but may not manage deployments (403).</summary>
    public static readonly ManagementAccount VictorViewer = new("victor.viewer", "victor-viewer-password", false, "uid-victor-viewer");

    public static readonly IReadOnlyList<ManagementAccount> All = [AlexAdmin, VictorViewer];
}

public sealed record ManagementGrant(ManagementAccount Account, DateTimeOffset ExpiresAt);

public sealed record ManagedScope(string Name, string Type);

public sealed record ManagedService(
    string Id,
    string Type,
    string? Name,
    string? HomeUrl,
    string BrowserFlow,
    IReadOnlyList<string> BrowserFlowLoginRedirectUris,
    string DirectFlow,
    bool CreateScope,
    IReadOnlyList<ManagedScope> Scopes);

public sealed record ManagedDeployment(
    string Id,
    string ProductId,
    string Owner,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<ManagedService> Services);

/// <summary>
/// The parts of the ams.identity management API (v5) a registration with credentials uses, at
/// the tenant of the UserInfo issuer (<c>/identity/main/api/v5</c>): the password grant for the
/// public client <c>ams.identity:cli</c> at the issuer's token endpoint, reading a deployment,
/// registering one (JSON, creates or replaces, <c>forceNewSecrets</c>) and reading a client's
/// secret. Without a valid token 401, without the right <c>ManageDeployments</c> 403, unknown 404.
/// Redirect URIs are accepted with https or with http on loopback only, so a 400 with a reason
/// can be tested; what the real ams.identity refuses is not known.
/// </summary>
internal static partial class AmsIdentityManagement
{
    public const string CliClientId = "ams.identity:cli";
    public const string ApiPath = "/identity/main/api/v5";

    /// <summary>A deployment of another installation, so "name taken" can be tested.</summary>
    public const string ForeignDeploymentId = "rsgo:taken.example.com";

    public static void Seed(ProviderState state)
    {
        var now = DateTimeOffset.UtcNow;
        var service = new ManagedService("web", "Server", "ReadyStackGo", "https://other.example.com", "Code",
            ["https://other.example.com/api/auth/oidc/ams-identity/callback"], "None", false,
            [new ManagedScope("openid", "Implicit"), new ManagedScope("profile", "Implicit"), new ManagedScope("email", "Implicit")]);
        state.Deployments[ForeignDeploymentId] = new ManagedDeployment(ForeignDeploymentId, "rsgo", "uid-someone-else", now, now, [service]);
        var clientId = $"{ForeignDeploymentId}:web";
        state.Clients[clientId] = new RegisteredClient
        {
            ClientId = clientId,
            ClientSecret = ProviderState.NewToken(),
            RedirectUris = service.BrowserFlowLoginRedirectUris
        };
    }

    /// <summary>
    /// The password grant of the token endpoint, before any client authentication. Null if the
    /// request is not a password grant (the token endpoint handles it as before).
    /// </summary>
    public static IResult? TryPasswordGrant(IFormCollection form, ProviderState state)
    {
        if (form["grant_type"] != "password")
        {
            return null;
        }
        if (form["client_id"] != CliClientId)
        {
            return Program.OAuthError("unauthorized_client", "The password grant is allowed for ams.identity:cli only.");
        }

        // Like ams.identity: an unknown account is invalid_request, a wrong password invalid_grant.
        var account = ManagementAccounts.All.FirstOrDefault(a =>
            string.Equals(a.Username, form["username"].ToString(), StringComparison.OrdinalIgnoreCase));
        if (account == null)
        {
            return Program.OAuthError("invalid_request", "The specified username does not exist.");
        }
        if (!string.Equals(account.Password, form["password"].ToString(), StringComparison.Ordinal))
        {
            return Program.OAuthError("invalid_grant", "The specified username/password couple is invalid.");
        }

        var token = ProviderState.NewToken();
        state.ManagementTokens[token] = new ManagementGrant(account, DateTimeOffset.UtcNow + ProviderState.AccessTokenLifetime);
        return Results.Json(new
        {
            access_token = token,
            token_type = "Bearer",
            expires_in = (int)ProviderState.AccessTokenLifetime.TotalSeconds
        });
    }

    public static void Map(WebApplication app, ProviderState state)
    {
        var group = app.MapGroup(ApiPath);

        group.MapGet("/deployments/{deploymentId}", async (HttpRequest request, string deploymentId) =>
        {
            await DelayAsync(state);
            if (Authorize(request, state) is { } denied)
            {
                return denied;
            }
            return state.Deployments.TryGetValue(deploymentId, out var deployment)
                ? Results.Json(deployment)
                : Results.NotFound();
        });

        group.MapPut("/deployments/{deploymentId}/register", async (HttpRequest request, string deploymentId, bool? forceNewSecrets) =>
        {
            await DelayAsync(state);
            if (Authorize(request, state) is { } denied)
            {
                return denied;
            }
            if (!DeploymentIdPattern().IsMatch(deploymentId))
            {
                return Results.Text($"The deployment id '{deploymentId}' does not match ^[a-z0-9._-]{{1,15}}(:[a-z0-9._-]{{1,60}})?$.", statusCode: 400);
            }
            if (request.ContentType?.StartsWith("application/json", StringComparison.OrdinalIgnoreCase) != true)
            {
                return Results.Text("The registration must be sent as application/json.", statusCode: 415);
            }

            List<ManagedService> services;
            try
            {
                using var doc = await JsonDocument.ParseAsync(request.Body);
                services = ReadServices(doc.RootElement);
            }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
            {
                return Results.Text($"The registration is not valid: {ex.Message}", statusCode: 400);
            }

            var web = services.FirstOrDefault(s => s.Id == "web");
            if (web == null)
            {
                return Results.Text("The registration has no service 'web'.", statusCode: 400);
            }
            // Ordinal, in the spelling of the library (plan E19): a kind that writes "server" shows up here.
            if (!string.Equals(web.Type, "Server", StringComparison.Ordinal) ||
                !string.Equals(web.BrowserFlow, "Code", StringComparison.Ordinal))
            {
                return Results.Text("The service 'web' must be of type Server with browser flow Code.", statusCode: 400);
            }
            if (web.BrowserFlowLoginRedirectUris.Count == 0)
            {
                return Results.Text("At least one login redirect URI is required for browser flow Code.", statusCode: 400);
            }
            if (!web.Scopes.Any(s => s.Name == "openid"))
            {
                return Results.Text("The scope openid is missing.", statusCode: 400);
            }

            var redirectUris = new List<string>();
            foreach (var entry in web.BrowserFlowLoginRedirectUris)
            {
                var absolute = Resolve(entry, web.HomeUrl);
                if (absolute == null || !Accepted(absolute))
                {
                    return Results.Text($"The redirect URI '{entry}' is not allowed: use https, or http on localhost only.", statusCode: 400);
                }
                redirectUris.Add(absolute.ToString());
            }

            var grant = Grant(request, state)!;
            var now = DateTimeOffset.UtcNow;
            var existing = state.Deployments.TryGetValue(deploymentId, out var previous) ? previous : null;
            state.Deployments[deploymentId] = new ManagedDeployment(
                deploymentId,
                deploymentId.Split(':')[0],
                grant.Account.UserId,
                existing?.CreatedAt ?? now,
                now,
                services);

            var clientId = $"{deploymentId}:web";
            var keep = existing != null && forceNewSecrets != true && state.Clients.ContainsKey(clientId);
            var secret = keep ? state.Clients[clientId].ClientSecret : ProviderState.NewToken();
            // A new client object: a revocation of the old one does not carry over.
            state.Clients[clientId] = new RegisteredClient { ClientId = clientId, ClientSecret = secret, RedirectUris = redirectUris };
            return Results.NoContent();
        });

        group.MapGet("/clients/{clientId}/client-secret", async (HttpRequest request, string clientId) =>
        {
            await DelayAsync(state);
            if (Authorize(request, state) is { } denied)
            {
                return denied;
            }
            return state.Clients.TryGetValue(clientId, out var client) && state.Deployments.ContainsKey(DeploymentOf(clientId))
                ? Results.Json(client.ClientSecret)
                : Results.NotFound();
        });

        // Test control: delay every management call (the "registering" state for screenshots).
        app.MapPost("/test/management/delay/{milliseconds:int}", (int milliseconds) =>
        {
            state.ManagementDelayMilliseconds = Math.Clamp(milliseconds, 0, 30_000);
            return Results.NoContent();
        });
    }

    private static ManagementGrant? Grant(HttpRequest request, ProviderState state)
    {
        var token = AuthenticationHeaderValue.TryParse(request.Headers.Authorization, out var header) &&
                    string.Equals(header.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase)
            ? header.Parameter
            : null;
        return !string.IsNullOrEmpty(token) && state.ManagementTokens.TryGetValue(token, out var grant) && grant.ExpiresAt > DateTimeOffset.UtcNow
            ? grant
            : null;
    }

    private static IResult? Authorize(HttpRequest request, ProviderState state)
    {
        var grant = Grant(request, state);
        if (grant == null)
        {
            return Results.StatusCode((int)HttpStatusCode.Unauthorized);
        }
        return grant.Account.ManageDeployments ? null : Results.StatusCode((int)HttpStatusCode.Forbidden);
    }

    private static List<ManagedService> ReadServices(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("services", out var list) || list.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException("services is missing");
        }

        var services = new List<ManagedService>();
        foreach (var s in list.EnumerateArray())
        {
            services.Add(new ManagedService(
                Required(s, "id"),
                Required(s, "type"),
                Optional(s, "name"),
                Optional(s, "homeUrl"),
                Optional(s, "browserFlow") ?? "None",
                Strings(s, "browserFlowLoginRedirectUris"),
                Optional(s, "directFlow") ?? "None",
                s.TryGetProperty("createScope", out var create) && create.ValueKind == JsonValueKind.True,
                s.TryGetProperty("scopes", out var scopes) && scopes.ValueKind == JsonValueKind.Array
                    ? scopes.EnumerateArray().Select(x => new ManagedScope(Required(x, "name"), Optional(x, "type") ?? "Implicit")).ToList()
                    : []));
        }
        return services;
    }

    private static string Required(JsonElement e, string name) =>
        Optional(e, name) ?? throw new InvalidOperationException($"{name} is missing");

    private static string? Optional(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static List<string> Strings(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Array
            ? v.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!).ToList()
            : [];

    private static Uri? Resolve(string entry, string? homeUrl)
    {
        if (Uri.TryCreate(entry, UriKind.Absolute, out var absolute) && (absolute.Scheme == Uri.UriSchemeHttp || absolute.Scheme == Uri.UriSchemeHttps))
        {
            return absolute;
        }
        return homeUrl != null && Uri.TryCreate(homeUrl.TrimEnd('/') + "/" + entry.TrimStart('/'), UriKind.Absolute, out var resolved)
            ? resolved
            : null;
    }

    private static bool Accepted(Uri uri) =>
        uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback);

    private static string DeploymentOf(string clientId)
    {
        var last = clientId.LastIndexOf(':');
        return last > 0 ? clientId[..last] : clientId;
    }

    private static async Task DelayAsync(ProviderState state)
    {
        var delay = state.ManagementDelayMilliseconds;
        if (delay > 0)
        {
            await Task.Delay(delay);
        }
    }

    [GeneratedRegex("^[a-z0-9._-]{1,15}(:[a-z0-9._-]{1,60})?$")]
    private static partial Regex DeploymentIdPattern();
}
