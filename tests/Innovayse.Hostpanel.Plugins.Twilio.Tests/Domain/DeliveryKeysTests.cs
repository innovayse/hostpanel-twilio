using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Twilio.Domain;

namespace Innovayse.Hostpanel.Plugins.Twilio.Tests.Domain;

/// <summary>The store keys of a delivery.</summary>
public sealed class DeliveryKeysTests
{
    /// <summary>Every key fits the store's rules and holds no phone number, whatever the event id.</summary>
    [Fact]
    public void Keys_AreValidStoreKeysWithoutTheNumber()
    {
        var eventId = new string('e', 128);
        var keys = new[]
        {
            DeliveryKeys.Done(eventId, "+15005550006"),
            DeliveryKeys.Lock(eventId, "+15005550006"),
        };

        Assert.All(keys, key => Assert.True(PluginStoreKeys.IsValidKey(key), key));
        Assert.All(keys, key => Assert.DoesNotContain("5005550006", key, StringComparison.Ordinal));
    }

    /// <summary>Another recipient or another event gives another key.</summary>
    [Fact]
    public void Done_DiffersPerEventAndRecipient()
    {
        var key = DeliveryKeys.Done("e1", "+15005550001");

        Assert.NotEqual(key, DeliveryKeys.Done("e1", "+15005550002"));
        Assert.NotEqual(key, DeliveryKeys.Done("e2", "+15005550001"));
        Assert.Equal(key, DeliveryKeys.Done("e1", "+15005550001"));
    }
}
