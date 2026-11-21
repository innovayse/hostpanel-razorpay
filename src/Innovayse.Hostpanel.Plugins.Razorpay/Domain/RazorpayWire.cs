namespace Innovayse.Hostpanel.Plugins.Razorpay.Domain;

/// <summary>Reads Razorpay's lower-case status words into this plugin's enums.</summary>
internal static class RazorpayWire
{
    /// <summary>
    /// Reads a word such as <c>partially_paid</c>, or an event name such as <c>payment_link.paid</c>, into the enum
    /// member named <c>PartiallyPaid</c> or <c>PaymentLinkPaid</c>: underscores and dots only separate the words. A
    /// word that is empty, holds anything but letters, underscores and dots or is not a member answers
    /// <paramref name="unknown"/>, so a status Razorpay adds later never throws and never counts as success.
    /// </summary>
    /// <typeparam name="TEnum">The status enum.</typeparam>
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

        var key = raw
            .Replace("_", string.Empty, StringComparison.Ordinal)
            .Replace(".", string.Empty, StringComparison.Ordinal);

        // Letters only: Enum.TryParse also reads a number, a comma separated list or surrounding spaces as a
        // combination of members, and the combined value can be another defined member.
        if (key.Length == 0 || !key.All(char.IsAsciiLetter))
        {
            return unknown;
        }

        return Enum.TryParse(key, true, out TEnum value) && Enum.IsDefined(value) ? value : unknown;
    }
}
