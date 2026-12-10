using Promo.Publisher.WhatsApp.Application.Common.Interfaces;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Promo.Publisher.WhatsApp.Infrastructure.ExternalServices.Evolution;
using ResultStatus = Ardalis.Result.ResultStatus;

namespace Promo.Publisher.WhatsApp.Tests.ExternalServices;

/// <summary>Response bodies copied from evoapicloud/evolution-api:v2.3.7 (checked on 2026-12-09).</summary>
[TestFixture]
public class EvolutionClientTests
{
    private FakeHttp _http = null!;

    [SetUp]
    public void SetUp() => _http = new FakeHttp();

    [TearDown]
    public void TearDown() => _http.Dispose();

    private EvolutionClient Client(string groupJid = "120363000000000000@g.us") => new(
        new HttpClient(new EvolutionApiKeyHandler(Options.Create(new EvolutionOptions { ApiKey = "secret" })) { InnerHandler = _http })
        {
            BaseAddress = new Uri("http://evolution:8080/")
        },
        Options.Create(new EvolutionOptions { Instance = "promo bot", GroupJid = groupJid }),
        NullLogger<EvolutionClient>.Instance);

    [TestCase("""{"instance":{"instanceName":"promo bot","state":"open"}}""", "open", true)]
    [TestCase("""{"instance":{"instanceName":"promo bot","state":"connecting"}}""", "connecting", false)]
    [TestCase("""{"instance":{"instanceName":"promo bot","state":"close"}}""", "close", false)]
    public async Task Connection_ShouldReadTheState(string body, string state, bool connected)
    {
        _http.Enqueue(HttpStatusCode.OK, body);

        var result = await Client().GetConnectionAsync(CancellationToken.None);

        result.Value.State.Should().Be(state);
        result.Value.IsConnected.Should().Be(connected);
        _http.Requests.Single().Should().Be((HttpMethod.Get, "/instance/connectionState/promo%20bot", null, "secret"));
    }

    [Test]
    public async Task Connection_UnknownInstance_ShouldBeNotCreated()
    {
        _http.Enqueue(HttpStatusCode.NotFound, """{"status":404,"error":"Not Found","response":{"message":["The \"promo bot\" instance does not exist"]}}""");

        (await Client().GetConnectionAsync(CancellationToken.None)).Value.State.Should().Be(EvolutionClient.NotCreatedState);
    }

    [Test]
    public async Task Connection_WrongApiKey_ShouldBeUnavailable()
    {
        _http.Enqueue(HttpStatusCode.Unauthorized, """{"status":401,"error":"Unauthorized","response":{"message":"Unauthorized"}}""");

        var result = await Client().GetConnectionAsync(CancellationToken.None);

        result.Status.Should().Be(ResultStatus.Unavailable);
        result.Errors.Single().Should().Be("Evolution API 401: Unauthorized");
    }

    [Test]
    public async Task Send_WithImage_ShouldCallSendMediaWithCaption()
    {
        _http.Enqueue(HttpStatusCode.Created, """{"key":{"remoteJid":"120363000000000000@g.us","fromMe":true,"id":"3EB0ABC123"},"status":"PENDING"}""");

        var result = await Client().SendAsync("💄 Base\n\n🛒 https://l", "https://img/1.jpg", CancellationToken.None);

        result.Value.Should().Be("3EB0ABC123");
        var request = _http.Requests.Single();
        request.Url.Should().Be("/message/sendMedia/promo%20bot");
        var body = JsonDocument.Parse(request.Body!).RootElement;
        body.GetProperty("number").GetString().Should().Be("120363000000000000@g.us");
        body.GetProperty("mediatype").GetString().Should().Be("image");
        body.GetProperty("media").GetString().Should().Be("https://img/1.jpg");
        body.GetProperty("caption").GetString().Should().Be("💄 Base\n\n🛒 https://l");
    }

    [Test]
    public async Task Send_WithoutImage_ShouldCallSendText()
    {
        _http.Enqueue(HttpStatusCode.Created, """{"key":{"id":"3EB0DEF"}}""");

        await Client().SendAsync("texto", null, CancellationToken.None);

        var request = _http.Requests.Single();
        request.Url.Should().Be("/message/sendText/promo%20bot");
        JsonDocument.Parse(request.Body!).RootElement.GetProperty("text").GetString().Should().Be("texto");
    }

    [Test]
    public async Task Send_Error_ShouldCarryTheEvolutionMessage()
    {
        _http.Enqueue(HttpStatusCode.InternalServerError, """{"status":500,"error":"Internal Server Error","response":{"message":["AxiosError: Request failed with status code 404"]}}""");

        var result = await Client().SendAsync("x", "https://img/404.jpg", CancellationToken.None);

        result.Status.Should().Be(ResultStatus.Error);
        result.Errors.Single().Should().Be("Evolution API 500: AxiosError: Request failed with status code 404");
    }

    [Test]
    public async Task Send_WithoutGroup_ShouldFailWithoutCallingTheApi()
    {
        var result = await Client(groupJid: "").SendAsync("x", null, CancellationToken.None);

        result.Errors.Single().Should().Contain("GroupJid");
        _http.Requests.Should().BeEmpty();
    }

    [Test]
    public async Task Connect_MissingInstance_ShouldCreateItAndReturnTheQrCode()
    {
        _http.Enqueue(HttpStatusCode.NotFound, """{"status":404,"error":"Not Found","response":{"message":["does not exist"]}}""");
        _http.Enqueue(HttpStatusCode.Created, """{"instance":{"instanceName":"promo bot","status":"connecting"},"hash":"X"}""");
        _http.Enqueue(HttpStatusCode.OK, """{"pairingCode":null,"code":"2@abc","base64":"data:image/png;base64,iVBORw0KGgo=","count":1}""");

        var result = await Client().ConnectAsync(CancellationToken.None);

        result.Value.Should().Be(new WhatsAppQrCode("promo bot", "connecting", "2@abc", "data:image/png;base64,iVBORw0KGgo=", null));
        _http.Requests.Select(r => r.Url).Should().Equal(
            "/instance/connectionState/promo%20bot", "/instance/create", "/instance/connect/promo%20bot");
        JsonDocument.Parse(_http.Requests[1].Body!).RootElement.GetProperty("integration").GetString().Should().Be("WHATSAPP-BAILEYS");
    }

    [Test]
    public async Task Connect_AlreadyConnected_ShouldNotAskForAQrCode()
    {
        _http.Enqueue(HttpStatusCode.OK, """{"instance":{"instanceName":"promo bot","state":"open"}}""");

        var result = await Client().ConnectAsync(CancellationToken.None);

        result.Value.Base64Png.Should().BeNull();
        _http.Requests.Should().HaveCount(1);
    }

    [Test]
    public async Task Groups_ShouldListJidsBySubject()
    {
        _http.Enqueue(HttpStatusCode.OK, """[{"id":"2@g.us","subject":"Promo Beleza","size":10},{"id":"1@g.us","subject":"Família"}]""");

        var result = await Client().ListGroupsAsync(CancellationToken.None);

        result.Value.Should().Equal(new WhatsAppGroup("1@g.us", "Família"), new WhatsAppGroup("2@g.us", "Promo Beleza"));
    }

    [Test]
    public async Task Unreachable_ShouldBeUnavailable()
    {
        _http.Throw = new HttpRequestException("Connection refused");

        (await Client().GetConnectionAsync(CancellationToken.None)).Status.Should().Be(ResultStatus.Unavailable);
    }

    private sealed class FakeHttp : HttpMessageHandler
    {
        private readonly Queue<(HttpStatusCode, string)> _responses = new();
        public List<(HttpMethod Method, string Url, string? Body, string? ApiKey)> Requests { get; } = [];
        public Exception? Throw { get; set; }

        public void Enqueue(HttpStatusCode status, string body) => _responses.Enqueue((status, body));

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (Throw is not null)
                throw Throw;
            var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add((request.Method, request.RequestUri!.PathAndQuery, body,
                request.Headers.TryGetValues("apikey", out var key) ? key.Single() : null));
            var (status, text) = _responses.Dequeue();
            return new HttpResponseMessage(status) { Content = new StringContent(text, Encoding.UTF8, "application/json") };
        }
    }
}
