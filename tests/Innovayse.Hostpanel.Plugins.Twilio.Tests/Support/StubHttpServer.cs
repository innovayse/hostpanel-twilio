using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Twilio.Tests.Support;

/// <summary>
/// The stub Twilio server: answers canned JSON taken from Twilio's documentation per method and path, and records every
/// request. A route with several replies answers them in order and repeats the last one; a request to a route nobody
/// set up fails the test loudly. No request ever leaves the process.
/// </summary>
internal sealed class StubHttpServer : HttpMessageHandler
{
    /// <summary>The queued replies per <c>METHOD path</c> route.</summary>
    private readonly Dictionary<string, Queue<StubReply>> _routes = new();

    /// <summary>Gets every request received, in order.</summary>
    public List<RecordedRequest> Requests { get; } = new();

    /// <summary>Sets up the reply a route gives; later calls for the same route add to its sequence.</summary>
    /// <param name="method">The HTTP method of the route.</param>
    /// <param name="path">The absolute path of the route.</param>
    /// <param name="status">The status to answer.</param>
    /// <param name="body">The JSON body to answer.</param>
    /// <param name="retryAfterSeconds">The <c>Retry-After</c> header in seconds, or <see langword="null"/>.</param>
    public void Reply(HttpMethod method, string path, HttpStatusCode status, string body, int? retryAfterSeconds = null)
    {
        Queue(method, path).Enqueue(new StubReply(status, body, RetryAfterSeconds: retryAfterSeconds));
    }

    /// <summary>Sets up a route that fails the way a dropped connection does, by throwing instead of answering.</summary>
    /// <param name="method">The HTTP method of the route.</param>
    /// <param name="path">The absolute path of the route.</param>
    public void Drop(HttpMethod method, string path)
    {
        Queue(method, path).Enqueue(new StubReply(HttpStatusCode.OK, string.Empty, new HttpRequestException("connection reset")));
    }

    /// <summary>Counts the requests received on a route.</summary>
    /// <param name="method">The HTTP method of the route.</param>
    /// <param name="path">The absolute path of the route.</param>
    /// <returns>How many requests came.</returns>
    public int Count(HttpMethod method, string path)
    {
        return Requests.Count(r => r.Method == method && r.Path == path);
    }

    /// <summary>Answers a request from the canned routes and records it.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The canned response.</returns>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var uri = request.RequestUri!;
        var headers = request.Headers
            .Concat(request.Content?.Headers ?? Enumerable.Empty<KeyValuePair<string, IEnumerable<string>>>())
            .ToDictionary(h => h.Key, h => string.Join(",", h.Value), StringComparer.OrdinalIgnoreCase);
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Add(new RecordedRequest(request.Method, uri.Host, uri.AbsolutePath, headers, body));

        var key = $"{request.Method} {uri.AbsolutePath}";
        if (!_routes.TryGetValue(key, out var queue))
        {
            throw new InvalidOperationException($"The stub Twilio server has no reply for {key}.");
        }

        var reply = queue.Count > 1 ? queue.Dequeue() : queue.Peek();
        if (reply.Throws is not null)
        {
            throw reply.Throws;
        }

        var response = new HttpResponseMessage(reply.Status)
        {
            Content = new StringContent(reply.Body, Encoding.UTF8, "application/json"),
            RequestMessage = request,
        };
        if (reply.RetryAfterSeconds is { } seconds)
        {
            response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(seconds));
        }

        return response;
    }

    /// <summary>Finds or creates the reply queue of a route.</summary>
    /// <param name="method">The HTTP method of the route.</param>
    /// <param name="path">The absolute path of the route.</param>
    /// <returns>The queue.</returns>
    private Queue<StubReply> Queue(HttpMethod method, string path)
    {
        var key = $"{method} {path}";
        if (!_routes.TryGetValue(key, out var queue))
        {
            queue = new Queue<StubReply>();
            _routes[key] = queue;
        }

        return queue;
    }
}
