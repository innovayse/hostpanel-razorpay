using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Domain;

/// <summary>Builds the references this plugin hands to Razorpay: the payment link reference and the id that marks a refund.</summary>
internal static class RazorpayReferences
{
    /// <summary>The key of the note that carries the host's refund id on a Razorpay refund; a retry finds its refund by it.</summary>
    public const string RefundNoteKey = "hostpanelRefundId";

    /// <summary>The longest <c>reference_id</c> Razorpay accepts on a payment link.</summary>
    private const int MaxReferenceLength = 40;

    /// <summary>
    /// Builds the payment link reference for an order. The order number is used as it is when it fits; a longer one is
    /// replaced by the start of its SHA-256 digest, never cut, because a cut reference makes two numbers that share a
    /// beginning one reference.
    /// </summary>
    /// <param name="orderNumber">The host's order number.</param>
    /// <returns>A reference of at most 40 characters.</returns>
    public static string ForOrder(string orderNumber)
    {
        if (orderNumber.Length <= MaxReferenceLength)
        {
            return orderNumber;
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(orderNumber)))[..MaxReferenceLength].ToLowerInvariant();
    }

    /// <summary>Builds the id of a refund that carries no host refund id. It is new on every call: two refunds of the same amount are both legitimate.</summary>
    /// <returns>A random id, 32 hexadecimal characters.</returns>
    public static string NewRefundId()
    {
        return Guid.NewGuid().ToString("N");
    }
}
