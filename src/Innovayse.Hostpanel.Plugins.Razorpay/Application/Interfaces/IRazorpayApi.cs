using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Razorpay.Domain;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Application.Interfaces;

/// <summary>The calls this plugin makes to Razorpay. The application layer depends on this port, never on the HTTP client behind it.</summary>
internal interface IRazorpayApi
{
    /// <summary>Creates a payment link. Razorpay answers with the link id and the hosted page to send the payer to.</summary>
    /// <param name="instruction">The payment to start.</param>
    /// <param name="currency">The currency to charge in.</param>
    /// <param name="referenceId">The reference tagged to the link.</param>
    /// <param name="expiresAt">The moment the link stops being payable.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The created link.</returns>
    Task<RazorpayPaymentLink> CreatePaymentLinkAsync(
        PaymentInstruction instruction, RazorpayCurrency currency, string referenceId, DateTimeOffset expiresAt, CancellationToken ct);

    /// <summary>Cancels a payment link nobody has paid, so the payer can no longer open it.</summary>
    /// <param name="paymentLinkId">The payment link id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The link as Razorpay reports it after the cancellation.</returns>
    Task<RazorpayPaymentLink> CancelPaymentLinkAsync(string paymentLinkId, CancellationToken ct);

    /// <summary>Reads a payment link with the payments made on it.</summary>
    /// <param name="paymentLinkId">The payment link id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The link.</returns>
    Task<RazorpayPaymentLink> GetPaymentLinkAsync(string paymentLinkId, CancellationToken ct);

    /// <summary>Lists the refunds already made against a payment.</summary>
    /// <param name="paymentId">The Razorpay payment id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The refunds, each with the host refund id this plugin stored on it.</returns>
    Task<IReadOnlyList<RazorpayRefund>> ListRefundsAsync(string paymentId, CancellationToken ct);

    /// <summary>Reads one refund, to see whether Razorpay has finished it.</summary>
    /// <param name="refundId">The Razorpay refund id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The refund with its current status.</returns>
    Task<RazorpayRefund> GetRefundAsync(string refundId, CancellationToken ct);

    /// <summary>Refunds a payment, fully or partly.</summary>
    /// <param name="paymentId">The Razorpay payment id.</param>
    /// <param name="amountMinor">The amount to refund, in minor units.</param>
    /// <param name="hostRefundId">The id stored in the refund's notes, so a retry can find this refund.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The refund.</returns>
    Task<RazorpayRefund> RefundPaymentAsync(string paymentId, long amountMinor, string hostRefundId, CancellationToken ct);
}
