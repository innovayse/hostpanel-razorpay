using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Domain;

/// <summary>Checks the <c>X-Razorpay-Signature</c> of a webhook: the HMAC-SHA256 of the raw body under the webhook
/// secret.</summary>
internal static class RazorpayWebhookSignature
{
    /// <summary>
    /// Tells whether the signature belongs to the body. The webhook secret is the one set on the webhook in the
    /// Razorpay dashboard, not the API key secret, and the body is the bytes as received, never parsed and written
    /// again.
    /// </summary>
    /// <param name="body">The raw request body.</param>
    /// <param name="header">The header value, a hex digest; may be <see langword="null"/>.</param>
    /// <param name="secret">The webhook secret.</param>
    /// <returns><see langword="true"/> only for a well formed hex digest that matches; compared in constant
    /// time.</returns>
    public static bool IsValid(ReadOnlySpan<byte> body, string? header, string secret)
    {
        if (string.IsNullOrWhiteSpace(header) || string.IsNullOrEmpty(secret))
        {
            return false;
        }

        byte[] given;
        try
        {
            given = Convert.FromHexString(header.Trim());
        }
        catch (FormatException)
        {
            return false;
        }

        var expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), body);
        return CryptographicOperations.FixedTimeEquals(given, expected);
    }
}
