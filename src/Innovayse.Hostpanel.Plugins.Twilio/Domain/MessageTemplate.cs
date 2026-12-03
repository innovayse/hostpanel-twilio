using System.Text.RegularExpressions;

namespace Innovayse.Hostpanel.Plugins.Twilio.Domain;

/// <summary>
/// Renders a message from a template the operator wrote. Only three tokens exist: <c>{text}</c> (the message the host
/// wrote in its own language), <c>{number}</c> (the order, invoice or ticket number) and <c>{link}</c> (the admin panel
/// link of a staff message). Every token is replaced in one pass, so a value that itself holds a token is never replaced
/// again.
/// </summary>
public static class MessageTemplate
{
    /// <summary>The token of the host's message text.</summary>
    public const string TextToken = "{text}";

    /// <summary>The token of the record number.</summary>
    public const string NumberToken = "{number}";

    /// <summary>The token of the admin panel link.</summary>
    public const string LinkToken = "{link}";

    /// <summary>The template of a staff message when the setting is blank.</summary>
    public const string DefaultOperator = "{text} {link}";

    /// <summary>The template of a client message when the setting is blank.</summary>
    public const string DefaultClient = "{text}";

    /// <summary>Any of the three tokens.</summary>
    private static readonly Regex Token = new(
        @"\{(?:text|number|link)\}", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));

    /// <summary>Renders a template.</summary>
    /// <param name="template">The template; blank renders <paramref name="fallback"/>.</param>
    /// <param name="fallback">The template used when <paramref name="template"/> is blank.</param>
    /// <param name="text">The value of <c>{text}</c>; also the whole message when the template renders to nothing.</param>
    /// <param name="number">The value of <c>{number}</c>, or <see langword="null"/> for none.</param>
    /// <param name="link">The value of <c>{link}</c>, or <see langword="null"/> for none.</param>
    /// <returns>The rendered text, trimmed.</returns>
    public static string Render(string? template, string fallback, string text, string? number, string? link)
    {
        ArgumentNullException.ThrowIfNull(fallback);
        ArgumentNullException.ThrowIfNull(text);

        var source = string.IsNullOrWhiteSpace(template) ? fallback : template;
        var rendered = Token.Replace(source, match => ValueOf(match.Value, text, number, link)).Trim();

        // A template made only of tokens that have no value would send an empty message, which Twilio refuses.
        return rendered.Length == 0 ? text : rendered;
    }

    /// <summary>Gives the value of one token.</summary>
    /// <param name="token">The token as written in the template.</param>
    /// <param name="text">The value of <c>{text}</c>.</param>
    /// <param name="number">The value of <c>{number}</c>, or <see langword="null"/>.</param>
    /// <param name="link">The value of <c>{link}</c>, or <see langword="null"/>.</param>
    /// <returns>The value; empty for a token without one.</returns>
    private static string ValueOf(string token, string text, string? number, string? link)
    {
        return token switch
        {
            TextToken => text,
            NumberToken => number ?? string.Empty,
            LinkToken => link ?? string.Empty,
            _ => throw new InvalidOperationException("The pattern matched a token the template does not define."),
        };
    }
}
