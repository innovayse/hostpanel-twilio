using System.Net;
using System.Text;
using Hostpanel.Sdk.Plugins.Notifications;
using Innovayse.Hostpanel.Plugins.Twilio.Domain;
using Innovayse.Hostpanel.Plugins.Twilio.Tests.Support;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Twilio.Tests.Application;

/// <summary>
/// Delivering a message of the host through the plugin's <see cref="INotificationChannelPlugin"/> contract, against the
/// stub Twilio server: what is sent, what the host is answered, and that a redelivery never sends a duplicate.
/// </summary>
public sealed class TwilioDeliverTests
{
    /// <summary>The text of the sample staff message, as the host would write it.</summary>
    private const string PaidText = "Invoice INV-1042 was paid.";

    /// <summary>Builds a staff message about invoice INV-1042 with a link into the admin panel.</summary>
    /// <param name="eventId">The event id.</param>
    /// <param name="text">The text.</param>
    /// <param name="kind">The kind.</param>
    /// <returns>The message.</returns>
    private static NotificationMessage Staff(
        string eventId = "evt-1", string text = PaidText, string kind = NotificationEventKinds.InvoicePaid)
    {
        return NotificationMessage.Create(
            eventId, kind, NotificationAudience.Staff, "en", text, "INV-1042", new Uri(TwilioSamples.InvoiceAdminUrl), null, null, DateTimeOffset.UnixEpoch);
    }

    /// <summary>Builds a client message.</summary>
    /// <param name="recipient">The client's address, or <see langword="null"/> for none.</param>
    /// <returns>The message.</returns>
    private static NotificationMessage Client(NotificationRecipient? recipient)
    {
        return NotificationMessage.Create(
            "evt-client-1", NotificationEventKinds.InvoicePaid, NotificationAudience.Client, "en", "Your invoice INV-1042 was paid.", "INV-1042", null, null, recipient, DateTimeOffset.UnixEpoch);
    }

    /// <summary>Reads the form fields of a request the plugin sent.</summary>
    /// <param name="request">The recorded request.</param>
    /// <returns>The parsed form.</returns>
    private static IReadOnlyList<KeyValuePair<string, string>> FormOf(RecordedRequest request)
    {
        return FormBody.Parse(Encoding.UTF8.GetBytes(request.Body));
    }

    /// <summary>A staff message is posted once to the operator with the host's text and the admin link, and is delivered.</summary>
    [Fact]
    public async Task Deliver_StaffMessage_PostsTheTextAndTheLinkAndIsDelivered()
    {
        var harness = new PluginHarness();
        harness.Server.Reply(HttpMethod.Post, TwilioSamples.MessagesPath, HttpStatusCode.Created, TwilioSamples.MessageCreated);

        var result = await harness.Plugin().DeliverAsync(Staff(), CancellationToken.None);

        Assert.Equal(NotificationDeliveryOutcome.Delivered, result.Outcome);
        Assert.True(result.IsWellFormed());
        var request = Assert.Single(harness.Server.Requests);
        Assert.Equal("api.twilio.com", request.Host);
        Assert.Equal(TwilioSamples.MessagesPath, request.Path);
        var form = FormOf(request);
        Assert.Equal(TwilioSamples.Operator, FormBody.First(form, "To"));
        Assert.Equal(TwilioSamples.FromNumber, FormBody.First(form, "From"));
        Assert.Equal(TwilioSamples.CallbackUrl, FormBody.First(form, "StatusCallback"));
        Assert.Equal(PaidText + " " + TwilioSamples.InvoiceAdminUrl, FormBody.First(form, "Body"));
    }

    /// <summary>A staff message goes to every operator number, one request each.</summary>
    [Fact]
    public async Task Deliver_TwoOperators_SendsToEach()
    {
        var harness = new PluginHarness().With("operator_numbers", TwilioSamples.Operator + "," + TwilioSamples.SecondOperator);
        harness.Server.Reply(HttpMethod.Post, TwilioSamples.MessagesPath, HttpStatusCode.Created, TwilioSamples.MessageCreated);

        var result = await harness.Plugin().DeliverAsync(Staff(), CancellationToken.None);

        Assert.Equal(NotificationDeliveryOutcome.Delivered, result.Outcome);
        Assert.Equal(
            new[] { TwilioSamples.Operator, TwilioSamples.SecondOperator },
            harness.Server.Requests.Select(r => FormBody.First(FormOf(r), "To")));
    }

    /// <summary>The operator's template can use the record number, and an unknown kind is sent from the host's text.</summary>
    [Fact]
    public async Task Deliver_TemplateWithNumber_AndUnknownKind_SendsFromTheText()
    {
        var harness = new PluginHarness().With("operator_template", "{text} ({number}) {link}");
        harness.Server.Reply(HttpMethod.Post, TwilioSamples.MessagesPath, HttpStatusCode.Created, TwilioSamples.MessageCreated);

        var result = await harness.Plugin().DeliverAsync(Staff(text: "Something new happened.", kind: "billing.something_new"), CancellationToken.None);

        Assert.Equal(NotificationDeliveryOutcome.Delivered, result.Outcome);
        Assert.Equal(
            "Something new happened. (INV-1042) " + TwilioSamples.InvoiceAdminUrl,
            FormBody.First(FormOf(Assert.Single(harness.Server.Requests)), "Body"));
    }

    /// <summary>A redelivery of the same event id answers delivered and never posts a second message.</summary>
    [Fact]
    public async Task Deliver_RetriedEvent_DoesNotSendADuplicate()
    {
        var harness = new PluginHarness();
        harness.Server.Reply(HttpMethod.Post, TwilioSamples.MessagesPath, HttpStatusCode.Created, TwilioSamples.MessageCreated);
        var plugin = harness.Plugin();

        var first = await plugin.DeliverAsync(Staff(), CancellationToken.None);
        var second = await plugin.DeliverAsync(Staff(), CancellationToken.None);

        Assert.Equal(NotificationDeliveryOutcome.Delivered, first.Outcome);
        Assert.Equal(NotificationDeliveryOutcome.Delivered, second.Outcome);
        Assert.Equal(1, harness.Server.Count(HttpMethod.Post, TwilioSamples.MessagesPath));
    }

    /// <summary>A retry after a partial failure sends only to the recipient that was not sent, and ends delivered.</summary>
    [Fact]
    public async Task Deliver_RetryAfterPartialFailure_SendsOnlyTheMissingRecipient()
    {
        var harness = new PluginHarness().With("operator_numbers", TwilioSamples.Operator + "," + TwilioSamples.SecondOperator);
        harness.Server.Reply(HttpMethod.Post, TwilioSamples.MessagesPath, HttpStatusCode.Created, TwilioSamples.MessageCreated);
        harness.Server.Reply(HttpMethod.Post, TwilioSamples.MessagesPath, HttpStatusCode.TooManyRequests, TwilioSamples.TooManyRequests, retryAfterSeconds: 3600);
        harness.Server.Reply(HttpMethod.Post, TwilioSamples.MessagesPath, HttpStatusCode.Created, TwilioSamples.MessageCreated);
        var plugin = harness.Plugin();

        var first = await plugin.DeliverAsync(Staff(), CancellationToken.None);
        var second = await plugin.DeliverAsync(Staff(), CancellationToken.None);

        Assert.Equal(NotificationDeliveryOutcome.RetryLater, first.Outcome);
        Assert.Equal(TimeSpan.FromHours(1), first.RetryAfter);
        Assert.Equal(NotificationDeliveryOutcome.Delivered, second.Outcome);
        Assert.Equal(3, harness.Server.Count(HttpMethod.Post, TwilioSamples.MessagesPath));
        Assert.Equal(TwilioSamples.SecondOperator, FormBody.First(FormOf(harness.Server.Requests[2]), "To"));
    }

    /// <summary>A short rate limit is waited out inside the call, at least as long as Twilio asked, and the message is delivered.</summary>
    [Fact]
    public async Task Deliver_ShortRateLimit_BacksOffInTheCallAndDelivers()
    {
        var harness = new PluginHarness();
        harness.Server.Reply(HttpMethod.Post, TwilioSamples.MessagesPath, HttpStatusCode.TooManyRequests, TwilioSamples.TooManyRequests, retryAfterSeconds: 2);
        harness.Server.Reply(HttpMethod.Post, TwilioSamples.MessagesPath, HttpStatusCode.Created, TwilioSamples.MessageCreated);
        var plugin = harness.Plugin();
        var started = harness.Time.GetUtcNow();

        var result = await harness.RunAsync(() => plugin.DeliverAsync(Staff(), CancellationToken.None));

        Assert.Equal(NotificationDeliveryOutcome.Delivered, result.Outcome);
        Assert.Equal(2, harness.Server.Count(HttpMethod.Post, TwilioSamples.MessagesPath));
        Assert.True(harness.Time.GetUtcNow() - started >= TimeSpan.FromSeconds(2), "The retry must wait at least the Retry-After.");
    }

    /// <summary>A 429 with a long Retry-After is not waited out: the host is asked to retry after that wait.</summary>
    [Fact]
    public async Task Deliver_RateLimitWithALongRetryAfter_AnswersRetryLaterWithTheDelay()
    {
        var harness = new PluginHarness();
        harness.Server.Reply(HttpMethod.Post, TwilioSamples.MessagesPath, HttpStatusCode.TooManyRequests, TwilioSamples.TooManyRequests, retryAfterSeconds: 120);

        var result = await harness.RunAsync(() => harness.Plugin().DeliverAsync(Staff(), CancellationToken.None));

        Assert.Equal(NotificationDeliveryOutcome.RetryLater, result.Outcome);
        Assert.Equal(TimeSpan.FromMinutes(2), result.RetryAfter);
        Assert.Equal(FailureReasons.RateLimited, result.Reason);
        Assert.True(result.IsWellFormed());
        Assert.Equal(1, harness.Server.Count(HttpMethod.Post, TwilioSamples.MessagesPath));
    }

    /// <summary>A 429 without a Retry-After is retried briefly, then left to the host's own back off, without a delay.</summary>
    [Fact]
    public async Task Deliver_RateLimitWithoutRetryAfter_AnswersRetryLaterWithoutADelay()
    {
        var harness = new PluginHarness();
        harness.Server.Reply(HttpMethod.Post, TwilioSamples.MessagesPath, HttpStatusCode.TooManyRequests, TwilioSamples.TooManyRequests);

        var result = await harness.RunAsync(() => harness.Plugin().DeliverAsync(Staff(), CancellationToken.None));

        Assert.Equal(NotificationDeliveryOutcome.RetryLater, result.Outcome);
        Assert.Null(result.RetryAfter);
        Assert.Equal(RetryDelays.MaxSendAttempts, harness.Server.Count(HttpMethod.Post, TwilioSamples.MessagesPath));
    }

    /// <summary>A vendor error (invalid number, 21211) fails the message with Twilio's code, and a redelivery does not try again.</summary>
    [Fact]
    public async Task Deliver_VendorError_FailsWithTheErrorCodeAndIsNotRetried()
    {
        var harness = new PluginHarness();
        harness.Server.Reply(HttpMethod.Post, TwilioSamples.MessagesPath, HttpStatusCode.BadRequest, TwilioSamples.InvalidToNumber);
        var plugin = harness.Plugin();

        var first = await plugin.DeliverAsync(Staff(), CancellationToken.None);
        var second = await plugin.DeliverAsync(Staff(), CancellationToken.None);

        Assert.Equal(NotificationDeliveryOutcome.Failed, first.Outcome);
        Assert.Equal("twilio_21211", first.Reason);
        Assert.True(first.IsWellFormed());
        Assert.Equal(NotificationDeliveryOutcome.Failed, second.Outcome);
        Assert.Equal("twilio_21211", second.Reason);
        Assert.Equal(1, harness.Server.Count(HttpMethod.Post, TwilioSamples.MessagesPath));
        Assert.Contains(harness.Logger.Entries, e => e.Level == LogLevel.Error && e.Message.Contains("21211", StringComparison.Ordinal));
    }

    /// <summary>A server error leaves the outcome unknown: the message fails and is never sent again.</summary>
    [Fact]
    public async Task Deliver_UncertainOutcome_FailsAndIsNotSentAgain()
    {
        var harness = new PluginHarness();
        harness.Server.Reply(HttpMethod.Post, TwilioSamples.MessagesPath, HttpStatusCode.InternalServerError, TwilioSamples.InternalError);
        var plugin = harness.Plugin();

        var first = await plugin.DeliverAsync(Staff(), CancellationToken.None);
        var second = await plugin.DeliverAsync(Staff(), CancellationToken.None);

        Assert.Equal(NotificationDeliveryOutcome.Failed, first.Outcome);
        Assert.Equal(FailureReasons.OutcomeUnknown, first.Reason);
        Assert.Equal(NotificationDeliveryOutcome.Failed, second.Outcome);
        Assert.Equal(1, harness.Server.Count(HttpMethod.Post, TwilioSamples.MessagesPath));
    }

    /// <summary>A dropped connection after the request left is an unknown outcome, not a retry, and never throws.</summary>
    [Fact]
    public async Task Deliver_DroppedConnection_FailsWithoutThrowing()
    {
        var harness = new PluginHarness();
        harness.Server.Drop(HttpMethod.Post, TwilioSamples.MessagesPath);

        var result = await harness.Plugin().DeliverAsync(Staff(), CancellationToken.None);

        Assert.Equal(NotificationDeliveryOutcome.Failed, result.Outcome);
        Assert.Equal(FailureReasons.OutcomeUnknown, result.Reason);
    }

    /// <summary>A delivery that finds another delivery sending to the same recipient sends nothing and asks for a retry.</summary>
    [Fact]
    public async Task Deliver_LockHeldByAnotherDelivery_AnswersRetryLater()
    {
        var harness = new PluginHarness();
        await harness.Store.SetAsync(DeliveryKeys.Lock("evt-1", TwilioSamples.Operator), "1", CancellationToken.None);

        var result = await harness.Plugin().DeliverAsync(Staff(), CancellationToken.None);

        Assert.Equal(NotificationDeliveryOutcome.RetryLater, result.Outcome);
        Assert.Equal(FailureReasons.DeliveryInProgress, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>A client message without an address is skipped and nothing is sent.</summary>
    [Fact]
    public async Task Deliver_ClientMessageWithoutRecipient_IsSkipped()
    {
        var harness = new PluginHarness().With("notify_clients", "true");

        var result = await harness.Plugin().DeliverAsync(Client(null), CancellationToken.None);

        Assert.Equal(NotificationDeliveryOutcome.Skipped, result.Outcome);
        Assert.Equal(DeliveryPlan.NoRecipient, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>With client messages off, a client message is skipped even when the host gave a number.</summary>
    [Fact]
    public async Task Deliver_ClientMessagesOff_IsSkippedAsUnsupported()
    {
        var harness = new PluginHarness();
        var recipient = NotificationRecipient.Create(NotificationRecipientKind.Phone, TwilioSamples.Client);

        var result = await harness.Plugin().DeliverAsync(Client(recipient), CancellationToken.None);

        Assert.Equal(NotificationDeliveryOutcome.Skipped, result.Outcome);
        Assert.Equal(DeliveryPlan.AudienceNotSupported, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>With client messages on, the client's own number gets the client text, with no admin link, and no operator is texted.</summary>
    [Fact]
    public async Task Deliver_ClientMessageWithPhone_SendsOnlyToThatNumber()
    {
        var harness = new PluginHarness().With("notify_clients", "true");
        harness.Server.Reply(HttpMethod.Post, TwilioSamples.MessagesPath, HttpStatusCode.Created, TwilioSamples.MessageCreated);
        var recipient = NotificationRecipient.Create(NotificationRecipientKind.Phone, TwilioSamples.Client);

        var result = await harness.Plugin().DeliverAsync(Client(recipient), CancellationToken.None);

        Assert.Equal(NotificationDeliveryOutcome.Delivered, result.Outcome);
        var form = FormOf(Assert.Single(harness.Server.Requests));
        Assert.Equal(TwilioSamples.Client, FormBody.First(form, "To"));
        Assert.Equal("Your invoice INV-1042 was paid.", FormBody.First(form, "Body"));
    }

    /// <summary>An e-mail recipient cannot be reached by text message.</summary>
    [Fact]
    public async Task Deliver_ClientMessageWithEmail_IsSkippedAsUnsupported()
    {
        var harness = new PluginHarness().With("notify_clients", "true");
        var recipient = NotificationRecipient.Create(NotificationRecipientKind.Email, "client@example.com");

        var result = await harness.Plugin().DeliverAsync(Client(recipient), CancellationToken.None);

        Assert.Equal(NotificationDeliveryOutcome.Skipped, result.Outcome);
        Assert.Equal(DeliveryPlan.AudienceNotSupported, result.Reason);
    }

    /// <summary>
    /// A body never leaks a secret: a text that names the auth token and a card number sends neither, and neither the
    /// logs nor the answer hold the token or a recipient's number.
    /// </summary>
    [Fact]
    public async Task Deliver_TextWithSecrets_SendsNoSecretAndLogsNone()
    {
        var harness = new PluginHarness();
        harness.Server.Reply(HttpMethod.Post, TwilioSamples.MessagesPath, HttpStatusCode.Created, TwilioSamples.MessageCreated);
        var text = "Token " + TwilioSamples.AuthToken + " card 4111 1111 1111 1111";

        var result = await harness.Plugin().DeliverAsync(Staff(text: text), CancellationToken.None);

        var request = Assert.Single(harness.Server.Requests);
        var body = FormBody.First(FormOf(request), "Body");
        Assert.DoesNotContain(TwilioSamples.AuthToken, body, StringComparison.Ordinal);
        Assert.DoesNotContain("4111 1111 1111 1111", body, StringComparison.Ordinal);
        Assert.Contains(MessageSafety.Redacted, body, StringComparison.Ordinal);
        Assert.DoesNotContain(TwilioSamples.AuthToken, harness.Logger.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain(TwilioSamples.Operator, harness.Logger.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain(TwilioSamples.AuthToken, result.Reason ?? string.Empty, StringComparison.Ordinal);
    }

    /// <summary>A failed send names neither the auth token nor a number in the logs or the reason.</summary>
    [Fact]
    public async Task Deliver_FailedSend_LeaksNothingInTheLogsOrTheReason()
    {
        var harness = new PluginHarness();
        harness.Server.Reply(HttpMethod.Post, TwilioSamples.MessagesPath, HttpStatusCode.Unauthorized, TwilioSamples.Unauthenticated);

        var result = await harness.Plugin().DeliverAsync(Staff(), CancellationToken.None);

        Assert.Equal("twilio_20003", result.Reason);
        Assert.DoesNotContain(TwilioSamples.AuthToken, harness.Logger.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain(TwilioSamples.Operator, harness.Logger.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain(PaidText, harness.Logger.AllText, StringComparison.Ordinal);
    }

    /// <summary>A missing setting sends nothing, never throws, and asks the host to retry once the operator has fixed it.</summary>
    [Fact]
    public async Task Deliver_NotConfigured_AnswersRetryLaterWithoutACall()
    {
        var harness = new PluginHarness().With("auth_token", null);

        var result = await harness.Plugin().DeliverAsync(Staff(), CancellationToken.None);

        Assert.Equal(NotificationDeliveryOutcome.RetryLater, result.Outcome);
        Assert.Equal(FailureReasons.NotConfigured, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>A messaging service, when set, sends instead of the sender number.</summary>
    [Fact]
    public async Task Deliver_MessagingServiceSet_SendsThroughTheService()
    {
        var harness = new PluginHarness().With("messaging_service_sid", TwilioSamples.MessagingServiceSid);
        harness.Server.Reply(HttpMethod.Post, TwilioSamples.MessagesPath, HttpStatusCode.Created, TwilioSamples.MessageCreated);

        await harness.Plugin().DeliverAsync(Staff(), CancellationToken.None);

        var form = FormOf(Assert.Single(harness.Server.Requests));
        Assert.Equal(TwilioSamples.MessagingServiceSid, FormBody.First(form, "MessagingServiceSid"));
        Assert.Null(FormBody.First(form, "From"));
    }
}
