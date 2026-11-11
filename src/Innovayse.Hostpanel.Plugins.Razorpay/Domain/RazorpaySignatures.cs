using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Domain;

/// <summary>
/// The HMAC SHA-256 signatures Razorpay puts on a webhook delivery and on a payment link return. Both are the lower-case
/// hexadecimal HMAC of a text under a secret, compared here in constant time.
/// </summary>
internal static class RazorpaySignatures
{
    /// <summary>The separator Razorpay puts between the values it signs on a payment link return.</summary>
    private const char ReturnSeparator = '|';

    /// <summary>Computes the signature of a text.</summary>
    /// <param name="secret">The secret to sign with: the webhook secret for a delivery, the key secret for a return.</param>
    /// <param name="payload">The exact text that was signed.</param>
    /// <returns>The lower-case hexadecimal HMAC SHA-256.</returns>
    public static string Compute(string secret, string payload)
    {
        var mac = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(mac).ToLowerInvariant();
    }

    /// <summary>Tells whether a webhook delivery carries the signature Razorpay would compute for its body.</summary>
    /// <param name="webhookSecret">The webhook secret; empty never validates.</param>
    /// <param name="body">The request body exactly as received.</param>
    /// <param name="signature">The <c>X-Razorpay-Signature</c> header; empty never validates.</param>
    /// <returns><see langword="true"/> only when the signature matches.</returns>
    public static bool IsValidWebhook(string? webhookSecret, string body, string? signature)
    {
        return Matches(webhookSecret, body, signature);
    }

    /// <summary>Tells whether the parameters of a payment link return carry the signature Razorpay would compute for them.</summary>
    /// <param name="keySecret">The key secret of the account; empty never validates.</param>
    /// <param name="payment">The return parameters.</param>
    /// <returns><see langword="true"/> only when every value is present and the signature matches.</returns>
    public static bool IsValidReturn(string? keySecret, RazorpayReturn payment)
    {
        ArgumentNullException.ThrowIfNull(payment);

        if (string.IsNullOrEmpty(payment.PaymentLinkId) || string.IsNullOrEmpty(payment.Status) || string.IsNullOrEmpty(payment.PaymentId))
        {
            return false;
        }

        // The reference is empty, not absent, when the link was made without one; Razorpay signs the empty text.
        var payload = string.Join(ReturnSeparator, payment.PaymentLinkId, payment.ReferenceId ?? string.Empty, payment.Status, payment.PaymentId);
        return Matches(keySecret, payload, payment.Signature);
    }

    /// <summary>Compares a received signature with the one computed for a text, in constant time.</summary>
    /// <param name="secret">The secret to sign with.</param>
    /// <param name="payload">The text that was signed.</param>
    /// <param name="signature">The received signature.</param>
    /// <returns><see langword="true"/> when both are present and equal.</returns>
    private static bool Matches(string? secret, string payload, string? signature)
    {
        if (string.IsNullOrEmpty(secret) || string.IsNullOrWhiteSpace(signature))
        {
            return false;
        }

        var expected = Encoding.ASCII.GetBytes(Compute(secret, payload));
        var received = Encoding.UTF8.GetBytes(signature.Trim().ToLowerInvariant());
        return CryptographicOperations.FixedTimeEquals(expected, received);
    }
}
