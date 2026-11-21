namespace Innovayse.Hostpanel.Plugins.Razorpay.Domain.Enums;

/// <summary>The Razorpay webhook events this plugin reacts to, read from the event name with <see
/// cref="RazorpayWire"/>.</summary>
internal enum RazorpayWebhookEventType
{
    /// <summary>An event this plugin does not use, or a word it does not understand.</summary>
    Unknown = 0,

    /// <summary>The payment link was paid (<c>payment_link.paid</c>).</summary>
    PaymentLinkPaid = 1,

    /// <summary>The payment link expired (<c>payment_link.expired</c>).</summary>
    PaymentLinkExpired = 2,

    /// <summary>The payment link was cancelled (<c>payment_link.cancelled</c>).</summary>
    PaymentLinkCancelled = 3,
}
