using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure.Dtos;

/// <summary>The <c>payment_link</c> member of a webhook payload, which wraps the link in <c>entity</c>.</summary>
/// <param name="Entity">The payment link, in the same shape the Payment Links API returns.</param>
internal sealed record RazorpayWebhookPaymentLinkWire(
    [property: JsonPropertyName("entity")] RazorpayPaymentLinkWire? Entity);
