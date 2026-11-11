namespace Innovayse.Hostpanel.Plugins.Razorpay.Domain;

/// <summary>
/// The parameters Razorpay appends to the return address when a payer comes back from a payment link, with the
/// signature Razorpay computed over them. They are a hint: checking the signature proves Razorpay produced them, and the
/// payment is still settled by asking Razorpay for its state.
/// </summary>
/// <param name="PaymentLinkId">The <c>razorpay_payment_link_id</c> parameter.</param>
/// <param name="ReferenceId">The <c>razorpay_payment_link_reference_id</c> parameter; empty when the link had no reference.</param>
/// <param name="Status">The <c>razorpay_payment_link_status</c> parameter.</param>
/// <param name="PaymentId">The <c>razorpay_payment_id</c> parameter.</param>
/// <param name="Signature">The <c>razorpay_signature</c> parameter.</param>
public sealed record RazorpayReturn(
    string? PaymentLinkId,
    string? ReferenceId,
    string? Status,
    string? PaymentId,
    string? Signature)
{
    /// <summary>The query parameter that carries the payment link id.</summary>
    private const string PaymentLinkIdParameter = "razorpay_payment_link_id";

    /// <summary>The query parameter that carries the payment link reference.</summary>
    private const string ReferenceIdParameter = "razorpay_payment_link_reference_id";

    /// <summary>The query parameter that carries the payment link status.</summary>
    private const string StatusParameter = "razorpay_payment_link_status";

    /// <summary>The query parameter that carries the payment id.</summary>
    private const string PaymentIdParameter = "razorpay_payment_id";

    /// <summary>The query parameter that carries the signature.</summary>
    private const string SignatureParameter = "razorpay_signature";

    /// <summary>Builds the return parameters from the query of the return address.</summary>
    /// <param name="query">The query parameters by name; a missing one becomes <see langword="null"/> and makes the check fail.</param>
    /// <returns>The parameters.</returns>
    public static RazorpayReturn FromQuery(IReadOnlyDictionary<string, string> query)
    {
        ArgumentNullException.ThrowIfNull(query);

        return new RazorpayReturn(
            query.GetValueOrDefault(PaymentLinkIdParameter),
            query.GetValueOrDefault(ReferenceIdParameter),
            query.GetValueOrDefault(StatusParameter),
            query.GetValueOrDefault(PaymentIdParameter),
            query.GetValueOrDefault(SignatureParameter));
    }
}
