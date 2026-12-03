using System.Text;

namespace Innovayse.Hostpanel.Plugins.Twilio.Domain;

/// <summary>Reads an <c>application/x-www-form-urlencoded</c> body, the form Twilio posts a status callback in.</summary>
public static class FormBody
{
    /// <summary>Reads the parameters of a body.</summary>
    /// <param name="body">The raw body, already within the host's size cap.</param>
    /// <returns>The parameters in the order written; a repeated name keeps every value.</returns>
    public static IReadOnlyList<KeyValuePair<string, string>> Parse(ReadOnlySpan<byte> body)
    {
        var parameters = new List<KeyValuePair<string, string>>();
        foreach (var pair in Encoding.UTF8.GetString(body).Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var sign = pair.IndexOf('=');
            var name = sign < 0 ? pair : pair[..sign];
            var value = sign < 0 ? string.Empty : pair[(sign + 1)..];
            parameters.Add(new KeyValuePair<string, string>(Decode(name), Decode(value)));
        }

        return parameters;
    }

    /// <summary>Gives the first value of a parameter.</summary>
    /// <param name="parameters">The parameters.</param>
    /// <param name="name">The parameter name, compared exactly.</param>
    /// <returns>The value, or <see langword="null"/> when the parameter is missing.</returns>
    public static string? First(IEnumerable<KeyValuePair<string, string>> parameters, string name)
    {
        foreach (var (key, value) in parameters)
        {
            if (string.Equals(key, name, StringComparison.Ordinal))
            {
                return value;
            }
        }

        return null;
    }

    /// <summary>Decodes one form component: a plus is a space, then percent escapes are decoded.</summary>
    /// <param name="component">The encoded component.</param>
    /// <returns>The decoded text.</returns>
    private static string Decode(string component)
    {
        return Uri.UnescapeDataString(component.Replace('+', ' '));
    }
}
