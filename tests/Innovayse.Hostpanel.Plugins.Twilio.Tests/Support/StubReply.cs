using System.Net;

namespace Innovayse.Hostpanel.Plugins.Twilio.Tests.Support;

/// <summary>One canned answer of the stub Twilio server.</summary>
/// <param name="Status">The HTTP status to answer.</param>
/// <param name="Body">The JSON body to answer.</param>
/// <param name="Throws">An exception to throw instead of answering, standing for a broken connection; <see langword="null"/> to answer.</param>
/// <param name="RetryAfterSeconds">The <c>Retry-After</c> header in seconds, or <see langword="null"/> for none.</param>
internal sealed record StubReply(HttpStatusCode Status, string Body, Exception? Throws = null, int? RetryAfterSeconds = null);
