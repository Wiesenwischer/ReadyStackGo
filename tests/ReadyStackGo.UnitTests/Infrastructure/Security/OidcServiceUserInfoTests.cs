using System.Net;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using ReadyStackGo.Application.Services.Oidc;
using ReadyStackGo.Infrastructure.Security.Authentication;
using ReadyStackGo.UnitTests.TestSupport;

namespace ReadyStackGo.UnitTests.Infrastructure.Security;

/// <summary>
/// Code exchange for providers that deliver identity claims at the UserInfo endpoint
/// (<see cref="OidcProviderSettings.ClaimsFromUserInfo"/>): when it is called, how the claims of
/// id token and UserInfo are merged, and every way the UserInfo call can fail.
/// </summary>
public class OidcServiceUserInfoTests : IDisposable
{
    private const string RedirectUri = "https://rsgo.example.com/api/auth/oidc/test/callback";

    private readonly FakeOidcProvider _idp = new();
    private readonly OidcService _sut;

    public OidcServiceUserInfoTests()
    {
        _sut = new OidcService(_idp.Factory, NullLogger<OidcService>.Instance);
    }

    public void Dispose() => _idp.Dispose();

    private Task<OidcExchangeResult> Exchange(OidcProviderSettings? provider = null, string nonce = "nonce-1") =>
        _sut.ExchangeCodeAsync(provider ?? FakeOidcProvider.Settings(claimsFromUserInfo: true), "code-1", RedirectUri, "verifier-1", nonce);

    /// <summary>A provider whose id token carries only the subject; the claims are at UserInfo.</summary>
    private void PublishThinProvider(object? userInfo = null, IDictionary<string, object?>? idTokenClaims = null)
    {
        _idp.PublishDiscovery(parEndpoint: false, userInfoEndpoint: true);
        _idp.PublishToken(_idp.CreateIdToken(idTokenClaims));
        _idp.PublishUserInfo(userInfo ?? new
        {
            sub = "subject-1",
            email = "alice@example.com",
            email_verified = true,
            preferred_username = "alice",
            name = "Alice Example"
        });
    }

    private IEnumerable<RecordedRequest> UserInfoRequests => _idp.Handler.RequestsTo(FakeOidcProvider.UserInfoEndpoint);

    #region When UserInfo is called

    [Fact]
    public async Task ExchangeCode_ClaimsFromUserInfo_CompletesAThinIdToken()
    {
        PublishThinProvider();

        var result = await Exchange();

        result.Succeeded.Should().BeTrue(result.ErrorDescription);
        result.UserInfo.Should().Be(new OidcUserInfo("subject-1", "alice@example.com", true, "alice", "Alice Example"));
    }

    [Fact]
    public async Task ExchangeCode_ClaimsFromUserInfo_SendsTheAccessTokenAsBearer_OnceWithGet_ThroughTheNamedClient()
    {
        PublishThinProvider();

        await Exchange();

        var request = UserInfoRequests.Should().ContainSingle().Subject;
        request.Method.Should().Be(HttpMethod.Get);
        request.Authorization.Should().Be($"Bearer {FakeOidcProvider.AccessToken}");
        request.Uri.Query.Should().BeEmpty("the access token never travels in the address");
        _idp.Factory.RequestedNames.Should().OnlyContain(n => n == IOidcService.HttpClientName);
    }

    [Fact]
    public async Task ExchangeCode_WithoutClaimsFromUserInfo_NeverCallsUserInfo_AndKeepsTheIdTokenClaims()
    {
        PublishThinProvider();

        var result = await Exchange(FakeOidcProvider.Settings(claimsFromUserInfo: false));

        result.Succeeded.Should().BeTrue(result.ErrorDescription);
        result.UserInfo.Should().Be(new OidcUserInfo("subject-1", null, false));
        UserInfoRequests.Should().BeEmpty();
    }

    [Fact]
    public async Task ExchangeCode_InvalidIdToken_FailsBeforeUserInfoIsCalled()
    {
        PublishThinProvider();

        var result = await Exchange(nonce: "another-nonce");

        result.Error.Should().Be(OidcErrorCodes.InvalidToken);
        result.ClaimSources.Should().BeNull();
        UserInfoRequests.Should().BeEmpty("claims of an unvalidated sign-in are never fetched");
    }

    private static readonly Dictionary<string, object?> CompleteIdTokenClaims = new()
    {
        ["email"] = "alice@example.com",
        ["email_verified"] = true,
        ["preferred_username"] = "alice",
        ["name"] = "Alice Example"
    };

    [Fact]
    public async Task ExchangeCode_IdTokenCarriesEveryClaim_DoesNotCallUserInfo_EvenIfItWouldFail()
    {
        // A provider that puts the claims into the id token works with the same template, and
        // does not depend on its UserInfo endpoint for a sign-in.
        _idp.PublishDiscovery(parEndpoint: false, userInfoEndpoint: true);
        _idp.PublishToken(_idp.CreateIdToken(CompleteIdTokenClaims));
        _idp.PublishUserInfo(new { error = "invalid_token" }, HttpStatusCode.Unauthorized);

        var result = await Exchange();

        result.Succeeded.Should().BeTrue(result.ErrorDescription);
        result.UserInfo.Should().Be(new OidcUserInfo("subject-1", "alice@example.com", true, "alice", "Alice Example"));
        UserInfoRequests.Should().BeEmpty("UserInfo could add nothing");
    }

    [Fact]
    public async Task ExchangeCode_IdTokenCarriesEveryClaim_WorksWithoutAccessTokenAndWithoutUserInfoEndpoint()
    {
        _idp.PublishDiscovery(parEndpoint: false, userInfoEndpoint: false);
        _idp.PublishToken(_idp.CreateIdToken(CompleteIdTokenClaims), accessToken: null);

        var result = await Exchange();

        result.Succeeded.Should().BeTrue(result.ErrorDescription);
        result.UserInfo!.Email.Should().Be("alice@example.com");
    }

    [Theory]
    [InlineData("email")]
    [InlineData("email_verified")]
    [InlineData("preferred_username")]
    [InlineData("name")]
    public async Task ExchangeCode_IdTokenLacksOneClaim_AsksUserInfoForIt(string missing)
    {
        var idTokenClaims = new Dictionary<string, object?>(CompleteIdTokenClaims) { [missing] = null };
        PublishThinProvider(idTokenClaims: idTokenClaims);

        var result = await Exchange();

        result.Succeeded.Should().BeTrue(result.ErrorDescription);
        result.UserInfo.Should().Be(new OidcUserInfo("subject-1", "alice@example.com", true, "alice", "Alice Example"));
        UserInfoRequests.Should().ContainSingle();
    }

    #endregion

    #region Where the claims came from

    [Fact]
    public async Task ExchangeCode_ThinIdToken_ReportsUserInfoAsTheSourceOfEveryClaim()
    {
        PublishThinProvider();

        var result = await Exchange();

        result.ClaimSources.Should().Be(new OidcClaimSources(
            OidcClaimSource.UserInfo, OidcClaimSource.UserInfo, OidcClaimSource.UserInfo, OidcClaimSource.UserInfo));
    }

    [Fact]
    public async Task ExchangeCode_CompleteIdToken_ReportsTheIdTokenAsTheSourceOfEveryClaim()
    {
        PublishThinProvider(idTokenClaims: CompleteIdTokenClaims);

        var result = await Exchange();

        result.ClaimSources.Should().Be(new OidcClaimSources(
            OidcClaimSource.IdToken, OidcClaimSource.IdToken, OidcClaimSource.IdToken, OidcClaimSource.IdToken));
    }

    [Fact]
    public async Task ExchangeCode_ClaimsFromBothSources_ReportsTheSourceOfEachClaim()
    {
        // The id token names the address, UserInfo confirms it and adds the display name.
        PublishThinProvider(
            userInfo: new { sub = "subject-1", email = "alice@example.com", email_verified = true, name = "Alice Example" },
            idTokenClaims: new Dictionary<string, object?> { ["email"] = "alice@example.com" });

        var result = await Exchange();

        result.UserInfo.Should().Be(new OidcUserInfo("subject-1", "alice@example.com", true, null, "Alice Example"));
        result.ClaimSources.Should().Be(new OidcClaimSources(
            Email: OidcClaimSource.IdToken, EmailVerified: OidcClaimSource.UserInfo, Username: null, DisplayName: OidcClaimSource.UserInfo));
    }

    [Fact]
    public async Task ExchangeCode_WithoutClaimsFromUserInfo_ReportsTheIdTokenForWhatArrived_AndNothingForTheRest()
    {
        PublishThinProvider(idTokenClaims: new Dictionary<string, object?> { ["email"] = "alice@example.com", ["email_verified"] = false });

        var result = await Exchange(FakeOidcProvider.Settings(claimsFromUserInfo: false));

        result.ClaimSources.Should().Be(new OidcClaimSources(OidcClaimSource.IdToken, OidcClaimSource.IdToken, null, null));
    }

    #endregion

    #region Merging id token and UserInfo

    [Fact]
    public async Task ExchangeCode_ClaimInBothSources_TheIdTokenWins()
    {
        // The id token lacks the display name, so UserInfo is asked; what the id token has stays.
        PublishThinProvider(
            userInfo: new { sub = "subject-1", email = "userinfo@example.com", email_verified = false, preferred_username = "from_userinfo", name = "From UserInfo" },
            idTokenClaims: new Dictionary<string, object?>
            {
                ["email"] = "idtoken@example.com",
                ["email_verified"] = true,
                ["preferred_username"] = "from_id_token"
            });

        var result = await Exchange();

        UserInfoRequests.Should().ContainSingle();
        result.UserInfo.Should().Be(new OidcUserInfo("subject-1", "idtoken@example.com", true, "from_id_token", "From UserInfo"));
    }

    [Fact]
    public async Task ExchangeCode_EachClaimIsFilledOnItsOwn()
    {
        PublishThinProvider(
            userInfo: new { sub = "subject-1", email = "alice@example.com", email_verified = true, preferred_username = "alice", name = "From UserInfo" },
            idTokenClaims: new Dictionary<string, object?> { ["name"] = "From Id Token" });

        var result = await Exchange();

        result.UserInfo.Should().Be(new OidcUserInfo("subject-1", "alice@example.com", true, "alice", "From Id Token"));
    }

    public static TheoryData<string, string?, object?, string?, object?, string?, bool> EmailPairs => new()
    {
        // name, id token email, id token email_verified, UserInfo email, UserInfo email_verified → email, verified
        { "email only at UserInfo", null, null, "a@example.com", true, "a@example.com", true },
        { "email only at UserInfo, not verified", null, null, "a@example.com", false, "a@example.com", false },
        { "email only at UserInfo, no flag anywhere", null, null, "a@example.com", null, "a@example.com", false },
        { "id token flag does not confirm a UserInfo address", null, true, "a@example.com", false, "a@example.com", false },
        { "id token flag does not confirm a UserInfo address without flag", null, true, "a@example.com", null, "a@example.com", false },
        { "UserInfo confirms the same address", "a@example.com", null, "a@example.com", true, "a@example.com", true },
        { "UserInfo confirms the same address in another case", "A@Example.com", null, "a@example.com", true, "A@Example.com", true },
        { "UserInfo does not confirm another address", "a@example.com", null, "b@example.com", true, "a@example.com", false },
        { "UserInfo without address confirms nothing", "a@example.com", null, null, true, "a@example.com", false },
        { "id token says not verified, UserInfo cannot overrule", "a@example.com", false, "a@example.com", true, "a@example.com", false },
        { "id token says verified, UserInfo cannot overrule", "a@example.com", true, "a@example.com", false, "a@example.com", true },
        { "no email anywhere", null, null, null, true, null, true }
    };

    [Theory]
    [MemberData(nameof(EmailPairs))]
    public async Task ExchangeCode_EmailAndVerifiedFlag_ComeFromTheSameSource(
        string because, string? idEmail, object? idVerified, string? userInfoEmail, object? userInfoVerified, string? expectedEmail, bool expectedVerified)
    {
        var userInfo = new Dictionary<string, object?> { ["sub"] = "subject-1" };
        if (userInfoEmail != null) userInfo["email"] = userInfoEmail;
        if (userInfoVerified != null) userInfo["email_verified"] = userInfoVerified;
        PublishThinProvider(userInfo, new Dictionary<string, object?> { ["email"] = idEmail, ["email_verified"] = idVerified });

        var result = await Exchange();

        result.Succeeded.Should().BeTrue(result.ErrorDescription);
        result.UserInfo!.Email.Should().Be(expectedEmail, because);
        if (expectedEmail != null)
        {
            result.UserInfo.EmailVerified.Should().Be(expectedVerified, because);
        }
    }

    public static TheoryData<object?, bool> UserInfoEmailVerifiedValues => new()
    {
        { true, true },
        { "true", true },
        { "True", true },
        { false, false },
        { "false", false },
        { "yes", false },
        { 1, false },
        { null, false }
    };

    [Theory]
    [MemberData(nameof(UserInfoEmailVerifiedValues))]
    public async Task ExchangeCode_UserInfoEmailVerified_IsInterpreted(object? value, bool expected)
    {
        var userInfo = new Dictionary<string, object?> { ["sub"] = "subject-1", ["email"] = "alice@example.com" };
        if (value != null) userInfo["email_verified"] = value;
        PublishThinProvider(userInfo);

        var result = await Exchange();

        result.Succeeded.Should().BeTrue(result.ErrorDescription);
        result.UserInfo!.EmailVerified.Should().Be(expected);
    }

    [Fact]
    public async Task ExchangeCode_CustomClaimNames_AreReadFromUserInfo()
    {
        PublishThinProvider(new { sub = "subject-1", mail = "custom@example.com", email = "standard@example.com", login = "custom_login", nickname = "Nick", name = "Full Name" });
        var claims = new OidcClaimNames { DisplayName = "nickname", Username = "login", Email = "mail" };

        var result = await Exchange(FakeOidcProvider.Settings(claims: claims, claimsFromUserInfo: true));

        result.UserInfo!.Email.Should().Be("custom@example.com");
        result.UserInfo.Username.Should().Be("custom_login");
        result.UserInfo.DisplayName.Should().Be("Nick");
    }

    [Fact]
    public async Task ExchangeCode_UserInfoClaimsEmptyOrNotText_AreNull()
    {
        PublishThinProvider(new Dictionary<string, object?>
        {
            ["sub"] = "subject-1",
            ["email"] = "",
            ["preferred_username"] = 42,
            ["name"] = new[] { "Alice", "Example" }
        });

        var result = await Exchange();

        result.Succeeded.Should().BeTrue(result.ErrorDescription);
        result.UserInfo.Should().Be(new OidcUserInfo("subject-1", null, false));
    }

    [Fact]
    public async Task ExchangeCode_UserInfoWithOnlyTheSubject_SucceedsWithoutClaims()
    {
        // The provider granted neither profile nor email: the caller reports the missing email.
        PublishThinProvider(new { sub = "subject-1" });

        var result = await Exchange();

        result.Succeeded.Should().BeTrue(result.ErrorDescription);
        result.UserInfo.Should().Be(new OidcUserInfo("subject-1", null, false));
    }

    #endregion

    #region Failures

    [Theory]
    [InlineData("subject-2")]
    [InlineData("SUBJECT-1")]
    [InlineData("")]
    public async Task ExchangeCode_UserInfoAboutAnotherSubject_FailsWithInvalidToken(string subject)
    {
        PublishThinProvider(new { sub = subject, email = "mallory@example.com", email_verified = true });

        var result = await Exchange();

        result.Succeeded.Should().BeFalse();
        result.Error.Should().Be(OidcErrorCodes.InvalidToken);
        result.ErrorDescription.Should().Contain("another subject");
    }

    [Fact]
    public async Task ExchangeCode_UserInfoWithoutSubject_FailsWithInvalidToken()
    {
        PublishThinProvider(new { email = "alice@example.com", email_verified = true });

        var result = await Exchange();

        result.Error.Should().Be(OidcErrorCodes.InvalidToken);
    }

    [Fact]
    public async Task ExchangeCode_UserInfoSubjectNotText_FailsWithInvalidToken()
    {
        PublishThinProvider(new Dictionary<string, object?> { ["sub"] = 1, ["email"] = "alice@example.com" });

        var result = await Exchange();

        result.Error.Should().Be(OidcErrorCodes.InvalidToken);
    }

    [Fact]
    public async Task ExchangeCode_ProviderOffersNoUserInfoEndpoint_FailsWithUserInfoNotSupported()
    {
        _idp.PublishDiscovery(parEndpoint: false, userInfoEndpoint: false);
        _idp.PublishToken(_idp.CreateIdToken());

        var result = await Exchange();

        result.Succeeded.Should().BeFalse();
        result.Error.Should().Be(OidcErrorCodes.UserInfoNotSupported);
    }

    [Theory]
    [InlineData("/userinfo")]
    [InlineData("javascript:alert(1)")]
    [InlineData("file:///etc/passwd")]
    public async Task ExchangeCode_UserInfoEndpointNotHttp_FailsWithUserInfoNotSupported_WithoutRequest(string endpoint)
    {
        _idp.PublishDiscovery(parEndpoint: false, userInfoEndpoint: true, userInfoEndpointUrl: endpoint);
        _idp.PublishToken(_idp.CreateIdToken());

        var result = await Exchange();

        result.Error.Should().Be(OidcErrorCodes.UserInfoNotSupported);
        _idp.Handler.Requests.Should().NotContain(r => r.Authorization != null);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task ExchangeCode_TokenResponseWithoutAccessToken_FailsWithInvalidToken_WithoutRequest(string? accessToken)
    {
        _idp.PublishDiscovery(parEndpoint: false, userInfoEndpoint: true);
        _idp.PublishToken(_idp.CreateIdToken(), accessToken);
        _idp.PublishUserInfo(new { sub = "subject-1", email = "alice@example.com" });

        var result = await Exchange();

        result.Error.Should().Be(OidcErrorCodes.InvalidToken);
        result.ErrorDescription.Should().Contain("access_token");
        UserInfoRequests.Should().BeEmpty();
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, OidcErrorCodes.Rejected)]
    [InlineData(HttpStatusCode.Forbidden, OidcErrorCodes.Rejected)]
    [InlineData(HttpStatusCode.NotFound, OidcErrorCodes.Rejected)]
    [InlineData(HttpStatusCode.InternalServerError, OidcErrorCodes.Unreachable)]
    [InlineData(HttpStatusCode.ServiceUnavailable, OidcErrorCodes.Unreachable)]
    public async Task ExchangeCode_UserInfoAnswersAnError_FailsWithItsCode(HttpStatusCode status, string expectedError)
    {
        _idp.PublishDiscovery(parEndpoint: false, userInfoEndpoint: true);
        _idp.PublishToken(_idp.CreateIdToken());
        _idp.PublishUserInfo(new { error = "invalid_token" }, status);

        var result = await Exchange();

        result.Succeeded.Should().BeFalse();
        result.Error.Should().Be(expectedError);
        result.ErrorDescription.Should().Contain(((int)status).ToString());
    }

    [Fact]
    public async Task ExchangeCode_UserInfoNetworkError_FailsWithUnreachableWithoutException()
    {
        _idp.PublishDiscovery(parEndpoint: false, userInfoEndpoint: true);
        _idp.PublishToken(_idp.CreateIdToken());
        _idp.Handler.MapThrow(FakeOidcProvider.UserInfoEndpoint, new HttpRequestException("connection refused"));

        var result = await Exchange();

        result.Error.Should().Be(OidcErrorCodes.Unreachable);
    }

    [Fact]
    public async Task ExchangeCode_UserInfoTimeout_FailsWithUnreachable()
    {
        _idp.PublishDiscovery(parEndpoint: false, userInfoEndpoint: true);
        _idp.PublishToken(_idp.CreateIdToken());
        _idp.Handler.MapThrow(FakeOidcProvider.UserInfoEndpoint, new TaskCanceledException("timeout"));

        var result = await Exchange();

        result.Error.Should().Be(OidcErrorCodes.Unreachable);
    }

    [Theory]
    [InlineData("<html>sign in</html>")]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("\"text\"")]
    [InlineData("null")]
    // A signed UserInfo response (application/jwt) is not supported.
    [InlineData("eyJhbGciOiJSUzI1NiJ9.eyJzdWIiOiJzdWJqZWN0LTEifQ.c2ln")]
    public async Task ExchangeCode_UserInfoNotAJsonObject_FailsWithInvalidToken(string body)
    {
        _idp.PublishDiscovery(parEndpoint: false, userInfoEndpoint: true);
        _idp.PublishToken(_idp.CreateIdToken());
        _idp.Handler.Map(FakeOidcProvider.UserInfoEndpoint, _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });

        var result = await Exchange();

        result.Succeeded.Should().BeFalse();
        result.Error.Should().Be(OidcErrorCodes.InvalidToken);
    }

    [Fact]
    public async Task ExchangeCode_UserInfoFailsWhileClaimsAreMissing_NeverReturnsTheIdTokenClaimsAlone()
    {
        // The id token lacks username and display name: a failing UserInfo call ends the sign-in
        // instead of signing in with half the details.
        _idp.PublishDiscovery(parEndpoint: false, userInfoEndpoint: true);
        _idp.PublishToken(_idp.CreateIdToken(new Dictionary<string, object?> { ["email"] = "alice@example.com", ["email_verified"] = true }));
        _idp.PublishUserInfo(new { error = "invalid_token" }, HttpStatusCode.Unauthorized);

        var result = await Exchange();

        result.Succeeded.Should().BeFalse();
        result.UserInfo.Should().BeNull();
    }

    #endregion
}
