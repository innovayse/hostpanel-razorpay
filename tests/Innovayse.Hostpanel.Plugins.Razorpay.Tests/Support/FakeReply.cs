using System.Net;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Tests.Support;

/// <summary>One canned answer of the fake Razorpay.</summary>
/// <param name="Status">The HTTP status to answer.</param>
/// <param name="Body">The JSON body to answer.</param>
/// <param name="Fault">The exception to throw instead of answering, or <see langword="null"/> to answer.</param>
internal sealed record FakeReply(HttpStatusCode Status, string Body, Exception? Fault = null);
