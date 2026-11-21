namespace Innovayse.Hostpanel.Plugins.Razorpay.Domain;

/// <summary>Shapes the payer's phone number into the form Razorpay's <c>customer.contact</c> accepts.</summary>
internal static class RazorpayPhone
{
    /// <summary>The shortest <c>contact</c> Razorpay accepts, in characters, the leading plus included.</summary>
    private const int MinLength = 8;

    /// <summary>The longest <c>contact</c> Razorpay accepts, in characters, the leading plus included.</summary>
    private const int MaxLength = 14;

    /// <summary>The characters people type between the groups of a number; they carry no meaning and are
    /// removed.</summary>
    private static readonly char[] Separators = [' ', '-', '(', ')'];

    /// <summary>
    /// Normalises a number as the client typed it. A number is accepted only when, once the separators are gone, it is
    /// a plus followed by digits alone and fits Razorpay's length. No country is guessed for a number without a plus,
    /// and no value that Razorpay would refuse is passed on, because a refused link would fail the whole payment.
    /// </summary>
    /// <param name="raw">The number as the client entered it; may be <see langword="null"/>.</param>
    /// <returns>The number as <c>+digits</c>, or <see langword="null"/> when it cannot be sent.</returns>
    public static string? Normalize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var compact = string.Concat(raw.Split(Separators));
        var isValid = compact.Length is >= MinLength and <= MaxLength
            && compact[0] == '+'
            && compact.Skip(1).All(char.IsAsciiDigit);
        return isValid ? compact : null;
    }
}
