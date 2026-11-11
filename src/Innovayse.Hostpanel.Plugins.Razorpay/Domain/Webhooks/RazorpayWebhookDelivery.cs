using System.Text;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Domain.Webhooks;

/// <summary>
/// One webhook delivery exactly as Razorpay sent it: the signature header, the event id header and the raw body. The body
/// must stay byte for byte as received, because the signature is computed over it.
/// </summary>
/// <param name="Signature">The <c>X-Razorpay-Signature</c> header.</param>
/// <param name="EventId">The <c>X-Razorpay-Event-Id</c> header, the same for every redelivery of one event.</param>
/// <param name="Body">The request body, unmodified.</param>
public sealed record RazorpayWebhookDelivery(string? Signature, string? EventId, string Body)
{
    /// <summary>The header that carries the signature.</summary>
    private const string SignatureHeader = "X-Razorpay-Signature";

    /// <summary>The header that carries the event id.</summary>
    private const string EventIdHeader = "X-Razorpay-Event-Id";

    /// <summary>
    /// Prints the members a log line may carry. The signature and the body (a payer's payment details) are left out; only
    /// whether a signature is present and how long the body is are written.
    /// </summary>
    /// <param name="builder">The builder the record's <c>ToString</c> fills.</param>
    /// <returns>Always true, since members were written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("HasSignature = ").Append(HasSignature).Append(", BodyLength = ").Append(Body.Length);
        return true;
    }

    /// <summary>Gets a value indicating whether the signature header is present.</summary>
    public bool HasSignature => !string.IsNullOrWhiteSpace(Signature);

    /// <summary>Builds a delivery from a header map and the raw body.</summary>
    /// <param name="headers">The request headers; names are matched without regard to case.</param>
    /// <param name="body">The raw request body.</param>
    /// <returns>The delivery; a missing header is <see langword="null"/> and makes verification fail.</returns>
    public static RazorpayWebhookDelivery FromHeaders(IReadOnlyDictionary<string, string> headers, string body)
    {
        ArgumentNullException.ThrowIfNull(headers);
        ArgumentNullException.ThrowIfNull(body);

        var byName = new Dictionary<string, string>(headers, StringComparer.OrdinalIgnoreCase);
        return new RazorpayWebhookDelivery(byName.GetValueOrDefault(SignatureHeader), byName.GetValueOrDefault(EventIdHeader), body);
    }
}
