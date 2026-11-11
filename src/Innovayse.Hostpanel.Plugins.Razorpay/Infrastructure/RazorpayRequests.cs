using System.Text.Json.Nodes;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Razorpay.Domain;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure;

/// <summary>Builds the JSON bodies this plugin sends to Razorpay.</summary>
internal static class RazorpayRequests
{
    /// <summary>How the payer's browser is sent back: a plain redirect with the result in the query.</summary>
    private const string CallbackMethod = "get";

    /// <summary>The refund speed that uses the normal, no-fee route.</summary>
    private const string NormalSpeed = "normal";

    /// <summary>The longest payment link <c>description</c> Razorpay accepts.</summary>
    private const int MaxDescriptionLength = 2048;

    /// <summary>
    /// Builds the create-payment-link body: one full-amount link that cannot be paid in parts, with no reminders, and the
    /// payer returned to the host's URL after paying (the host reads the outcome from the status, not from the URL).
    /// </summary>
    /// <param name="instruction">The host's payment instruction.</param>
    /// <param name="currency">The currency of the amount; its minor units are Razorpay's, so the amount is passed as it is.</param>
    /// <param name="referenceId">The reference tagged to the link.</param>
    /// <returns>The JSON body.</returns>
    public static string CreatePaymentLink(PaymentInstruction instruction, RazorpayCurrency currency, string referenceId)
    {
        var body = new JsonObject
        {
            ["amount"] = instruction.AmountMinor,
            ["currency"] = currency.Alpha,
            ["accept_partial"] = false,
            ["reference_id"] = referenceId,
            ["callback_url"] = instruction.ReturnUrl,
            ["callback_method"] = CallbackMethod,
            ["reminder_enable"] = false,
        };
        if (!string.IsNullOrWhiteSpace(instruction.Description))
        {
            body["description"] = Truncate(instruction.Description, MaxDescriptionLength);
        }

        return body.ToJsonString();
    }

    /// <summary>Builds the refund body: the amount, and the host's refund id in the notes so a retry can find this refund.</summary>
    /// <param name="amountMinor">The amount to refund, in minor units.</param>
    /// <param name="hostRefundId">The host's refund id, or a fresh id when the host gave none.</param>
    /// <returns>The JSON body.</returns>
    public static string Refund(long amountMinor, string hostRefundId)
    {
        return new JsonObject
        {
            ["amount"] = amountMinor,
            ["speed"] = NormalSpeed,
            ["notes"] = new JsonObject { [RazorpayReferences.RefundNoteKey] = hostRefundId },
        }.ToJsonString();
    }

    /// <summary>Cuts a text to a vendor limit.</summary>
    /// <param name="text">The text.</param>
    /// <param name="max">The longest length the vendor accepts.</param>
    /// <returns>The text, or its first <paramref name="max"/> characters.</returns>
    private static string Truncate(string text, int max)
    {
        return text.Length <= max ? text : text[..max];
    }
}
