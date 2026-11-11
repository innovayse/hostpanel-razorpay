using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.Razorpay.Domain;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure.Dtos;

/// <summary>One entry of the <c>payments</c> list of a payment link.</summary>
/// <param name="PaymentId">The Razorpay payment id.</param>
/// <param name="Status">The payment status word, for example <c>captured</c>.</param>
/// <param name="Amount">The amount of the payment in minor units.</param>
internal sealed record RazorpayLinkPaymentWire(
    [property: JsonPropertyName("payment_id")] string? PaymentId,
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("amount")] long? Amount)
{
    /// <summary>Converts the wire payment into the plugin's own payment.</summary>
    /// <returns>The payment.</returns>
    public RazorpayLinkPayment ToDomain()
    {
        return new RazorpayLinkPayment(PaymentId, Status, Amount);
    }
}
