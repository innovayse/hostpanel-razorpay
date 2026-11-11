namespace Innovayse.Hostpanel.Plugins.Razorpay.Domain.Enums;

/// <summary>
/// The webhook events this plugin understands; subscribe the webhook to these. Read with
/// <see cref="RazorpayWire.Parse{TEnum}"/> from the dotted event name (<c>payment_link.paid</c> is
/// <see cref="PaymentLinkPaid"/>). Values start at 1; 0 is not an event.
/// </summary>
internal enum RazorpayWebhookEventType
{
    /// <summary>An event this plugin does not act on; it is acknowledged and dropped.</summary>
    Unknown = 1,

    /// <summary>A payment was authorised.</summary>
    PaymentAuthorized = 2,

    /// <summary>A payment was captured: the money arrived.</summary>
    PaymentCaptured = 3,

    /// <summary>A payment attempt failed; the link stays open for another attempt.</summary>
    PaymentFailed = 4,

    /// <summary>A payment link was paid in full.</summary>
    PaymentLinkPaid = 5,

    /// <summary>A payment link expired unpaid.</summary>
    PaymentLinkExpired = 6,

    /// <summary>A payment link was cancelled.</summary>
    PaymentLinkCancelled = 7,

    /// <summary>A refund was processed.</summary>
    RefundProcessed = 8,

    /// <summary>A refund failed.</summary>
    RefundFailed = 9,
}
