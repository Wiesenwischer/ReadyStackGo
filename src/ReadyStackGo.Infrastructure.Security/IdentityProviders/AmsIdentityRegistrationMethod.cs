using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using ReadyStackGo.Application.Services.IdentityProviders;
using ReadyStackGo.Application.Services.Oidc;

namespace ReadyStackGo.Infrastructure.Security.IdentityProviders;

/// <summary>
/// Registration kind "ams-identity": the user enters an ams.identity account that may manage
/// deployments (right <c>ManageDeployments</c>) once, and ReadyStackGo registers this
/// installation as the deployment <c>rsgo:&lt;name&gt;</c> with the confidential client
/// <c>rsgo:&lt;name&gt;:web</c>. An existing deployment under the name is renewed only if it is this
/// installation's own (its client carries this provider's redirect URI, or it was registered in
/// the same setup run); a foreign one is never touched. Account name and password are used for
/// this call only.
/// </summary>
public partial class AmsIdentityRegistrationMethod : IClientRegistrationMethod
{
    public const string UsernameInput = "username";
    public const string PasswordInput = "password";
    public const string RegistrationNameInput = "registrationName";

    /// <summary>Longest name ams.identity allows as the second part of a deployment ID.</summary>
    public const int MaxNameLength = 60;

    private readonly AmsIdentityManagementClient _management;
    private readonly ILogger<AmsIdentityRegistrationMethod> _logger;

    public AmsIdentityRegistrationMethod(AmsIdentityManagementClient management, ILogger<AmsIdentityRegistrationMethod> logger)
    {
        _management = management;
        _logger = logger;
    }

    public string Kind => RegistrationKinds.AmsIdentity;

    public RegistrationInteraction Interaction => RegistrationInteraction.Credentials;

    public bool ObtainsCredentials => true;

    public RegistrationForm? DescribeForm(string? baseUrl) => new(
        [
            new RegistrationInput(UsernameInput, "Account name", "An ams.identity account that may manage deployments.", Secret: false, Required: true),
            new RegistrationInput(PasswordInput, "Password", "Used once for this registration, never stored.", Secret: true, Required: true),
            new RegistrationInput(RegistrationNameInput, "Registration name", "How this installation is named at ams.identity.",
                Secret: false, Required: true, Suggestion: SuggestName(baseUrl), NamesRegistration: true)
        ],
        new RegistrationTexts(
            Intro: "Enter an ams.identity account once. ReadyStackGo registers itself there and receives its client ID and secret, nothing to copy or type.",
            ReconnectIntro: "Enter an ams.identity account that may manage deployments. ReadyStackGo renews this installation's registration and replaces client ID and secret.",
            WhatHappens:
            [
                "ReadyStackGo signs in to ams.identity with this account and registers this installation as a client.",
                "The redirect URI {redirectUri} is registered with it. You enter nothing at the provider.",
                "ReadyStackGo receives its client ID and secret. Account name and password are used once and never stored."
            ],
            NotStored: "Account name and password were not stored.",
            WrongAccount: "Wrong name or account?",
            NoAccount: "No account for this?",
            HaveAccount: "Have an ams.identity account that may manage deployments?"));

    public async Task<RegistrationStart> StartAsync(RegistrationContext context, CancellationToken cancellationToken)
    {
        var inputs = context.Inputs ?? new RegistrationInputValues([]);
        inputs.Validate(DescribeForm(context.BaseUrl)!);

        var name = inputs.Get(RegistrationNameInput)!.Trim();
        if (!IsValidName(name))
        {
            throw new ClientRegistrationException(ClientRegistrationErrors.InputsInvalid, "The registration name is not valid.",
                "The registration name is not valid",
                new Dictionary<string, string>
                {
                    [RegistrationNameInput] = $"Use lower-case letters, digits, dots, dashes and underscores, up to {MaxNameLength} characters."
                });
        }

        var tenant = AmsIdentityManagementClient.TenantAddress(context.Authority)
            ?? throw new ClientRegistrationException(ClientRegistrationErrors.RegistrationFailed,
                "The provider address must end with /oidc, and its token endpoint must be at the same address. Check the provider address, or enter a client ID and secret instead.",
                "ams.identity did not register this installation");

        var deploymentId = AmsIdentityManagementClient.DeploymentId(name);
        var clientId = AmsIdentityManagementClient.ClientId(name);

        var tokenEndpoint = await _management.GetTokenEndpointAsync(context.Authority, cancellationToken);
        var accessToken = await _management.SignInAsync(context.Authority, tokenEndpoint,
            inputs.Get(UsernameInput)!.Trim(), inputs.Get(PasswordInput)!, cancellationToken);

        // The PUT replaces a whole deployment: never send it before knowing whose it is.
        var existing = await _management.GetDeploymentAsync(context.Authority, tenant, accessToken, deploymentId, cancellationToken);
        var renew = false;
        if (existing != null)
        {
            if (!IsOwn(existing, context, clientId))
            {
                throw new ClientRegistrationException(ClientRegistrationErrors.RegistrationNameTaken,
                    "Another installation is registered under this name at ams.identity, and ReadyStackGo does not overwrite it. Choose another registration name.",
                    $"The name {name} is already taken",
                    new Dictionary<string, string> { [RegistrationNameInput] = "Already registered by another installation." });
            }
            renew = true;
        }

        await _management.RegisterAsync(context.Authority, tenant, accessToken, deploymentId, context.BaseUrl, context.RedirectUri,
            forceNewSecrets: renew, inputs, cancellationToken);
        var secret = await _management.GetClientSecretAsync(context.Authority, tenant, accessToken, clientId, cancellationToken);

        _logger.LogInformation("Registered this installation at ams.identity as {DeploymentId} ({Mode})",
            deploymentId, renew ? "renewed" : "created");
        return RegistrationStart.Completed(new RegisteredClient(clientId, secret, null, DateTime.UtcNow, null, name));
    }

    public Task<RegisteredClient> CompleteAsync(RegistrationContext context, string code, CancellationToken cancellationToken) =>
        throw new ClientRegistrationException("not_supported", "A registration with credentials has no code to redeem.");

    /// <summary>True if <paramref name="name"/> is allowed as the second part of a deployment ID.</summary>
    public static bool IsValidName(string? name) => name != null && NamePattern().IsMatch(name);

    /// <summary>
    /// The suggested registration name: the host of the base URL in lower case, with "-&lt;port&gt;"
    /// for a port that is not the scheme's default, every other character outside the rule as "-",
    /// at most 60 characters. Null without a base URL.
    /// </summary>
    public static string? SuggestName(string? baseUrl)
    {
        if (string.IsNullOrWhiteSpace(baseUrl) || !Uri.TryCreate(baseUrl.Trim(), UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return null;
        }

        var host = uri.IdnHost.Trim('[', ']').ToLowerInvariant();
        var raw = uri.IsDefaultPort ? host : $"{host}-{uri.Port}";
        var name = new StringBuilder(raw.Length);
        foreach (var c in raw)
        {
            name.Append(c is >= 'a' and <= 'z' or >= '0' and <= '9' or '.' or '-' or '_' ? c : '-');
        }

        var result = name.ToString();
        if (result.Length > MaxNameLength)
        {
            result = result[..MaxNameLength];
        }
        return IsValidName(result) ? result : null;
    }

    /// <summary>
    /// "Own": the client of the deployment carries this provider's redirect URI exactly (a relative
    /// entry resolved against the service's home URL; wildcard entries never count), or the client
    /// was registered in the same setup run. The owner field does not count: another administrator
    /// may run "Reconnect".
    /// </summary>
    internal static bool IsOwn(AmsIdentityDeployment deployment, RegistrationContext context, string clientId)
    {
        if (context.ClientIdsRegisteredInSession?.Contains(clientId, StringComparer.Ordinal) == true)
        {
            return true;
        }

        var service = deployment.Services.FirstOrDefault(s => string.Equals(s.Id, AmsIdentityManagementClient.ServiceId, StringComparison.Ordinal));
        if (service == null)
        {
            return false;
        }

        foreach (var entry in service.BrowserFlowLoginRedirectUris)
        {
            if (string.IsNullOrEmpty(entry) || entry.EndsWith('*'))
            {
                continue;
            }
            var absolute = Uri.TryCreate(entry, UriKind.Absolute, out var direct) && (direct.Scheme == Uri.UriSchemeHttp || direct.Scheme == Uri.UriSchemeHttps)
                ? entry
                : service.HomeUrl != null && Uri.TryCreate(service.HomeUrl.TrimEnd('/') + "/", UriKind.Absolute, out _)
                    ? service.HomeUrl.TrimEnd('/') + "/" + entry.TrimStart('/')
                    : null;
            if (absolute != null && string.Equals(absolute, context.RedirectUri, StringComparison.Ordinal))
            {
                return true;
            }
        }
        return false;
    }

    [GeneratedRegex("^[a-z0-9._-]{1,60}$", RegexOptions.CultureInvariant)]
    private static partial Regex NamePattern();
}
