using System.Net;
using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Twilio.Application;
using Innovayse.Hostpanel.Plugins.Twilio.Domain;
using Innovayse.Hostpanel.Plugins.Twilio.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Twilio.Tests.Application;

/// <summary>The two routes: the admin's test message and Twilio's signed status callback.</summary>
public sealed class TwilioEndpointTests
{
    /// <summary>Builds a call.</summary>
    /// <param name="harness">The harness whose store the call carries.</param>
    /// <param name="area">The panel.</param>
    /// <param name="route">The route.</param>
    /// <param name="body">The body.</param>
    /// <param name="contentType">The media type of the body.</param>
    /// <param name="signature">The <c>X-Twilio-Signature</c> header, or <see langword="null"/> for none.</param>
    /// <returns>The call.</returns>
    private static PluginCall Call(
        PluginHarness harness, PluginArea area, string route, string body, string contentType, string? signature = null)
    {
        var headers = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
        if (signature is not null)
        {
            headers["x-twilio-signature"] = [signature];
        }

        return new PluginCall
        {
            Area = area,
            Method = PluginRouteMethod.Post,
            Route = route,
            Language = "en",
            Caller = new PluginCaller { UserRef = "admin" },
            Host = new PlainHostApi(),
            Store = harness.Store,
            Headers = headers,
            Body = Encoding.UTF8.GetBytes(body),
            ContentType = contentType,
        };
    }

    /// <summary>The form of a delivered status callback, as Twilio posts it.</summary>
    /// <param name="status">The message status.</param>
    /// <returns>The parameters.</returns>
    private static List<KeyValuePair<string, string>> StatusForm(string status)
    {
        return
        [
            new("AccountSid", TwilioSamples.AccountSid),
            new("ApiVersion", "2010-04-01"),
            new("From", TwilioSamples.FromNumber),
            new("MessageSid", TwilioSamples.MessageSid),
            new("MessageStatus", status),
            new("SmsSid", TwilioSamples.MessageSid),
            new("SmsStatus", status),
            new("To", TwilioSamples.Operator),
        ];
    }

    /// <summary>Encodes a form.</summary>
    /// <param name="form">The parameters.</param>
    /// <returns>The body text.</returns>
    private static string Encode(IEnumerable<KeyValuePair<string, string>> form)
    {
        return string.Join("&", form.Select(p => Uri.EscapeDataString(p.Key) + "=" + Uri.EscapeDataString(p.Value)));
    }

    /// <summary>The test message is sent to the number in the body and answered with the SID and the masked number.</summary>
    [Fact]
    public async Task Test_SendsATestMessageToTheGivenNumber()
    {
        var harness = new PluginHarness();
        harness.Server.Reply(HttpMethod.Post, TwilioSamples.MessagesPath, HttpStatusCode.Created, TwilioSamples.MessageCreated);

        var reply = await harness.Plugin().HandleAsync(
            Call(harness, PluginArea.Admin, TwilioNotificationPlugin.TestRoute, "{\"to\":\"" + TwilioSamples.Client + "\"}", "application/json"),
            CancellationToken.None);

        Assert.Equal(PluginReplyKind.Json, reply.Kind);
        var form = FormBody.Parse(Encoding.UTF8.GetBytes(Assert.Single(harness.Server.Requests).Body));
        Assert.Equal(TwilioSamples.Client, FormBody.First(form, "To"));
        Assert.Equal(TwilioNotifier.TestMessage, FormBody.First(form, "Body"));
    }

    /// <summary>Without a number in the body, the test message goes to the first operator number.</summary>
    [Fact]
    public async Task Test_WithoutANumber_SendsToTheFirstOperator()
    {
        var harness = new PluginHarness();
        harness.Server.Reply(HttpMethod.Post, TwilioSamples.MessagesPath, HttpStatusCode.Created, TwilioSamples.MessageCreated);

        await harness.Plugin().HandleAsync(
            Call(harness, PluginArea.Admin, TwilioNotificationPlugin.TestRoute, string.Empty, "application/json"),
            CancellationToken.None);

        var form = FormBody.Parse(Encoding.UTF8.GetBytes(Assert.Single(harness.Server.Requests).Body));
        Assert.Equal(TwilioSamples.Operator, FormBody.First(form, "To"));
    }

    /// <summary>A number that is not E.164 is refused before any call.</summary>
    [Fact]
    public async Task Test_InvalidNumber_IsRefusedWithoutACall()
    {
        var harness = new PluginHarness();

        var reply = await harness.Plugin().HandleAsync(
            Call(harness, PluginArea.Admin, TwilioNotificationPlugin.TestRoute, "{\"to\":\"0991234567\"}", "application/json"),
            CancellationToken.None);

        Assert.Equal(PluginReplyKind.Problem, reply.Kind);
        Assert.Equal("invalid_number", reply.Code);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>Refused credentials are answered as a problem that holds no credential.</summary>
    [Fact]
    public async Task Test_RefusedCredentials_AnswersAProblemWithoutSecrets()
    {
        var harness = new PluginHarness();
        harness.Server.Reply(HttpMethod.Post, TwilioSamples.MessagesPath, HttpStatusCode.Unauthorized, TwilioSamples.Unauthenticated);

        var reply = await harness.Plugin().HandleAsync(
            Call(harness, PluginArea.Admin, TwilioNotificationPlugin.TestRoute, string.Empty, "application/json"),
            CancellationToken.None);

        Assert.Equal("twilio_refused", reply.Code);
        Assert.DoesNotContain(TwilioSamples.AuthToken, reply.Detail ?? string.Empty, StringComparison.Ordinal);
        Assert.DoesNotContain(TwilioSamples.AccountSid, reply.Detail ?? string.Empty, StringComparison.Ordinal);
    }

    /// <summary>A status callback signed by the account is accepted with an empty 200.</summary>
    [Fact]
    public async Task Status_SignedCallback_IsAccepted()
    {
        var harness = new PluginHarness();
        var form = StatusForm("delivered");
        var signature = TwilioSignature.Compute(TwilioSamples.CallbackUrl, form, TwilioSamples.AuthToken);

        var reply = await harness.Plugin().HandleAsync(
            Call(harness, PluginArea.Callback, TwilioNotificationPlugin.StatusRoute, Encode(form), "application/x-www-form-urlencoded", signature),
            CancellationToken.None);

        Assert.Equal(200, reply.Status);
        Assert.Contains(harness.Logger.Entries, e => e.Message.Contains(TwilioSamples.MessageSid, StringComparison.Ordinal));
        Assert.DoesNotContain(TwilioSamples.Operator, harness.Logger.AllText, StringComparison.Ordinal);
    }

    /// <summary>A callback whose body was changed after signing is refused with 403.</summary>
    [Fact]
    public async Task Status_TamperedCallback_IsRefused()
    {
        var harness = new PluginHarness();
        var signature = TwilioSignature.Compute(TwilioSamples.CallbackUrl, StatusForm("failed"), TwilioSamples.AuthToken);

        var reply = await harness.Plugin().HandleAsync(
            Call(harness, PluginArea.Callback, TwilioNotificationPlugin.StatusRoute, Encode(StatusForm("delivered")), "application/x-www-form-urlencoded", signature),
            CancellationToken.None);

        Assert.Equal(403, reply.Status);
    }

    /// <summary>A callback without a signature is refused with 403.</summary>
    [Fact]
    public async Task Status_UnsignedCallback_IsRefused()
    {
        var harness = new PluginHarness();

        var reply = await harness.Plugin().HandleAsync(
            Call(harness, PluginArea.Callback, TwilioNotificationPlugin.StatusRoute, Encode(StatusForm("delivered")), "application/x-www-form-urlencoded"),
            CancellationToken.None);

        Assert.Equal(403, reply.Status);
    }

    /// <summary>Without a configured callback URL every callback is refused, because nothing can be verified.</summary>
    [Fact]
    public async Task Status_NoCallbackUrl_RefusesEveryCallback()
    {
        var harness = new PluginHarness().With("status_callback_url", null);
        var form = StatusForm("delivered");
        var signature = TwilioSignature.Compute(TwilioSamples.CallbackUrl, form, TwilioSamples.AuthToken);

        var reply = await harness.Plugin().HandleAsync(
            Call(harness, PluginArea.Callback, TwilioNotificationPlugin.StatusRoute, Encode(form), "application/x-www-form-urlencoded", signature),
            CancellationToken.None);

        Assert.Equal(403, reply.Status);
    }

    /// <summary>A callback with a valid signature that names another account is refused with 403.</summary>
    [Fact]
    public async Task Status_SignedForAnotherAccount_IsRefused()
    {
        var harness = new PluginHarness();
        var form = StatusForm("delivered");
        form[0] = new("AccountSid", "AC" + new string('f', 32));
        var signature = TwilioSignature.Compute(TwilioSamples.CallbackUrl, form, TwilioSamples.AuthToken);

        var reply = await harness.Plugin().HandleAsync(
            Call(harness, PluginArea.Callback, TwilioNotificationPlugin.StatusRoute, Encode(form), "application/x-www-form-urlencoded", signature),
            CancellationToken.None);

        Assert.Equal(403, reply.Status);
    }

    /// <summary>A route the plugin does not serve is answered 404.</summary>
    [Fact]
    public async Task Handle_UnknownRoute_IsNotFound()
    {
        var harness = new PluginHarness();

        var reply = await harness.Plugin().HandleAsync(
            Call(harness, PluginArea.Client, "/anything", string.Empty, "application/json"),
            CancellationToken.None);

        Assert.Equal(404, reply.Status);
    }
}
