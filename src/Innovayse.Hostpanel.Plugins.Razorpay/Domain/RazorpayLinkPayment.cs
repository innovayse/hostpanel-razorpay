namespace Innovayse.Hostpanel.Plugins.Razorpay.Domain;

/// <summary>One payment made on a payment link, as the plugin understands it, free of any wire format.</summary>
/// <param name="Id">The Razorpay payment id, which is the id a refund is made against and the transaction id the host records.</param>
/// <param name="Status">The payment status word exactly as Razorpay wrote it, for example <c>captured</c>.</param>
/// <param name="AmountMinor">The amount of the payment in minor units, or <see langword="null"/> when Razorpay did not report it.</param>
internal sealed record RazorpayLinkPayment(string? Id, string? Status, long? AmountMinor);
