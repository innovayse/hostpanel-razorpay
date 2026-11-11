using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Domain;

/// <summary>
/// The HMAC SHA-256 signature Razorpay puts on a webhook delivery: the lower-case hexadecimal HMAC of the raw body under the
/// webhook secret, compared here in constant time.
/// </summary>
internal static class RazorpaySignatures
{
    /// <summary>Computes the signature of a body.</summary>
    /// <param name="secret">The webhook secret to sign with.</param>
    /// <param name="body">The exact bytes that were signed.</param>
    /// <returns>The lower-case hexadecimal HMAC SHA-256.</returns>
    public static string Compute(string secret, ReadOnlySpan<byte> body)
    {
        var mac = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), body);
        return Convert.ToHexString(mac).ToLowerInvariant();
    }

    /// <summary>Tells whether a webhook delivery carries the signature Razorpay would compute for its body, in constant time.</summary>
    /// <param name="webhookSecret">The webhook secret; empty never validates.</param>
    /// <param name="body">The request body exactly as received, as bytes.</param>
    /// <param name="signature">The <c>X-Razorpay-Signature</c> header; empty never validates.</param>
    /// <returns><see langword="true"/> only when the signature matches.</returns>
    public static bool IsValidWebhook(string? webhookSecret, ReadOnlySpan<byte> body, string? signature)
    {
        if (string.IsNullOrEmpty(webhookSecret) || string.IsNullOrWhiteSpace(signature))
        {
            return false;
        }

        var expected = Encoding.ASCII.GetBytes(Compute(webhookSecret, body));
        var received = Encoding.UTF8.GetBytes(signature.Trim().ToLowerInvariant());
        return CryptographicOperations.FixedTimeEquals(expected, received);
    }
}
