using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure.Dtos;

/// <summary>The <c>payload</c> of a payment link webhook.</summary>
/// <param name="PaymentLink">The payment link the event is about.</param>
internal sealed record RazorpayWebhookPayloadWire(
    [property: JsonPropertyName("payment_link")] RazorpayWebhookPaymentLinkWire? PaymentLink);
