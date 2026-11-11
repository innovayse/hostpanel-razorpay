namespace Innovayse.Hostpanel.Plugins.Razorpay.Domain.Enums;

/// <summary>
/// The status of a refund as the Payments API reports it. Read with <see cref="RazorpayWire.Parse{TEnum}"/>.
/// Values start at 1; 0 is not a status.
/// </summary>
internal enum RazorpayRefundStatus
{
    /// <summary>A status this plugin does not know; treated as a failed refund.</summary>
    Unknown = 1,

    /// <summary>The refund is accepted and settles later; money will move back.</summary>
    Pending = 2,

    /// <summary>The refund was processed.</summary>
    Processed = 3,

    /// <summary>The refund failed.</summary>
    Failed = 4,
}
