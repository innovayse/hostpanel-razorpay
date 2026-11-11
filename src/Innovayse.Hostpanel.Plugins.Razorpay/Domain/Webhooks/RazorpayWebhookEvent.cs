using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Razorpay.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Domain.Webhooks;

/// <summary>What this plugin reads from a verified webhook event.</summary>
/// <param name="Id">The event id from the delivery header; the same event is delivered again until it is acknowledged, so a consumer deduplicates by it.</param>
/// <param name="Type">The event type, or <see cref="RazorpayWebhookEventType.Unknown"/> for one this plugin does not act on.</param>
/// <param name="PaymentId">The id of the payment the event is about, when it is about one.</param>
/// <param name="PaymentLinkId">The payment link id, which is the host's gateway order id; <see langword="null"/> when the event does not carry a link.</param>
/// <param name="State">The payment state the event implies, or <see langword="null"/> for an event type that implies none.</param>
internal sealed record RazorpayWebhookEvent(
    string? Id,
    RazorpayWebhookEventType Type,
    string? PaymentId,
    string? PaymentLinkId,
    GatewayPaymentState? State);
