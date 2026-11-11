namespace Innovayse.Hostpanel.Plugins.Razorpay.Domain.Enums;

/// <summary>
/// The status of one payment made on a payment link. Read with <see cref="RazorpayWire.Parse{TEnum}"/>.
/// Values start at 1; 0 is not a status.
/// </summary>
internal enum RazorpayPaymentStatus
{
    /// <summary>A status this plugin does not know; never counts as money taken.</summary>
    Unknown = 1,

    /// <summary>The payment was started and has not been authorised.</summary>
    Created = 2,

    /// <summary>The payment was authorised but the money is not captured yet.</summary>
    Authorized = 3,

    /// <summary>The money was captured; a partial refund leaves the payment in this status.</summary>
    Captured = 4,

    /// <summary>The whole payment was refunded.</summary>
    Refunded = 5,

    /// <summary>The payment failed.</summary>
    Failed = 6,
}
