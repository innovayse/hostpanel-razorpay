namespace Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure;

/// <summary>The Razorpay REST endpoints this plugin calls, from the Payment Links and Payments documentation.</summary>
internal static class RazorpayEndpoints
{
    /// <summary>The host of the API; test and live mode share it and differ only by the key.</summary>
    public const string BaseAddress = "https://api.razorpay.com";

    /// <summary>The payment links collection: create a link here.</summary>
    public const string PaymentLinks = "/v1/payment_links";

    /// <summary>The most refunds one list call returns, so a retry finds its refund however many the payment has.</summary>
    private const int MaxRefundsListed = 100;

    /// <summary>Gets the path of one payment link.</summary>
    /// <param name="paymentLinkId">The payment link id; escaped so it can never change the path.</param>
    /// <returns>The path.</returns>
    public static string PaymentLink(string paymentLinkId)
    {
        return $"{PaymentLinks}/{Uri.EscapeDataString(paymentLinkId)}";
    }

    /// <summary>Gets the path that cancels a payment link.</summary>
    /// <param name="paymentLinkId">The payment link id; escaped so it can never change the path.</param>
    /// <returns>The path.</returns>
    public static string CancelPaymentLink(string paymentLinkId)
    {
        return $"{PaymentLink(paymentLinkId)}/cancel";
    }

    /// <summary>Gets the path that refunds a payment.</summary>
    /// <param name="paymentId">The payment id; escaped so it can never change the path.</param>
    /// <returns>The path.</returns>
    public static string RefundPayment(string paymentId)
    {
        return $"/v1/payments/{Uri.EscapeDataString(paymentId)}/refund";
    }

    /// <summary>Gets the path of one refund.</summary>
    /// <param name="refundId">The refund id; escaped so it can never change the path.</param>
    /// <returns>The path.</returns>
    public static string Refund(string refundId)
    {
        return $"/v1/refunds/{Uri.EscapeDataString(refundId)}";
    }

    /// <summary>Gets the path that lists the refunds of a payment.</summary>
    /// <param name="paymentId">The payment id; escaped so it can never change the path.</param>
    /// <returns>The path with the page size in its query.</returns>
    public static string PaymentRefunds(string paymentId)
    {
        return $"/v1/payments/{Uri.EscapeDataString(paymentId)}/refunds?count={MaxRefundsListed}";
    }
}
