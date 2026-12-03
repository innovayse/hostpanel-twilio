using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Twilio.Domain;

/// <summary>
/// The plugin store keys of a delivery. A key names an event and a recipient by a hash, so it fits the store's key rules
/// whatever the event id, and the store never holds a phone number.
/// </summary>
public static class DeliveryKeys
{
    /// <summary>How many hex characters of the hash a key keeps (160 bits).</summary>
    private const int HashLength = 40;

    /// <summary>Gives the key that marks a recipient of an event as settled: sent, or failed for good.</summary>
    /// <param name="eventId">The event id.</param>
    /// <param name="recipient">The recipient's number.</param>
    /// <returns>The key.</returns>
    public static string Done(string eventId, string recipient)
    {
        return "done:" + Hash(eventId, recipient);
    }

    /// <summary>Gives the key a delivery holds while it sends to a recipient of an event.</summary>
    /// <param name="eventId">The event id.</param>
    /// <param name="recipient">The recipient's number.</param>
    /// <returns>The key.</returns>
    public static string Lock(string eventId, string recipient)
    {
        return "lock:" + Hash(eventId, recipient);
    }

    /// <summary>Gives the key that holds the last status Twilio reported for a message.</summary>
    /// <param name="messageSid">The message SID.</param>
    /// <returns>The key.</returns>
    public static string Status(string messageSid)
    {
        return "status:" + messageSid;
    }

    /// <summary>Hashes an event id and a recipient together.</summary>
    /// <param name="eventId">The event id.</param>
    /// <param name="recipient">The recipient's number.</param>
    /// <returns>The first <see cref="HashLength"/> lower case hex characters of the SHA-256.</returns>
    private static string Hash(string eventId, string recipient)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(eventId + "\n" + recipient));
        return Convert.ToHexString(bytes).ToLowerInvariant()[..HashLength];
    }
}
