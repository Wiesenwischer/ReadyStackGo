using ReadyStackGo.Application.Services.Oidc;

namespace ReadyStackGo.Application.Services.IdentityProviders;

/// <summary>
/// A way to obtain client credentials at an identity provider ("manual" entry, "pairing",
/// registration with entered credentials). Templates name the kind; new kinds (another pairing
/// protocol, RFC 7591) plug in here without changing the setup flow or the templates.
/// </summary>
public interface IClientRegistrationMethod
{
    /// <summary>The kind as written in template.json, e.g. "manual" or "pairing".</summary>
    string Kind { get; }

    /// <summary>What the setup flow shows for this kind.</summary>
    RegistrationInteraction Interaction { get; }

    /// <summary>
    /// ReadyStackGo obtains client ID and secret itself (pairing, credentials): such a provider
    /// offers "Reconnect", and an <c>invalid_client</c> means "Reconnect needed".
    /// </summary>
    bool ObtainsCredentials { get; }

    /// <summary>
    /// The inputs and texts of a kind with <see cref="RegistrationInteraction.Credentials"/>, with a
    /// suggestion derived from <paramref name="baseUrl"/> where the kind has one; null for other kinds.
    /// </summary>
    RegistrationForm? DescribeForm(string? baseUrl);

    /// <summary>
    /// Starts the registration: either a browser round trip (form post or redirect) or a
    /// completed registration (server-only kinds, such as kinds with entered credentials).
    /// </summary>
    /// <exception cref="ClientRegistrationException">The provider is not reachable or rejected the request.</exception>
    Task<RegistrationStart> StartAsync(RegistrationContext context, CancellationToken cancellationToken);

    /// <summary>Redeems the code the browser brought back and returns the credentials.</summary>
    /// <exception cref="ClientRegistrationException">The code was rejected or the provider is not reachable.</exception>
    Task<RegisteredClient> CompleteAsync(RegistrationContext context, string code, CancellationToken cancellationToken);
}

public enum RegistrationInteraction
{
    /// <summary>The user copies the redirect URI and enters client ID and secret ("Register").</summary>
    ManualEntry,

    /// <summary>A "Connect with &lt;provider&gt;" button starts the registration ("Connect").</summary>
    Connect,

    /// <summary>
    /// The user enters what the kind asks for (for example an account), and ReadyStackGo registers
    /// itself from the server ("Register" with the kind's inputs).
    /// </summary>
    Credentials
}

/// <summary>An input a kind with <see cref="RegistrationInteraction.Credentials"/> asks for.</summary>
/// <param name="Id">Key of the value in <see cref="RegistrationInputValues"/>.</param>
/// <param name="Secret">Shown as a password field; never kept after the registration.</param>
/// <param name="Suggestion">Value the field starts with, if the kind suggests one.</param>
/// <param name="NamesRegistration">
/// The value names the registration at the provider. It is stored with the provider and fixed on
/// "Reconnect", so the same registration is renewed.
/// </param>
public sealed record RegistrationInput(
    string Id,
    string Label,
    string? Hint,
    bool Secret,
    bool Required,
    string? Suggestion = null,
    bool NamesRegistration = false);

/// <summary>
/// The kind-specific texts of the "Register" step. <see cref="WhatHappens"/> may contain the
/// placeholder <c>{redirectUri}</c>, which the server fills.
/// </summary>
public sealed record RegistrationTexts(
    string Intro,
    string ReconnectIntro,
    IReadOnlyList<string> WhatHappens,
    string NotStored,
    string WrongAccount,
    string NoAccount,
    string HaveAccount);

/// <summary>Inputs and texts of a kind with <see cref="RegistrationInteraction.Credentials"/>.</summary>
public sealed record RegistrationForm(IReadOnlyList<RegistrationInput> Inputs, RegistrationTexts Texts)
{
    /// <summary>The input that names the registration at the provider, if the kind has one.</summary>
    public RegistrationInput? NamingInput => Inputs.FirstOrDefault(i => i.NamesRegistration);
}

/// <summary>
/// Values entered for a registration with credentials. They live only for the call: never in a
/// session, a file, a response, a log, an exception text or an address. Not a record on purpose:
/// <see cref="ToString"/> names the count only, so a logged context shows no value.
/// </summary>
public sealed class RegistrationInputValues
{
    public const int MaxCount = 16;
    public const int MaxLength = 1024;

    private readonly Dictionary<string, string> _values;

    public RegistrationInputValues(IEnumerable<KeyValuePair<string, string>> values)
    {
        _values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, value) in values)
        {
            if (key != null)
            {
                _values[key] = value ?? string.Empty;
            }
        }
    }

    public int Count => _values.Count;

    public IReadOnlyCollection<string> Ids => _values.Keys;

    /// <summary>The value of an input, or null if it was not entered.</summary>
    public string? Get(string id) => _values.TryGetValue(id, out var value) ? value : null;

    /// <summary>A copy with <paramref name="id"/> set to <paramref name="value"/>.</summary>
    public RegistrationInputValues With(string id, string value)
    {
        var copy = new Dictionary<string, string>(_values, StringComparer.Ordinal) { [id] = value };
        return new RegistrationInputValues(copy);
    }

    /// <summary>True if any input value occurs in <paramref name="text"/> (ordinal, ignoring case).</summary>
    public bool OccursIn(string? text) =>
        !string.IsNullOrEmpty(text) &&
        _values.Values.Any(v => v.Length >= 3 && text.Contains(v, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Checks the values against the form before anything is sent to a provider: only known
    /// inputs, at most <see cref="MaxCount"/> values of <see cref="MaxLength"/> characters each,
    /// and every required input filled.
    /// </summary>
    /// <exception cref="ClientRegistrationException">
    /// <c>inputs_invalid</c> (unknown input, too many or too long values) or <c>input_missing</c>.
    /// </exception>
    public void Validate(RegistrationForm form)
    {
        if (Count > MaxCount)
        {
            throw new ClientRegistrationException(ClientRegistrationErrors.InputsInvalid, "Too many registration inputs.",
                title: "The registration inputs are not valid");
        }

        var known = form.Inputs.Select(i => i.Id).ToHashSet(StringComparer.Ordinal);
        var unknown = _values.Keys.Where(k => !known.Contains(k)).ToList();
        if (unknown.Count > 0)
        {
            throw new ClientRegistrationException(ClientRegistrationErrors.InputsInvalid, "The registration received an unknown input.",
                title: "The registration inputs are not valid");
        }

        var tooLong = form.Inputs.Where(i => (Get(i.Id)?.Length ?? 0) > MaxLength).ToList();
        if (tooLong.Count > 0)
        {
            throw new ClientRegistrationException(ClientRegistrationErrors.InputsInvalid, "A registration input is too long.",
                title: "The registration inputs are not valid",
                inputMessages: tooLong.ToDictionary(i => i.Id, _ => $"Use at most {MaxLength} characters."));
        }

        var missing = form.Inputs.Where(i => i.Required && string.IsNullOrWhiteSpace(Get(i.Id))).ToList();
        if (missing.Count > 0)
        {
            throw new ClientRegistrationException(ClientRegistrationErrors.InputMissing, "Fill in every field of the registration.",
                title: "Some fields are empty",
                inputMessages: missing.ToDictionary(i => i.Id, i => $"Enter the {i.Label.ToLowerInvariant()}."));
        }
    }

    public override string ToString() => $"{Count} registration input(s)";
}

/// <summary>Everything a registration needs to know about the provider and this installation.</summary>
/// <param name="Inputs">Values entered for a kind with <see cref="RegistrationInteraction.Credentials"/>.</param>
/// <param name="ClientIdsRegisteredInSession">
/// Client IDs this setup run registered already: a registration under one of them is this
/// installation's own even if its redirect URI changed in between.
/// </param>
public sealed record RegistrationContext(
    string Authority,
    string ProviderName,
    string InstallationName,
    string BaseUrl,
    string RedirectUri,
    string ReturnUri,
    string State,
    RegistrationInputValues? Inputs = null,
    IReadOnlyCollection<string>? ClientIdsRegisteredInSession = null);

public enum RegistrationStartKind
{
    /// <summary>The browser posts <see cref="RegistrationStart.Fields"/> to <see cref="RegistrationStart.Url"/>.</summary>
    FormPost,

    /// <summary>The browser navigates to <see cref="RegistrationStart.Url"/>.</summary>
    Redirect,

    /// <summary>No browser round trip; <see cref="RegistrationStart.Client"/> holds the result.</summary>
    Completed
}

public sealed record RegistrationStart(
    RegistrationStartKind Kind,
    string? Url,
    IReadOnlyDictionary<string, string>? Fields,
    RegisteredClient? Client)
{
    public static RegistrationStart FormPost(string url, IReadOnlyDictionary<string, string> fields) =>
        new(RegistrationStartKind.FormPost, url, fields, null);

    public static RegistrationStart Completed(RegisteredClient client) =>
        new(RegistrationStartKind.Completed, null, null, client);
}

/// <summary>Credentials obtained through a registration.</summary>
/// <param name="RegistrationName">The name of the registration at the provider, if the kind has one.</param>
public sealed record RegisteredClient(
    string ClientId,
    string ClientSecret,
    string? Issuer,
    DateTime RegisteredAt,
    string? ConfirmedBy,
    string? RegistrationName = null);

/// <summary>Machine-readable reasons of a registration with credentials.</summary>
public static class ClientRegistrationErrors
{
    public const string CredentialsRejected = "credentials_rejected";
    public const string NotPermitted = "not_permitted";
    public const string Unreachable = "unreachable";
    public const string RegistrationNameTaken = "registration_name_taken";
    public const string RedirectUriRejected = "redirect_uri_rejected";
    public const string RegistrationFailed = "registration_failed";
    public const string InputsInvalid = "inputs_invalid";
    public const string InputMissing = "input_missing";
}

/// <summary>A registration failed for a reason the setup flow explains to the user.</summary>
public class ClientRegistrationException : Exception
{
    public ClientRegistrationException(string code, string message, Exception? inner = null)
        : base(message, inner)
    {
        Code = code;
        InputMessages = new Dictionary<string, string>(StringComparer.Ordinal);
    }

    public ClientRegistrationException(
        string code,
        string message,
        string? title,
        IReadOnlyDictionary<string, string>? inputMessages = null,
        Exception? inner = null)
        : base(message, inner)
    {
        Code = code;
        Title = title;
        InputMessages = inputMessages ?? new Dictionary<string, string>(StringComparer.Ordinal);
    }

    /// <summary>
    /// Machine-readable reason: "unreachable", "not_supported", "invalid_grant",
    /// "invalid_request", "rate_limited", "rejected", and the reasons in
    /// <see cref="ClientRegistrationErrors"/>.
    /// </summary>
    public string Code { get; }

    /// <summary>Title of the message, from the kind (vendor-specific); null for older kinds.</summary>
    public string? Title { get; }

    /// <summary>Texts for single inputs (input id → text), shown at the field.</summary>
    public IReadOnlyDictionary<string, string> InputMessages { get; }
}

/// <summary>Lookups over the registered kinds.</summary>
public static class ClientRegistrationMethods
{
    /// <summary>The kind with this name, compared without case like <see cref="OidcProviderSettings.IsPaired"/>.</summary>
    public static IClientRegistrationMethod? Find(IEnumerable<IClientRegistrationMethod> methods, string? kind) =>
        string.IsNullOrEmpty(kind)
            ? null
            : methods.FirstOrDefault(m => string.Equals(m.Kind, kind, StringComparison.OrdinalIgnoreCase));

    /// <summary>True if ReadyStackGo obtains the credentials of this kind itself; false for unknown kinds.</summary>
    public static bool ObtainsCredentials(IEnumerable<IClientRegistrationMethod> methods, string? kind) =>
        Find(methods, kind)?.ObtainsCredentials ?? false;
}
