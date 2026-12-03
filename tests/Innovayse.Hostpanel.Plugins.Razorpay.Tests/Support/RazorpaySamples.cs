namespace Innovayse.Hostpanel.Plugins.Razorpay.Tests.Support;

/// <summary>Synthetic Razorpay answers in the shape the API documents. No value here belongs to a real account.</summary>
internal static class RazorpaySamples
{
    /// <summary>The payment link id every sample uses; it is the host's gateway order id.</summary>
    public const string LinkId = "plink_TEST000001";

    /// <summary>The payment id every sample uses.</summary>
    public const string PaymentId = "pay_TEST000001";

    /// <summary>The refund id every refund sample uses.</summary>
    public const string RefundId = "rfnd_TEST000001";

    /// <summary>The hosted page address every created link carries.</summary>
    public const string ShortUrl = "https://rzp.io/i/testlink";

    /// <summary>The path of the payment links collection.</summary>
    public const string LinksPath = "/v1/payment_links";

    /// <summary>The path of the sample payment link.</summary>
    public const string LinkPath = LinksPath + "/" + LinkId;

    /// <summary>The path that cancels the sample payment link.</summary>
    public const string CancelPath = LinkPath + "/cancel";

    /// <summary>The path that refunds the sample payment.</summary>
    public const string RefundPath = "/v1/payments/" + PaymentId + "/refund";

    /// <summary>The path that lists the refunds of the sample payment.</summary>
    public const string RefundsPath = "/v1/payments/" + PaymentId + "/refunds";

    /// <summary>The path that reads the sample refund.</summary>
    public const string RefundReadPath = "/v1/refunds/" + RefundId;

    /// <summary>A freshly created link, as the create call answers it.</summary>
    public static readonly string Created = Link("created");

    /// <summary>Builds a payment link answer.</summary>
    /// <param name="status">The link status word.</param>
    /// <param name="paymentStatus">The status of the one payment on the link, or <see langword="null"/> for a link with none (Razorpay writes <c>null</c>).</param>
    /// <param name="amount">The amount of the payment in minor units, or <see langword="null"/> for a payment that reports none.</param>
    /// <param name="currency">The alphabetic currency code of the link.</param>
    /// <returns>The JSON text.</returns>
    public static string Link(string status, string? paymentStatus = null, long? amount = 125000, string currency = "INR")
    {
        var amountText = amount is { } value ? value.ToString(System.Globalization.CultureInfo.InvariantCulture) : "null";
        var payments = paymentStatus is null
            ? "null"
            : $$"""[{"payment_id":"{{PaymentId}}","plink_id":"{{LinkId}}","status":"{{paymentStatus}}","amount":{{amountText}},"method":"upi"}]""";
        return $$"""
            {"id":"{{LinkId}}","status":"{{status}}","short_url":"{{ShortUrl}}","currency":"{{currency}}","amount":{{amountText}},"payments":{{payments}} }
            """;
    }

    /// <summary>Builds a refund answer.</summary>
    /// <param name="status">The refund status word.</param>
    /// <param name="hostRefundId">The host refund id in the notes, or <see langword="null"/> for a refund with no notes (Razorpay writes an empty array).</param>
    /// <param name="id">The refund id.</param>
    /// <returns>The JSON text.</returns>
    public static string Refund(string status, string? hostRefundId = null, string id = RefundId)
    {
        var notes = hostRefundId is null ? "[]" : $$"""{"hostpanelRefundId":"{{hostRefundId}}"}""";
        return $$"""{"id":"{{id}}","entity":"refund","status":"{{status}}","payment_id":"{{PaymentId}}","notes":{{notes}} }""";
    }

    /// <summary>Builds a refund collection answer.</summary>
    /// <param name="refunds">The refund objects to list.</param>
    /// <returns>The JSON text.</returns>
    public static string RefundList(params string[] refunds)
    {
        return $$"""{"entity":"collection","count":{{refunds.Length}},"items":[{{string.Join(",", refunds)}}]}""";
    }

    /// <summary>Builds an error answer whose free text must never reach an exception message.</summary>
    /// <param name="code">The error code.</param>
    /// <param name="reason">The machine reason.</param>
    /// <param name="description">The free text description.</param>
    /// <param name="field">The request field the error is about, or <see langword="null"/> for an error with none (Razorpay then leaves the member out).</param>
    /// <returns>The JSON text.</returns>
    public static string Error(
        string code = "BAD_REQUEST_ERROR",
        string reason = "input_validation_failed",
        string description = LeakMarker,
        string? field = null)
    {
        var fieldText = field is null ? string.Empty : $$""","field":"{{field}}" """;
        return $$"""{"error":{"code":"{{code}}","description":"{{description}}","reason":"{{reason}}","metadata":{}{{fieldText}} } }""";
    }

    /// <summary>The text inside every error answer that no message may repeat.</summary>
    public const string LeakMarker = "payer typed this private text";
}
