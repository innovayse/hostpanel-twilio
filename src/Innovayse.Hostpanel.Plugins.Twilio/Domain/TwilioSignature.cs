using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Twilio.Domain;

/// <summary>
/// Checks the <c>X-Twilio-Signature</c> header of a request Twilio sends, as Twilio documents it: the full URL Twilio
/// called, followed by every POST parameter sorted by name with its value appended directly to the name, signed with
/// HMAC-SHA1 keyed by the account's auth token and written in base64. The URL is the one configured in the plugin,
/// never one read from the request, so a sender cannot choose what is signed. Only the form encoded variant is
/// implemented: a status callback of a message is a form post, while Twilio signs a JSON body through a
/// <c>bodySHA256</c> query parameter, which this plugin never receives.
/// </summary>
public static class TwilioSignature
{
    /// <summary>The name of the header that carries the signature.</summary>
    public const string HeaderName = "X-Twilio-Signature";

    /// <summary>Computes the signature of a request.</summary>
    /// <param name="url">The full URL Twilio called, query included.</param>
    /// <param name="parameters">The POST parameters.</param>
    /// <param name="authToken">The auth token of the account.</param>
    /// <returns>The base64 signature.</returns>
    public static string Compute(string url, IEnumerable<KeyValuePair<string, string>> parameters, string authToken)
    {
        ArgumentNullException.ThrowIfNull(url);
        ArgumentNullException.ThrowIfNull(parameters);
        ArgumentException.ThrowIfNullOrEmpty(authToken);

        var data = new StringBuilder(url);
        foreach (var (name, value) in parameters
            .OrderBy(p => p.Key, StringComparer.Ordinal)
            .ThenBy(p => p.Value, StringComparer.Ordinal))
        {
            data.Append(name).Append(value);
        }

        var hash = HMACSHA1.HashData(Encoding.UTF8.GetBytes(authToken), Encoding.UTF8.GetBytes(data.ToString()));
        return Convert.ToBase64String(hash);
    }

    /// <summary>Tells whether a request is signed by the account.</summary>
    /// <param name="header">The value of the signature header; may be <see langword="null"/>.</param>
    /// <param name="url">The configured URL of the callback; blank never validates.</param>
    /// <param name="parameters">The POST parameters as received.</param>
    /// <param name="authToken">The auth token of the account; blank never validates.</param>
    /// <returns><see langword="true"/> when the header equals the signature, compared in constant time.</returns>
    public static bool IsValid(
        string? header, string? url, IEnumerable<KeyValuePair<string, string>> parameters, string? authToken)
    {
        if (string.IsNullOrWhiteSpace(header) || string.IsNullOrWhiteSpace(url) || string.IsNullOrEmpty(authToken))
        {
            return false;
        }

        var expected = Encoding.UTF8.GetBytes(Compute(url, parameters, authToken));
        var actual = Encoding.UTF8.GetBytes(header.Trim());
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }
}
