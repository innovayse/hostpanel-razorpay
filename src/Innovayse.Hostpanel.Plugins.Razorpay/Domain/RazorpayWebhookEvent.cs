using Innovayse.Hostpanel.Plugins.Razorpay.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Domain;

/// <summary>What a verified Razorpay webhook says: which event happened, and to which payment link.</summary>
/// <param name="Type">The event.</param>
/// <param name="PaymentLinkId">The payment link id, which is the host's gateway order id.</param>
internal sealed record RazorpayWebhookEvent(RazorpayWebhookEventType Type, string PaymentLinkId);
