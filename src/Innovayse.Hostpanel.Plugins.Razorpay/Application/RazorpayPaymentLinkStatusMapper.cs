using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Razorpay.Domain;
using Innovayse.Hostpanel.Plugins.Razorpay.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Application;

/// <summary>Turns a Razorpay payment link into the status the host understands.</summary>
internal static class RazorpayPaymentLinkStatusMapper
{
    /// <summary>
    /// Maps a link. Only a paid link with a captured payment is paid; everything Razorpay has not finished is pending, and
    /// an expired or cancelled link is declined. A paid link whose payment was refunded in full is pending, not declined:
    /// the SDK has no refunded state, and declined tells the host the session is dead so another payment may open against
    /// money that was taken and returned. Pending keeps the host waiting and credits nothing, so an operator settles it.
    /// </summary>
    /// <param name="link">The link as Razorpay reports it.</param>
    /// <param name="logger">Where a paid link that cannot be trusted is reported.</param>
    /// <returns>The mapped status, with the payment id as transaction id and the captured amount and currency when paid.</returns>
    public static GatewayPaymentStatus Map(RazorpayPaymentLink link, ILogger logger)
    {
        var status = RazorpayWire.Parse(link.Status, RazorpayPaymentLinkStatus.Unknown);
        return status switch
        {
            RazorpayPaymentLinkStatus.Expired or RazorpayPaymentLinkStatus.Cancelled =>
                new GatewayPaymentStatus(GatewayPaymentState.Declined, null, link.Status),
            RazorpayPaymentLinkStatus.Paid => MapPaid(link, logger),
            _ => new GatewayPaymentStatus(GatewayPaymentState.Pending, null, link.Status),
        };
    }

    /// <summary>Finds the payment a refund can be made against: the latest one that holds money.</summary>
    /// <param name="link">The link as Razorpay reports it.</param>
    /// <param name="includeRefunded">
    /// Whether a payment refunded in full counts. A retry of a refund that already took the whole payment must still find
    /// the refund the first attempt made; Razorpay itself refuses a new refund of a spent payment.
    /// </param>
    /// <returns>The payment, or <see langword="null"/> when the link has none that is captured (or refunded, when asked).</returns>
    public static RazorpayLinkPayment? FindRefundablePayment(RazorpayPaymentLink link, bool includeRefunded)
    {
        return link.Payments.LastOrDefault(p =>
        {
            var status = RazorpayWire.Parse(p.Status, RazorpayPaymentStatus.Unknown);
            return status == RazorpayPaymentStatus.Captured || (includeRefunded && status == RazorpayPaymentStatus.Refunded);
        });
    }

    /// <summary>Maps a link whose status is paid by the payments on it.</summary>
    /// <param name="link">The paid link.</param>
    /// <param name="logger">Where a paid link that cannot be trusted is reported.</param>
    /// <returns>The mapped status.</returns>
    private static GatewayPaymentStatus MapPaid(RazorpayPaymentLink link, ILogger logger)
    {
        var payment = FindRefundablePayment(link, false);
        if (payment is null)
        {
            // Paid without a captured payment (none listed, or all refunded) is never called paid.
            return new GatewayPaymentStatus(GatewayPaymentState.Pending, null, $"{link.Status}/none");
        }

        // The host skips its amount and currency check when either is null, so a payment without both is never paid.
        var currency = RazorpayCurrencies.FromAlpha(link.Currency);
        if (payment.AmountMinor is not > 0 || currency is null)
        {
            logger.LogWarning("Razorpay payment link {PaymentLinkId} is paid but reports no usable amount or currency, so it stays pending", link.Id);
            return new GatewayPaymentStatus(GatewayPaymentState.Pending, null, $"{link.Status}/unverified");
        }

        return new GatewayPaymentStatus(
            GatewayPaymentState.Paid,
            payment.Id,
            $"{link.Status}/{payment.Status}",
            payment.AmountMinor,
            currency.Numeric);
    }
}
