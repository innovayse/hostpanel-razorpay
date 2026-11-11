namespace Innovayse.Hostpanel.Plugins.Razorpay.Domain;

/// <summary>A payment link as the plugin understands it, free of any wire format.</summary>
/// <param name="Id">The Razorpay payment link id; the gateway order id of this plugin.</param>
/// <param name="Status">The link status word exactly as Razorpay wrote it, for example <c>paid</c>.</param>
/// <param name="ShortUrl">The hosted page the payer is sent to, or <see langword="null"/> when Razorpay named none.</param>
/// <param name="Currency">The alphabetic currency code of the link, or <see langword="null"/> when Razorpay named none.</param>
/// <param name="Payments">The payments made on the link, oldest first; empty before the first attempt is paid.</param>
internal sealed record RazorpayPaymentLink(
    string? Id,
    string? Status,
    string? ShortUrl,
    string? Currency,
    IReadOnlyList<RazorpayLinkPayment> Payments);
