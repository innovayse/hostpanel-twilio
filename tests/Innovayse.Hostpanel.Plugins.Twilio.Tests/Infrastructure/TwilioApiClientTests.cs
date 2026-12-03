using System.Net;
using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Hostpanel.Plugins.Twilio.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Twilio.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Twilio.Infrastructure;
using Innovayse.Hostpanel.Plugins.Twilio.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Twilio.Tests.Support;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.Twilio.Tests.Infrastructure;

/// <summary>The REST client: authentication, the reading of answers, and what a failure reveals.</summary>
public sealed class TwilioApiClientTests
{
    /// <summary>The stub Twilio server.</summary>
    private readonly StubHttpServer _server = new();

    /// <summary>Builds the client on the sample credentials.</summary>
    /// <returns>The client.</returns>
    private TwilioApiClient Client()
    {
        var time = new FakeTimeProvider();
        var options = new TwilioClientOptions(TwilioSamples.AccountSid, TwilioSamples.AuthToken, TwilioSamples.FromNumber, null, null);
        return new TwilioApiClient(new HttpClient(_server), new PluginHttp(time), options, time);
    }

    /// <summary>A sent message is read from the documented 201 answer, over basic auth to api.twilio.com.</summary>
    [Fact]
    public async Task Send_Created_ReadsTheSid()
    {
        _server.Reply(HttpMethod.Post, TwilioSamples.MessagesPath, HttpStatusCode.Created, TwilioSamples.MessageCreated);

        var sent = await Client().SendMessageAsync(TwilioSamples.Operator, "Hi there", CancellationToken.None);

        Assert.Equal(TwilioSamples.MessageSid, sent.Sid);
        Assert.Equal("queued", sent.Status);
        var request = Assert.Single(_server.Requests);
        Assert.Equal("api.twilio.com", request.Host);
        Assert.StartsWith("Basic ", request.Headers["Authorization"], StringComparison.Ordinal);
        Assert.StartsWith("application/x-www-form-urlencoded", request.Headers["Content-Type"], StringComparison.Ordinal);
    }

    /// <summary>A 429 is a rate limit that carries the Retry-After wait.</summary>
    [Fact]
    public async Task Send_TooManyRequests_IsARetryableRateLimit()
    {
        _server.Reply(HttpMethod.Post, TwilioSamples.MessagesPath, HttpStatusCode.TooManyRequests, TwilioSamples.TooManyRequests, retryAfterSeconds: 2);

        var ex = await Assert.ThrowsAsync<TwilioApiException>(() => Client().SendMessageAsync(TwilioSamples.Operator, "x", CancellationToken.None));

        Assert.Equal(TwilioFailureKind.RateLimited, ex.Kind);
        Assert.True(ex.IsRetryable);
        Assert.Equal(TimeSpan.FromSeconds(2), ex.RetryAfter);
        Assert.Equal(20429, ex.ErrorCode);
    }

    /// <summary>A vendor error is refused with Twilio's code, and the message holds no number, body or credential.</summary>
    [Fact]
    public async Task Send_VendorError_RevealsOnlyTheCode()
    {
        _server.Reply(HttpMethod.Post, TwilioSamples.MessagesPath, HttpStatusCode.BadRequest, TwilioSamples.InvalidToNumber);

        var ex = await Assert.ThrowsAsync<TwilioApiException>(() => Client().SendMessageAsync(TwilioSamples.Operator, "secret body", CancellationToken.None));

        Assert.Equal(TwilioFailureKind.Refused, ex.Kind);
        Assert.False(ex.IsRetryable);
        Assert.Equal(21211, ex.ErrorCode);
        Assert.DoesNotContain(TwilioSamples.Operator, ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("secret body", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(TwilioSamples.AuthToken, ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("not a valid phone number", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>A 500 leaves the outcome unknown, and is not retryable.</summary>
    [Fact]
    public async Task Send_ServerError_IsUncertain()
    {
        _server.Reply(HttpMethod.Post, TwilioSamples.MessagesPath, HttpStatusCode.InternalServerError, TwilioSamples.InternalError);

        var ex = await Assert.ThrowsAsync<TwilioApiException>(() => Client().SendMessageAsync(TwilioSamples.Operator, "x", CancellationToken.None));

        Assert.Equal(TwilioFailureKind.Uncertain, ex.Kind);
        Assert.False(ex.IsRetryable);
    }

    /// <summary>A success answer without a message SID is unreadable.</summary>
    [Fact]
    public async Task Send_AnswerWithoutSid_IsUnreadable()
    {
        _server.Reply(HttpMethod.Post, TwilioSamples.MessagesPath, HttpStatusCode.Created, "{\"status\":\"queued\"}");

        var ex = await Assert.ThrowsAsync<TwilioApiException>(() => Client().SendMessageAsync(TwilioSamples.Operator, "x", CancellationToken.None));

        Assert.Equal(TwilioFailureKind.UnreadableAnswer, ex.Kind);
    }

    /// <summary>The account read returns the status and never the auth token the answer carries.</summary>
    [Fact]
    public async Task Account_ReadsTheStatus()
    {
        _server.Reply(HttpMethod.Get, TwilioSamples.AccountPath, HttpStatusCode.OK, TwilioSamples.ActiveAccount);

        Assert.Equal("active", await Client().GetAccountStatusAsync(CancellationToken.None));
    }
}
