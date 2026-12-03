using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Hostpanel.Plugins.Twilio.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Twilio.Domain;
using Innovayse.Hostpanel.Plugins.Twilio.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Twilio.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Twilio.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Twilio.Infrastructure.Dtos;

namespace Innovayse.Hostpanel.Plugins.Twilio.Infrastructure;

/// <summary>
/// Calls Twilio's REST API (<c>https://api.twilio.com/2010-04-01</c>) with HTTP basic authentication, the account SID
/// as the user and the auth token as the password. Every call goes only to <see cref="TwilioEndpoint.BaseAddress"/>,
/// is bounded in time and size through <see cref="PluginHttp"/>, and fails with a <see cref="TwilioApiException"/>
/// whose message holds no credential, number, message text or response body.
/// </summary>
internal sealed class TwilioApiClient : ITwilioApi
{
    /// <summary>The name of the send operation in a failure.</summary>
    private const string SendOperation = "send message";

    /// <summary>The name of the account read in a failure.</summary>
    private const string AccountOperation = "read account";

    /// <summary>HTTP client every call is sent on.</summary>
    private readonly HttpClient _http;

    /// <summary>The SDK helper every call is sent and read through.</summary>
    private readonly PluginHttp _pluginHttp;

    /// <summary>The credentials and the sender.</summary>
    private readonly TwilioClientOptions _options;

    /// <summary>The clock a <c>Retry-After</c> date is compared with.</summary>
    private readonly TimeProvider _time;

    /// <summary>Initializes a new instance of the <see cref="TwilioApiClient"/> class.</summary>
    /// <param name="http">HTTP client every call is sent on.</param>
    /// <param name="pluginHttp">The SDK helper every call is sent and read through.</param>
    /// <param name="options">The credentials and the sender.</param>
    /// <param name="time">The clock a <c>Retry-After</c> date is compared with.</param>
    public TwilioApiClient(HttpClient http, PluginHttp pluginHttp, TwilioClientOptions options, TimeProvider time)
    {
        _http = http;
        _pluginHttp = pluginHttp;
        _options = options;
        _time = time;
    }

    /// <inheritdoc/>
    public async Task<SentMessage> SendMessageAsync(string to, string body, CancellationToken ct)
    {
        var form = new List<KeyValuePair<string, string>>
        {
            new("To", to),
            new("Body", body),
        };
        if (_options.MessagingServiceSid is { } service)
        {
            form.Add(new("MessagingServiceSid", service));
        }
        else if (_options.FromNumber is { } from)
        {
            form.Add(new("From", from));
        }

        if (_options.StatusCallbackUrl is { } callback)
        {
            form.Add(new("StatusCallback", callback.AbsoluteUri));
        }

        var address = TwilioEndpoint.Messages(_options.AccountSid);
        using var request = new HttpRequestMessage(HttpMethod.Post, address) { Content = new FormUrlEncodedContent(form) };
        var answer = await SendAsync(request, address, SendOperation, ct);
        var message = Read<TwilioMessageWire>(answer, SendOperation);
        if (!TwilioSids.IsMessageSid(message.Sid))
        {
            throw new TwilioApiException(SendOperation, TwilioFailureKind.UnreadableAnswer, (int)HttpStatusCode.Created);
        }

        return new SentMessage(message.Sid ?? string.Empty, message.Status ?? string.Empty);
    }

    /// <inheritdoc/>
    public async Task<string> GetAccountStatusAsync(CancellationToken ct)
    {
        var address = TwilioEndpoint.Account(_options.AccountSid);
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        var answer = await SendAsync(request, address, AccountOperation, ct);
        return Read<TwilioAccountWire>(answer, AccountOperation).Status ?? string.Empty;
    }

    /// <summary>Parses a success answer.</summary>
    /// <typeparam name="T">The wire type.</typeparam>
    /// <param name="answer">The answer body.</param>
    /// <param name="operation">The operation, for a failure.</param>
    /// <returns>The parsed document.</returns>
    /// <exception cref="TwilioApiException">The body is not the expected JSON document.</exception>
    private static T Read<T>(byte[] answer, string operation)
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(answer)
                ?? throw new TwilioApiException(operation, TwilioFailureKind.UnreadableAnswer);
        }
        catch (JsonException)
        {
            throw new TwilioApiException(operation, TwilioFailureKind.UnreadableAnswer);
        }
    }

    /// <summary>Reads Twilio's numeric error code from a failure answer.</summary>
    /// <param name="answer">The answer body.</param>
    /// <returns>The code, or <see langword="null"/> when the body holds none.</returns>
    private static int? ErrorCodeOf(byte[] answer)
    {
        try
        {
            return JsonSerializer.Deserialize<TwilioErrorWire>(answer)?.Code;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Tells why a failure status failed.</summary>
    /// <param name="status">The HTTP status, not a success.</param>
    /// <returns>The kind of failure.</returns>
    private static TwilioFailureKind KindOf(HttpStatusCode status)
    {
        return status switch
        {
            HttpStatusCode.TooManyRequests => TwilioFailureKind.RateLimited,
            HttpStatusCode.ServiceUnavailable => TwilioFailureKind.Unavailable,
            >= HttpStatusCode.BadRequest and < HttpStatusCode.InternalServerError => TwilioFailureKind.Refused,
            _ => TwilioFailureKind.Uncertain,
        };
    }

    /// <summary>Sends an authenticated request and reads the success answer.</summary>
    /// <param name="request">The request.</param>
    /// <param name="address">The address the request was built for.</param>
    /// <param name="operation">The operation, for a failure.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The body of a success answer.</returns>
    /// <exception cref="TwilioApiException">The call failed; see <see cref="TwilioFailureKind"/>.</exception>
    private async Task<byte[]> SendAsync(HttpRequestMessage request, Uri address, string operation, CancellationToken ct)
    {
        var credential = Convert.ToBase64String(Encoding.UTF8.GetBytes(_options.AccountSid + ":" + _options.AuthToken));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credential);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        try
        {
            using var response = await _pluginHttp.SendAsync(_http, request, TwilioEndpoint.Timeout, ct);
            PluginHttp.EnsureFinalHost(response, address);
            var answer = await _pluginHttp.ReadBoundedAsync(response, TwilioEndpoint.MaxAnswerBytes, TwilioEndpoint.Timeout, ct);
            if (response.IsSuccessStatusCode)
            {
                return answer;
            }

            throw new TwilioApiException(
                operation, KindOf(response.StatusCode), (int)response.StatusCode, ErrorCodeOf(answer), RetryAfterOf(response));
        }
        catch (PluginHttpException)
        {
            // A timeout, a dropped connection or an answer too large: Twilio may have processed the request.
            throw new TwilioApiException(operation, TwilioFailureKind.Uncertain);
        }
    }

    /// <summary>Reads the wait Twilio asked for in <c>Retry-After</c>.</summary>
    /// <param name="response">The answer.</param>
    /// <returns>The wait, or <see langword="null"/> when the header is missing.</returns>
    private TimeSpan? RetryAfterOf(HttpResponseMessage response)
    {
        var header = response.Headers.RetryAfter;
        if (header?.Delta is { } delta)
        {
            return delta;
        }

        if (header?.Date is { } date)
        {
            var wait = date - _time.GetUtcNow();
            return wait > TimeSpan.Zero ? wait : TimeSpan.Zero;
        }

        return null;
    }
}
