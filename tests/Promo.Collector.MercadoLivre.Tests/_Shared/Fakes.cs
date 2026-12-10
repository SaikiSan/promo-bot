using System.Net;
using System.Text;
using Ardalis.Result;
using Promo.Collectors.Core.Application.Common.Interfaces;

namespace Promo.Collector.MercadoLivre.Tests._Shared;

public sealed class FakeStoreClient : IStoreClient
{
    private readonly Dictionary<string, List<StoreListing>> _results = new(StringComparer.OrdinalIgnoreCase);

    public string StoreName => "mercadolivre";
    public HashSet<string> FailingTerms { get; } = new(StringComparer.OrdinalIgnoreCase);

    public void Set(string term, params StoreListing[] listings) => _results[term] = [.. listings];

    public void Clear()
    {
        _results.Clear();
        FailingTerms.Clear();
    }

    public Task<Result<IReadOnlyList<StoreListing>>> SearchAsync(string term, CancellationToken cancellationToken)
    {
        if (FailingTerms.Contains(term))
            return Task.FromResult(Result<IReadOnlyList<StoreListing>>.Unavailable("store down"));

        IReadOnlyList<StoreListing> listings = _results.TryGetValue(term, out var found) ? found : [];
        return Task.FromResult(Result.Success(listings));
    }
}

public sealed class CapturingMessagingService : IMessagingService
{
    public List<object> Published { get; } = [];

    public Task PublishMessageAsync<T>(T message, CancellationToken cancellationToken) where T : class
    {
        Published.Add(message);
        return Task.CompletedTask;
    }
}

/// <summary>Answers each request with the next queued response and records the requests.</summary>
public sealed class FakeHttpMessageHandler : HttpMessageHandler
{
    private readonly Queue<(HttpStatusCode Status, string Body)> _responses = new();

    public List<(HttpMethod Method, string Url, string? Body, string? Authorization)> Requests { get; } = [];

    public void Enqueue(HttpStatusCode status, string body) => _responses.Enqueue((status, body));

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Add((request.Method, request.RequestUri!.PathAndQuery, body, request.Headers.Authorization?.ToString()));

        var (status, responseBody) = _responses.Count > 0 ? _responses.Dequeue() : (HttpStatusCode.NotFound, "{}");
        return new HttpResponseMessage(status) { Content = new StringContent(responseBody, Encoding.UTF8, "application/json") };
    }
}
