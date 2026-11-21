using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure.Dtos;

/// <summary>A webhook body as Razorpay sends it; only the members this plugin reads are listed.</summary>
/// <param name="Event">The event name, for example <c>payment_link.paid</c>.</param>
/// <param name="Payload">The entities the event is about.</param>
internal sealed record RazorpayWebhookWire(
    [property: JsonPropertyName("event")] string? Event,
    [property: JsonPropertyName("payload")] RazorpayWebhookPayloadWire? Payload);
