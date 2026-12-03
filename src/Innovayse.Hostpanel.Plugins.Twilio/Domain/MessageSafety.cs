using System.Text;
using System.Text.RegularExpressions;

namespace Innovayse.Hostpanel.Plugins.Twilio.Domain;

/// <summary>
/// The last check on a message before it leaves: a credential of the plugin is replaced, a run of digits that is a
/// valid card number is replaced, and the text is cut to the length Twilio accepts. A template is written by an
/// operator, so it is not trusted to be free of either.
/// </summary>
public static class MessageSafety
{
    /// <summary>The longest body Twilio accepts for one message, in characters.</summary>
    public const int MaxBodyLength = 1600;

    /// <summary>What a removed value is replaced with.</summary>
    public const string Redacted = "[redacted]";

    /// <summary>The shortest secret that is looked for; a shorter value would redact ordinary words.</summary>
    private const int MinSecretLength = 8;

    /// <summary>The fewest digits of a card number.</summary>
    private const int MinCardDigits = 13;

    /// <summary>The most digits of a card number.</summary>
    private const int MaxCardDigits = 19;

    /// <summary>A run of 13 to 19 digits, optionally grouped by single spaces or hyphens.</summary>
    private static readonly Regex DigitRun = new(
        @"(?<![0-9])[0-9](?:[ -]?[0-9]){12,18}(?![0-9])", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(200));

    /// <summary>Cleans a message body.</summary>
    /// <param name="body">The rendered body.</param>
    /// <param name="secrets">The credentials that must never be sent; blank and short values are ignored.</param>
    /// <returns>The body without a secret or a card number, at most <see cref="MaxBodyLength"/> characters.</returns>
    public static string Clean(string body, IEnumerable<string?> secrets)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(secrets);

        var text = body;
        foreach (var secret in secrets)
        {
            if (secret is { Length: >= MinSecretLength })
            {
                text = text.Replace(secret, Redacted, StringComparison.Ordinal);
            }
        }

        text = DigitRun.Replace(text, match => IsCardNumber(match.Value) ? Redacted : match.Value);
        return text.Length <= MaxBodyLength ? text : text[..MaxBodyLength];
    }

    /// <summary>Tells whether a run of digits is a card number: 13 to 19 digits that pass the Luhn check.</summary>
    /// <param name="run">The digits, possibly grouped by spaces or hyphens.</param>
    /// <returns><see langword="true"/> for a card number.</returns>
    private static bool IsCardNumber(string run)
    {
        var digits = new StringBuilder(run.Length);
        foreach (var character in run)
        {
            if (char.IsAsciiDigit(character))
            {
                digits.Append(character);
            }
        }

        if (digits.Length is < MinCardDigits or > MaxCardDigits)
        {
            return false;
        }

        var sum = 0;
        var doubled = false;
        for (var index = digits.Length - 1; index >= 0; index--)
        {
            var value = digits[index] - '0';
            if (doubled)
            {
                value *= 2;
                if (value > 9)
                {
                    value -= 9;
                }
            }

            sum += value;
            doubled = !doubled;
        }

        return sum % 10 == 0;
    }
}
