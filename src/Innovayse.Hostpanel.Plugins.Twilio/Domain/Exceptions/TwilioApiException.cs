using Innovayse.Hostpanel.Plugins.Twilio.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Twilio.Domain.Exceptions;

/// <summary>
/// A call to Twilio that did not succeed. The message is built from fixed words, the HTTP status and Twilio's numeric
/// error code only: it never holds a credential, a phone number, a message body or a Twilio response body.
/// </summary>
public sealed class TwilioApiException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="TwilioApiException"/> class.</summary>
    /// <param name="operation">The operation that failed, a fixed word such as <c>send message</c>.</param>
    /// <param name="kind">Why it failed.</param>
    /// <param name="httpStatus">The HTTP status Twilio answered, or <see langword="null"/> when there was no answer.</param>
    /// <param name="errorCode">Twilio's numeric error code, or <see langword="null"/> when it gave none.</param>
    /// <param name="retryAfter">How long Twilio asked to wait before the next request, or <see langword="null"/>.</param>
    public TwilioApiException(
        string operation, TwilioFailureKind kind, int? httpStatus = null, int? errorCode = null, TimeSpan? retryAfter = null)
        : base(Describe(operation, kind, httpStatus, errorCode))
    {
        Operation = operation;
        Kind = kind;
        HttpStatus = httpStatus;
        ErrorCode = errorCode;
        RetryAfter = retryAfter;
    }

    /// <summary>Gets the operation that failed.</summary>
    public string Operation { get; }

    /// <summary>Gets why the call failed.</summary>
    public TwilioFailureKind Kind { get; }

    /// <summary>Gets the HTTP status Twilio answered, or <see langword="null"/> when there was no answer.</summary>
    public int? HttpStatus { get; }

    /// <summary>Gets Twilio's numeric error code, or <see langword="null"/> when it gave none.</summary>
    public int? ErrorCode { get; }

    /// <summary>Gets how long Twilio asked to wait before the next request, or <see langword="null"/>.</summary>
    public TimeSpan? RetryAfter { get; }

    /// <summary>Gets a value indicating whether sending the same request again later cannot deliver a message twice.</summary>
    public bool IsRetryable => Kind is TwilioFailureKind.RateLimited or TwilioFailureKind.Unavailable;

    /// <summary>Builds the fixed message of a failure.</summary>
    /// <param name="operation">The operation that failed.</param>
    /// <param name="kind">Why it failed.</param>
    /// <param name="httpStatus">The HTTP status, or <see langword="null"/>.</param>
    /// <param name="errorCode">Twilio's error code, or <see langword="null"/>.</param>
    /// <returns>The message.</returns>
    private static string Describe(string operation, TwilioFailureKind kind, int? httpStatus, int? errorCode)
    {
        var status = httpStatus is null ? "no answer" : $"HTTP {httpStatus}";
        var code = errorCode is null ? string.Empty : $", Twilio error {errorCode}";
        return $"Twilio {operation} failed ({kind}, {status}{code}).";
    }
}
