using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.Razorpay.Domain;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure.Dtos;

/// <summary>A payment link as the Payment Links API returns it (create and fetch).</summary>
/// <param name="Id">The payment link id; the gateway order id of this plugin.</param>
/// <param name="Status">The link status word, for example <c>created</c> or <c>paid</c>.</param>
/// <param name="ShortUrl">The hosted page the payer is sent to.</param>
/// <param name="Currency">The alphabetic currency code of the link.</param>
/// <param name="Payments">The payments made on the link; Razorpay writes <c>null</c> before the first one.</param>
internal sealed record RazorpayPaymentLinkWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("short_url")] string? ShortUrl,
    [property: JsonPropertyName("currency")] string? Currency,
    [property: JsonPropertyName("payments")] IReadOnlyList<RazorpayLinkPaymentWire>? Payments = null)
{
    /// <summary>Converts the wire link into the plugin's own link.</summary>
    /// <returns>The link.</returns>
    public RazorpayPaymentLink ToDomain()
    {
        return new RazorpayPaymentLink(Id, Status, ShortUrl, Currency, (Payments ?? []).Select(p => p.ToDomain()).ToList());
    }
}
