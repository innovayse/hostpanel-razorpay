namespace Innovayse.Hostpanel.Plugins.Razorpay.Domain;

/// <summary>A refund as the plugin understands it, free of any wire format.</summary>
/// <param name="Id">The Razorpay refund id; the reference this plugin hands back to the host.</param>
/// <param name="Status">The refund status word exactly as Razorpay wrote it, for example <c>processed</c>.</param>
/// <param name="HostRefundId">The host's refund id this plugin stored in the refund's notes, or <see langword="null"/> when the refund carries none.</param>
internal sealed record RazorpayRefund(string? Id, string? Status, string? HostRefundId);
