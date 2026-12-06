using FastEndpoints;
using Microsoft.AspNetCore.Http;
using ReadyStackGo.Application.Services.IdentityProviders;
using ReadyStackGo.Application.Services.Oidc;

namespace ReadyStackGo.API.Endpoints.Sso;

public class IdentityProviderTemplateDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string SetupDescription { get; set; } = string.Empty;
    public string? IconUrl { get; set; }
    public bool HasFixedAuthority { get; set; }
    public string? AuthorityUrl { get; set; }
    public string? AuthorityHint { get; set; }
    public string? AuthorityExample { get; set; }
    public string RegistrationKind { get; set; } = string.Empty;

    /// <summary>"manualEntry", "connect" or "credentials".</summary>
    public string Interaction { get; set; } = string.Empty;
    public bool RequireHttps { get; set; }
    public string? HelpUrl { get; set; }

    /// <summary>Suggested provider name (part of the redirect URI).</summary>
    public string ProviderName { get; set; } = string.Empty;

    /// <summary>Inputs and texts of a kind with entered credentials; null for other kinds.</summary>
    public RegistrationFormDto? RegistrationForm { get; set; }

    public static IdentityProviderTemplateDto From(IdentityProviderTemplate t, IEnumerable<IClientRegistrationMethod> methods, string? baseUrl = null) => new()
    {
        Id = t.Id,
        Name = t.Name,
        Description = t.Description,
        SetupDescription = t.SetupDescription,
        IconUrl = t.HasIcon ? $"/api/identity-provider-templates/{t.Id}/icon" : null,
        HasFixedAuthority = t.HasFixedAuthority,
        AuthorityUrl = t.AuthorityUrl,
        AuthorityHint = t.AuthorityInput?.Hint,
        AuthorityExample = t.AuthorityInput?.Example,
        RegistrationKind = t.RegistrationKind,
        Interaction = InteractionName(methods.FirstOrDefault(m => m.Kind == t.RegistrationKind)?.Interaction),
        RequireHttps = t.RequireHttps,
        HelpUrl = t.HelpUrl,
        ProviderName = t.ProviderName,
        RegistrationForm = RegistrationFormDto.From(methods.FirstOrDefault(m => m.Kind == t.RegistrationKind)?.DescribeForm(baseUrl))
    };

    public static string InteractionName(RegistrationInteraction? interaction) => interaction switch
    {
        RegistrationInteraction.Connect => "connect",
        RegistrationInteraction.Credentials => "credentials",
        _ => "manualEntry"
    };
}

public class RegistrationInputDto
{
    public string Id { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string? Hint { get; set; }
    public bool Secret { get; set; }
    public bool Required { get; set; }
    public string? Suggestion { get; set; }
    public bool NamesRegistration { get; set; }
}

public class RegistrationTextsDto
{
    public string Intro { get; set; } = string.Empty;
    public string ReconnectIntro { get; set; } = string.Empty;
    public List<string> WhatHappens { get; set; } = new();
    public string NotStored { get; set; } = string.Empty;
    public string WrongAccount { get; set; } = string.Empty;
    public string NoAccount { get; set; } = string.Empty;
    public string HaveAccount { get; set; } = string.Empty;
}

public class RegistrationFormDto
{
    public List<RegistrationInputDto> Inputs { get; set; } = new();
    public RegistrationTextsDto Texts { get; set; } = new();

    public static RegistrationFormDto? From(RegistrationForm? form) => form == null
        ? null
        : new RegistrationFormDto
        {
            Inputs = form.Inputs.Select(i => new RegistrationInputDto
            {
                Id = i.Id,
                Label = i.Label,
                Hint = i.Hint,
                Secret = i.Secret,
                Required = i.Required,
                Suggestion = i.Suggestion,
                NamesRegistration = i.NamesRegistration
            }).ToList(),
            Texts = new RegistrationTextsDto
            {
                Intro = form.Texts.Intro,
                ReconnectIntro = form.Texts.ReconnectIntro,
                WhatHappens = form.Texts.WhatHappens.ToList(),
                NotStored = form.Texts.NotStored,
                WrongAccount = form.Texts.WrongAccount,
                NoAccount = form.Texts.NoAccount,
                HaveAccount = form.Texts.HaveAccount
            }
        };
}

public class CheckItemDto
{
    public string Id { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Detail { get; set; }
    public string? Code { get; set; }
}

public class CheckReportDto
{
    public List<CheckItemDto> Items { get; set; } = new();
    public string? Issuer { get; set; }
    public int ExecutedCount { get; set; }
    public int FailedCount { get; set; }
    public bool Passed { get; set; }

    /// <summary>False when the connection changed after the checks ran.</summary>
    public bool Current { get; set; } = true;

    public static CheckReportDto? From(OidcCheckReport? report, bool current = true) => report == null
        ? null
        : new CheckReportDto
        {
            Items = report.Items.Select(i => new CheckItemDto { Id = i.Id, Status = i.Status, Title = i.Title, Detail = i.Detail, Code = i.Code }).ToList(),
            Issuer = report.Issuer,
            ExecutedCount = report.ExecutedCount,
            FailedCount = report.FailedCount,
            Passed = report.Passed,
            Current = current
        };
}

public class TestSignInDto
{
    public bool Passed { get; set; }
    public bool Current { get; set; }
    public DateTime At { get; set; }
    public string? SignedInAs { get; set; }
    public List<TestSignInClaim> Claims { get; set; } = new();

    /// <summary>Where email, its verified flag, username and display name came from ("idToken" or "userInfo").</summary>
    public OidcClaimSources? Sources { get; set; }

    public string? WarningTitle { get; set; }
    public string? WarningBody { get; set; }
    public string? Error { get; set; }
    public string? ErrorDetail { get; set; }
}

public class SetupSessionDto
{
    public string Id { get; set; } = string.Empty;
    public bool IsNew { get; set; }
    public string? ExistingProvider { get; set; }
    public IdentityProviderTemplateDto? Template { get; set; }
    public string TemplateId { get; set; } = string.Empty;
    public string RegistrationKind { get; set; } = string.Empty;
    public string Interaction { get; set; } = string.Empty;
    public bool RequireHttps { get; set; }
    public string? Authority { get; set; }
    public string Name { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Scopes { get; set; } = string.Empty;
    public string? BaseUrl { get; set; }

    /// <summary>True if the base URL of the installation was set before this session.</summary>
    public bool BaseUrlConfigured { get; set; }
    public string? RedirectUri { get; set; }
    public string? ClientId { get; set; }
    public bool HasClientSecret { get; set; }
    public DateTime? PairedAt { get; set; }
    public string? PairedBy { get; set; }

    /// <summary>Name of the registration at the provider (registration with credentials).</summary>
    public string? RegisteredAs { get; set; }

    /// <summary>Client ID and secret were entered by hand for a kind with credentials.</summary>
    public bool ManualFallback { get; set; }

    /// <summary>Inputs and texts of a kind with entered credentials; null for other kinds.</summary>
    public RegistrationFormDto? RegistrationForm { get; set; }

    /// <summary>Credentials were obtained by a registration in this session.</summary>
    public bool RegisteredInSession { get; set; }

    /// <summary>
    /// A Reconnect took the new credentials over right away: after a pairing whose client check
    /// passed, or after a registration with entered credentials (E7).
    /// </summary>
    public bool AdoptedAfterPairing { get; set; }

    /// <summary>The session holds a connection the existing provider has not taken over (it waits for a test sign-in).</summary>
    public bool ConnectionPending { get; set; }

    /// <summary>The provider's connection was changed elsewhere since the session started; saving it answers 409.</summary>
    public bool ProviderChangedElsewhere { get; set; }
    public string? RegistrationError { get; set; }
    public string? RegistrationErrorDescription { get; set; }
    public bool RegistrationPending { get; set; }
    public CheckReportDto? Discovery { get; set; }
    public CheckReportDto? Checks { get; set; }
    public TestSignInDto? TestSignIn { get; set; }
    public bool TrustUnverifiedEmail { get; set; }

    /// <summary>Checks passed and test sign-in passed for the current connection.</summary>
    public bool CanEnable { get; set; }
}

public class RegistrationStartDto
{
    /// <summary>"formPost", "redirect" or "completed".</summary>
    public string Kind { get; set; } = string.Empty;
    public string? Url { get; set; }
    public Dictionary<string, string>? Fields { get; set; }

    public static RegistrationStartDto From(RegistrationStart start) => new()
    {
        Kind = start.Kind switch
        {
            RegistrationStartKind.FormPost => "formPost",
            RegistrationStartKind.Redirect => "redirect",
            _ => "completed"
        },
        Url = start.Url,
        Fields = start.Fields?.ToDictionary(kv => kv.Key, kv => kv.Value)
    };
}

public class SsoErrorDto
{
    public string Code { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;

    /// <summary>The underlying cause on its own, when the error has one (e.g. why a provider is unreachable).</summary>
    public string? Reason { get; set; }

    /// <summary>Title of the message, when the error has its own (registration with credentials).</summary>
    public string? Title { get; set; }

    /// <summary>
    /// Texts for single fields (field id → text). Not "errors": the web client reads that as
    /// FastEndpoints validation errors.
    /// </summary>
    public Dictionary<string, string>? InputErrors { get; set; }
}

internal static class SsoResponses
{
    public static Task SendErrorAsync(HttpContext http, SsoSetupException ex, CancellationToken ct) =>
        http.Response.SendAsync(new SsoErrorDto
        {
            Code = ex.Code,
            Message = ex.Message,
            Reason = ex.Reason,
            Title = ex.Title,
            InputErrors = ex.InputErrors?.ToDictionary(e => e.Key, e => e.Value)
        }, ex.StatusCode, cancellation: ct);

    public static Task SendErrorAsync(HttpContext http, string code, string message, int status, CancellationToken ct) =>
        http.Response.SendAsync(new SsoErrorDto { Code = code, Message = message }, status, cancellation: ct);
}
