namespace Innovayse.Hostpanel.Plugins.Razorpay.Domain.Enums;

/// <summary>
/// The status of a payment link as the Payment Links API reports it. Read with <see cref="RazorpayWire.Parse{TEnum}"/>.
/// Values start at 1; 0 is not a status.
/// </summary>
internal enum RazorpayPaymentLinkStatus
{
    /// <summary>A status this plugin does not know; treated as not finished, never as paid.</summary>
    Unknown = 1,

    /// <summary>The link exists and nothing has been paid on it yet.</summary>
    Created = 2,

    /// <summary>Part of the amount was paid; this plugin never allows partial payments, so it waits.</summary>
    PartiallyPaid = 3,

    /// <summary>The whole amount was paid.</summary>
    Paid = 4,

    /// <summary>The link lapsed before it was paid.</summary>
    Expired = 5,

    /// <summary>The link was cancelled before it was paid.</summary>
    Cancelled = 6,
}
