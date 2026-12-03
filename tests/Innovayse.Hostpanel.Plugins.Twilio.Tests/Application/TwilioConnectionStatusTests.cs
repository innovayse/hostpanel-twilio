using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Twilio.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Twilio.Tests.Application;

/// <summary>The Test Connection check: it reads the account and sends no message.</summary>
public sealed class TwilioConnectionStatusTests
{
    /// <summary>An active account is healthy, the call is authenticated with basic auth, and no message is sent.</summary>
    [Fact]
    public async Task Status_ActiveAccount_IsHealthy()
    {
        var harness = new PluginHarness();
        harness.Server.Reply(HttpMethod.Get, TwilioSamples.AccountPath, HttpStatusCode.OK, TwilioSamples.ActiveAccount);

        var report = await harness.Plugin().GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Healthy, report.Health);
        var request = Assert.Single(harness.Server.Requests);
        var expected = "Basic " + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(TwilioSamples.AccountSid + ":" + TwilioSamples.AuthToken));
        Assert.Equal(expected, request.Headers["Authorization"]);
        Assert.DoesNotContain(TwilioSamples.AuthToken, report.Detail ?? string.Empty, StringComparison.Ordinal);
    }

    /// <summary>A suspended account is degraded.</summary>
    [Fact]
    public async Task Status_SuspendedAccount_IsDegraded()
    {
        var harness = new PluginHarness();
        harness.Server.Reply(HttpMethod.Get, TwilioSamples.AccountPath, HttpStatusCode.OK, TwilioSamples.SuspendedAccount);

        var report = await harness.Plugin().GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Degraded, report.Health);
    }

    /// <summary>Refused credentials are unavailable, and the detail holds no credential.</summary>
    [Fact]
    public async Task Status_RefusedCredentials_IsUnavailable()
    {
        var harness = new PluginHarness();
        harness.Server.Reply(HttpMethod.Get, TwilioSamples.AccountPath, HttpStatusCode.Unauthorized, TwilioSamples.Unauthenticated);

        var report = await harness.Plugin().GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.DoesNotContain(TwilioSamples.AuthToken, report.Detail ?? string.Empty, StringComparison.Ordinal);
    }

    /// <summary>A malformed account SID is unavailable before any call, and the detail does not echo the value.</summary>
    [Fact]
    public async Task Status_MalformedAccountSid_IsUnavailableWithoutACall()
    {
        var harness = new PluginHarness().With("account_sid", "not-a-sid-value");

        var report = await harness.Plugin().GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.DoesNotContain("not-a-sid-value", report.Detail ?? string.Empty, StringComparison.Ordinal);
        Assert.Empty(harness.Server.Requests);
    }
}
