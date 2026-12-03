using System.Security.Cryptography;
using System.Text;
using Innovayse.Hostpanel.Plugins.Twilio.Domain;

namespace Innovayse.Hostpanel.Plugins.Twilio.Tests.Domain;

/// <summary>The <c>X-Twilio-Signature</c> check, as Twilio's webhook security guide describes it.</summary>
public sealed class TwilioSignatureTests
{
    /// <summary>The URL of the guide's example.</summary>
    private const string Url = "https://mycompany.com/myapp.php?foo=1&bar=2";

    /// <summary>A synthetic auth token.</summary>
    private const string Token = "12345";

    /// <summary>The POST parameters of the guide's example.</summary>
    private static readonly KeyValuePair<string, string>[] Parameters =
    [
        new("CallSid", "CA1234567890ABCDE"),
        new("Caller", "+12349013030"),
        new("Digits", "1234"),
        new("From", "+12349013030"),
        new("To", "+18005551212"),
    ];

    /// <summary>The signature is the base64 HMAC-SHA1 of the URL followed by the sorted names and values.</summary>
    [Fact]
    public void Compute_SignsTheUrlAndTheSortedParameters()
    {
        var shuffled = Parameters.Reverse().ToArray();
        var data = Url + "CallSidCA1234567890ABCDECaller+12349013030Digits1234From+12349013030To+18005551212";
        var expected = Convert.ToBase64String(HMACSHA1.HashData(Encoding.UTF8.GetBytes(Token), Encoding.UTF8.GetBytes(data)));

        Assert.Equal(expected, TwilioSignature.Compute(Url, shuffled, Token));
    }

    /// <summary>The computed signature validates.</summary>
    [Fact]
    public void IsValid_RightSignature_IsTrue()
    {
        Assert.True(TwilioSignature.IsValid(TwilioSignature.Compute(Url, Parameters, Token), Url, Parameters, Token));
    }

    /// <summary>A changed parameter, another URL, another token or a missing header does not validate.</summary>
    [Fact]
    public void IsValid_AnythingChanged_IsFalse()
    {
        var signature = TwilioSignature.Compute(Url, Parameters, Token);
        var changed = Parameters.Select(p => p.Key == "Digits" ? new KeyValuePair<string, string>("Digits", "9999") : p).ToArray();

        Assert.False(TwilioSignature.IsValid(signature, Url, changed, Token));
        Assert.False(TwilioSignature.IsValid(signature, "https://evil.example/myapp.php?foo=1&bar=2", Parameters, Token));
        Assert.False(TwilioSignature.IsValid(signature, Url, Parameters, "54321"));
        Assert.False(TwilioSignature.IsValid(null, Url, Parameters, Token));
        Assert.False(TwilioSignature.IsValid(signature, null, Parameters, Token));
        Assert.False(TwilioSignature.IsValid(signature, Url, Parameters, null));
    }

    /// <summary>A form body is decoded: a plus is a space and escapes are decoded.</summary>
    [Fact]
    public void FormBody_DecodesTheForm()
    {
        var form = FormBody.Parse(Encoding.UTF8.GetBytes("To=%2B15005550006&Body=Hello+world&Empty="));

        Assert.Equal("+15005550006", FormBody.First(form, "To"));
        Assert.Equal("Hello world", FormBody.First(form, "Body"));
        Assert.Equal(string.Empty, FormBody.First(form, "Empty"));
        Assert.Null(FormBody.First(form, "Missing"));
    }
}
