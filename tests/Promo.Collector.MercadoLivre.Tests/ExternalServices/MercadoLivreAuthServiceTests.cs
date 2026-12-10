using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Promo.Collector.MercadoLivre.Infrastructure.ExternalServices.MercadoLivre.Auth;
using ResultStatus = Ardalis.Result.ResultStatus;

namespace Promo.Collector.MercadoLivre.Tests.ExternalServices;

[TestFixture]
[Category("Integration")]
public class MercadoLivreAuthServiceTests
{
    private CollectorHost _host = null!;
    private IMercadoLivreAuthService _auth = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _host = await CollectorHost.StartAsync();
        _auth = _host.Services.GetRequiredService<IMercadoLivreAuthService>();
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown() => await _host.DisposeAsync();

    private static string TokenJson(string access, string refresh)
        => $$"""{"access_token":"{{access}}","token_type":"Bearer","expires_in":21600,"scope":"offline_access read","user_id":42,"refresh_token":"{{refresh}}"}""";

    [Test, Order(1)]
    public async Task Status_BeforeAuthorization_ShouldNotBeAuthenticated()
    {
        var status = await _auth.GetStatusAsync(CancellationToken.None);

        status.HasCredentials.Should().BeTrue();
        status.IsAuthenticated.Should().BeFalse();
        (await _auth.GetAccessTokenAsync(false, CancellationToken.None)).Should().BeNull();
    }

    [Test, Order(2)]
    public void AuthorizationUrl_ShouldCarryClientIdAndRedirectUri()
    {
        _auth.GetAuthorizationUrl().Value.Should().Be(
            "https://auth.mercadolivre.com.br/authorization?response_type=code&client_id=client-id&redirect_uri=http%3A%2F%2Flocalhost%2Fcallback");
    }

    [Test, Order(3)]
    public async Task ExchangeCode_WhenRejected_ShouldBeInvalid()
    {
        _host.AuthHttp.Enqueue(HttpStatusCode.BadRequest, """{"error":"invalid_grant"}""");

        var result = await _auth.ExchangeCodeAsync("bad-code", CancellationToken.None);

        result.Status.Should().Be(ResultStatus.Invalid);
    }

    [Test, Order(4)]
    public async Task ExchangeCode_ShouldStoreTokens()
    {
        _host.AuthHttp.Enqueue(HttpStatusCode.OK, TokenJson("APP_USR-access-1", "TG-refresh-1"));

        var result = await _auth.ExchangeCodeAsync("TG-code", CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.IsAuthenticated.Should().BeTrue();
        result.Value.UserId.Should().Be(42);
        result.Value.AccessTokenExpiresAt.Should().Be(_host.Clock.GetUtcNow().AddHours(6));

        var request = _host.AuthHttp.Requests[^1];
        request.Method.Should().Be(HttpMethod.Post);
        request.Url.Should().Be("/oauth/token");
        request.Body.Should().Contain("grant_type=authorization_code").And.Contain("code=TG-code")
            .And.Contain("client_id=client-id").And.Contain("redirect_uri=http%3A%2F%2Flocalhost%2Fcallback");
    }

    [Test, Order(5)]
    public async Task AccessToken_WhileFresh_ShouldNotCallTheServer()
    {
        var calls = _host.AuthHttp.Requests.Count;

        (await _auth.GetAccessTokenAsync(false, CancellationToken.None)).Should().Be("APP_USR-access-1");
        _host.AuthHttp.Requests.Should().HaveCount(calls);
    }

    [Test, Order(6)]
    public async Task AccessToken_NearExpiration_ShouldRefreshAndPersistTheNewRefreshToken()
    {
        _host.Clock.Advance(TimeSpan.FromHours(5) + TimeSpan.FromMinutes(55));
        _host.AuthHttp.Enqueue(HttpStatusCode.OK, TokenJson("APP_USR-access-2", "TG-refresh-2"));

        (await _auth.GetAccessTokenAsync(false, CancellationToken.None)).Should().Be("APP_USR-access-2");

        _host.AuthHttp.Requests[^1].Body.Should().Contain("grant_type=refresh_token").And.Contain("refresh_token=TG-refresh-1");
        var stored = await _host.WithDbAsync(db => db.OAuthTokens.AsNoTracking().SingleAsync());
        stored.RefreshToken.Should().Be("TG-refresh-2");
        stored.AccessToken.Should().Be("APP_USR-access-2");
    }

    [Test, Order(7)]
    public async Task ForcedRefresh_WhenRejected_ShouldReturnNull()
    {
        _host.AuthHttp.Enqueue(HttpStatusCode.BadRequest, """{"error":"invalid_grant"}""");

        (await _auth.GetAccessTokenAsync(true, CancellationToken.None)).Should().BeNull();
    }
}
