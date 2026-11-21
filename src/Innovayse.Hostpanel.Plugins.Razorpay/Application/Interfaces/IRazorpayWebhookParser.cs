using Innovayse.Hostpanel.Plugins.Razorpay.Domain;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Application.Interfaces;

/// <summary>Reads the body of a Razorpay webhook. The application layer depends on this port, never on the JSON shapes
/// behind it.</summary>
internal interface IRazorpayWebhookParser
{
    /// <summary>Reads a webhook body.</summary>
    /// <param name="body">The raw request body.</param>
    /// <returns>The event, or <see langword="null"/> when the body is not a webhook that names a payment
    /// link.</returns>
    RazorpayWebhookEvent? Parse(ReadOnlySpan<byte> body);
}
