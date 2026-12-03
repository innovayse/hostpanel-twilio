using System.Text.RegularExpressions;

namespace Innovayse.Hostpanel.Plugins.Twilio.Domain;

/// <summary>
/// The rules of a phone number: every number the plugin sends to or from is E.164 (a plus, a non-zero country digit
/// and at most 15 digits in all), and a number written to a log is masked.
/// </summary>
public static class PhoneNumbers
{
    /// <summary>The leading digits a mask keeps after the plus.</summary>
    private const int VisibleHead = 2;

    /// <summary>The trailing digits a mask keeps.</summary>
    private const int VisibleTail = 2;

    /// <summary>What a mask writes for each hidden digit.</summary>
    private const char MaskCharacter = '*';

    /// <summary>What a mask writes for a text that is not a number.</summary>
    private const string InvalidPlaceholder = "(invalid number)";

    /// <summary>The characters a list of numbers in a setting may be separated by.</summary>
    private static readonly char[] ListSeparators = [',', ';', ' ', '\n', '\r', '\t'];

    /// <summary>An E.164 number: a plus, a digit from 1 to 9 and up to 14 more digits; <c>\z</c>, not <c>$</c>, so a trailing line feed is refused.</summary>
    private static readonly Regex E164 = new(
        @"^\+[1-9][0-9]{1,14}\z", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));

    /// <summary>Tells whether a text is an E.164 number.</summary>
    /// <param name="value">The text; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> for an E.164 number.</returns>
    public static bool IsE164(string? value)
    {
        return value is not null && E164.IsMatch(value);
    }

    /// <summary>Masks a number for a log line: the plus, two leading and two trailing digits stay, the rest is hidden.</summary>
    /// <param name="value">The number; may be <see langword="null"/> or not a number at all.</param>
    /// <returns>The masked number, or a fixed placeholder for anything that is not E.164.</returns>
    public static string Mask(string? value)
    {
        if (value is null || !IsE164(value))
        {
            return InvalidPlaceholder;
        }

        var digits = value.Length - 1;
        if (digits <= VisibleHead + VisibleTail)
        {
            return "+" + new string(MaskCharacter, digits);
        }

        return string.Concat(
            value.AsSpan(0, 1 + VisibleHead),
            new string(MaskCharacter, digits - VisibleHead - VisibleTail),
            value.AsSpan(value.Length - VisibleTail));
    }

    /// <summary>Reads a list of numbers from a setting, separated by commas, semicolons or white space.</summary>
    /// <param name="text">The setting text; blank reads as an empty list.</param>
    /// <param name="numbers">The distinct numbers in the order written; empty when the text is not valid.</param>
    /// <returns><see langword="true"/> when every entry is an E.164 number.</returns>
    public static bool TryParseList(string? text, out IReadOnlyList<string> numbers)
    {
        var found = new List<string>();
        foreach (var entry in (text ?? string.Empty).Split(ListSeparators, StringSplitOptions.RemoveEmptyEntries))
        {
            if (!IsE164(entry))
            {
                numbers = [];
                return false;
            }

            if (!found.Contains(entry, StringComparer.Ordinal))
            {
                found.Add(entry);
            }
        }

        numbers = found;
        return true;
    }
}
