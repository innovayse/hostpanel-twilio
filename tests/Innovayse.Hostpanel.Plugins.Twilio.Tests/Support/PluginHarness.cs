using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Twilio.Application;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.Twilio.Tests.Support;

/// <summary>
/// The plugin wired to the stub Twilio server, an in memory store, a capturing logger and a clock the test moves.
/// The settings are valid by default; a test overrides one with <see cref="With"/>.
/// </summary>
internal sealed class PluginHarness
{
    /// <summary>The settings, by key without the <c>integration:twilio:</c> prefix.</summary>
    private readonly Dictionary<string, string?> _settings = new()
    {
        ["account_sid"] = TwilioSamples.AccountSid,
        ["auth_token"] = TwilioSamples.AuthToken,
        ["from_number"] = TwilioSamples.FromNumber,
        ["operator_numbers"] = TwilioSamples.Operator,
        ["status_callback_url"] = TwilioSamples.CallbackUrl,
    };

    /// <summary>Gets the stub Twilio server.</summary>
    public StubHttpServer Server { get; } = new();

    /// <summary>Gets the plugin store the idempotency markers live in.</summary>
    public InMemoryPluginStore Store { get; } = new();

    /// <summary>Gets the logger the plugin writes to.</summary>
    public CapturingLogger<TwilioNotificationPlugin> Logger { get; } = new();

    /// <summary>Gets the clock the back off waits on.</summary>
    public FakeTimeProvider Time { get; } = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));

    /// <summary>Changes one setting.</summary>
    /// <param name="key">The setting key.</param>
    /// <param name="value">The value, or <see langword="null"/> to remove it.</param>
    /// <returns>This harness.</returns>
    public PluginHarness With(string key, string? value)
    {
        _settings[key] = value;
        return this;
    }

    /// <summary>Builds the plugin on the current settings.</summary>
    /// <returns>The plugin.</returns>
    public TwilioNotificationPlugin Plugin()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(_settings.Select(s => new KeyValuePair<string, string?>("integration:twilio:" + s.Key, s.Value)))
            .Build();
        return new TwilioNotificationPlugin(configuration, Logger, new HttpClient(Server), Time, Store);
    }

    /// <summary>Runs an action whose back off waits on the fake clock, moving the clock until the action ends.</summary>
    /// <typeparam name="T">The result type.</typeparam>
    /// <param name="action">The action.</param>
    /// <returns>The result of the action.</returns>
    public async Task<T> RunAsync<T>(Func<Task<T>> action)
    {
        var task = action();
        for (var step = 0; step < 600 && !task.IsCompleted; step++)
        {
            await Task.Delay(1);
            Time.Advance(TimeSpan.FromSeconds(1));
        }

        return await task;
    }
}
