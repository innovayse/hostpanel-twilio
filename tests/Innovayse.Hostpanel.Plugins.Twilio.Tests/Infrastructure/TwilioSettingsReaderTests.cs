using Innovayse.Hostpanel.Plugins.Twilio.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Twilio.Tests.Support;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Hostpanel.Plugins.Twilio.Tests.Infrastructure;

/// <summary>Reading and checking the settings.</summary>
public sealed class TwilioSettingsReaderTests
{
    /// <summary>Builds a reader on valid settings with some changed.</summary>
    /// <param name="changes">The settings to change; a <see langword="null"/> value removes one.</param>
    /// <returns>The reader.</returns>
    private static TwilioSettingsReader Reader(params (string Key, string? Value)[] changes)
    {
        var settings = new Dictionary<string, string?>
        {
            ["account_sid"] = TwilioSamples.AccountSid,
            ["auth_token"] = TwilioSamples.AuthToken,
            ["from_number"] = TwilioSamples.FromNumber,
            ["operator_numbers"] = TwilioSamples.Operator,
        };
        foreach (var (key, value) in changes)
        {
            settings[key] = value;
        }

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(s => new KeyValuePair<string, string?>("integration:twilio:" + s.Key, s.Value)))
            .Build();
        return new TwilioSettingsReader(configuration);
    }

    /// <summary>Valid settings read; client messages are off and the templates are blank by default.</summary>
    [Fact]
    public void Read_ValidSettings_UseTheDefaults()
    {
        var client = Reader().ReadClient();
        var notifications = Reader().ReadNotifications();

        Assert.Equal(TwilioSamples.FromNumber, client.FromNumber);
        Assert.Null(client.MessagingServiceSid);
        Assert.False(notifications.NotifyClients);
        Assert.Equal(new[] { TwilioSamples.Operator }, notifications.OperatorNumbers);
        Assert.Null(notifications.OperatorTemplate);
        Assert.Null(notifications.ClientTemplate);
    }

    /// <summary>A malformed credential or sender fails with a message that names the setting and not the value.</summary>
    /// <param name="key">The setting.</param>
    /// <param name="value">The bad value.</param>
    [Theory]
    [InlineData("account_sid", "ACnot-a-real-sid-value")]
    [InlineData("auth_token", null)]
    [InlineData("from_number", "0991234567")]
    [InlineData("messaging_service_sid", "MGshort-value")]
    public void ReadClient_BadValue_FailsWithoutEchoingIt(string key, string? value)
    {
        var ex = Assert.Throws<InvalidOperationException>(() => Reader((key, value)).ReadClient());

        if (value is not null)
        {
            Assert.DoesNotContain(value, ex.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>Neither a sender number nor a messaging service is a failure.</summary>
    [Fact]
    public void ReadClient_NoSender_Fails()
    {
        Assert.Throws<InvalidOperationException>(() => Reader(("from_number", null)).ReadClient());
    }

    /// <summary>A switch that is not true or false fails, and one that is true is read.</summary>
    [Fact]
    public void ReadNotifications_Switches()
    {
        Assert.Throws<InvalidOperationException>(() => Reader(("notify_clients", "yes")).ReadNotifications());
        Assert.True(Reader(("notify_clients", "true")).ReadNotifications().NotifyClients);
    }

    /// <summary>An operator number that is not E.164 fails, and a list is read in order without duplicates.</summary>
    [Fact]
    public void ReadNotifications_OperatorNumbers()
    {
        Assert.Throws<InvalidOperationException>(() => Reader(("operator_numbers", "0991234567")).ReadNotifications());
        Assert.Equal(
            new[] { TwilioSamples.Operator, TwilioSamples.SecondOperator },
            Reader(("operator_numbers", TwilioSamples.Operator + ", " + TwilioSamples.SecondOperator + "," + TwilioSamples.Operator))
                .ReadNotifications().OperatorNumbers);
    }

    /// <summary>A status callback URL that is not https is refused.</summary>
    [Fact]
    public void ReadClient_PlainHttpCallback_Fails()
    {
        Assert.Throws<InvalidOperationException>(() => Reader(("status_callback_url", "http://panel.example.com/cb")).ReadClient());
    }

    /// <summary>Twilio does not accept an underscore in the host name of a status callback URL, so the setting refuses it.</summary>
    [Fact]
    public void ReadClient_CallbackHostWithUnderscore_Fails()
    {
        Assert.Throws<InvalidOperationException>(() => Reader(("status_callback_url", "https://my_panel.example.com/cb")).ReadClient());
    }
}
