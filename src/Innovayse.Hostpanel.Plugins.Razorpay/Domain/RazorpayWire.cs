namespace Innovayse.Hostpanel.Plugins.Razorpay.Domain;

/// <summary>Reads Razorpay's lower-case status and event words into this plugin's enums.</summary>
internal static class RazorpayWire
{
    /// <summary>
    /// Reads a word such as <c>partially_paid</c> or <c>payment_link.paid</c> into the enum member named
    /// <c>PartiallyPaid</c> or <c>PaymentLinkPaid</c>. A word that is empty, numeric or not a member answers
    /// <paramref name="unknown"/>, so a status Razorpay adds later never throws and never counts as success.
    /// </summary>
    /// <typeparam name="TEnum">The status or event enum.</typeparam>
    /// <param name="raw">The word as Razorpay sent it; may be <see langword="null"/>.</param>
    /// <param name="unknown">The member to answer for a word that is not understood.</param>
    /// <returns>The member that names the word, or <paramref name="unknown"/>.</returns>
    public static TEnum Parse<TEnum>(string? raw, TEnum unknown)
        where TEnum : struct, Enum
    {
        if (string.IsNullOrEmpty(raw))
        {
            return unknown;
        }

        var key = raw.Replace("_", string.Empty, StringComparison.Ordinal).Replace(".", string.Empty, StringComparison.Ordinal);
        if (key.Length == 0 || char.IsDigit(key[0]))
        {
            return unknown;
        }

        return Enum.TryParse(key, true, out TEnum value) && Enum.IsDefined(value) ? value : unknown;
    }
}
