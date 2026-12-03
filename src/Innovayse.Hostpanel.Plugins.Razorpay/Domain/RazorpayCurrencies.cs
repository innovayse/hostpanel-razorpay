namespace Innovayse.Hostpanel.Plugins.Razorpay.Domain;

/// <summary>The currencies this plugin charges in. A merchant must have a currency enabled with Razorpay before it works.</summary>
internal static class RazorpayCurrencies
{
    /// <summary>Every offered currency; all have two decimals, which is what lets minor units pass through unchanged.</summary>
    private static readonly RazorpayCurrency[] Supported =
    [
        new("AED", "784"),
        new("AUD", "036"),
        new("CAD", "124"),
        new("CHF", "756"),
        new("EUR", "978"),
        new("GBP", "826"),
        new("HKD", "344"),
        new("INR", "356"),
        new("MYR", "458"),
        new("NZD", "554"),
        new("SGD", "702"),
        new("USD", "840"),
    ];

    /// <summary>The character that separates the codes of a currency list setting.</summary>
    private const char ListSeparator = ',';

    /// <summary>Finds a currency by its ISO numeric code, the form the host uses.</summary>
    /// <param name="numeric">The numeric code, for example <c>356</c>; may be <see langword="null"/>.</param>
    /// <returns>The currency, or <see langword="null"/> when this plugin does not charge in it.</returns>
    public static RazorpayCurrency? FromNumeric(string? numeric)
    {
        return Supported.FirstOrDefault(c => string.Equals(c.Numeric, numeric, StringComparison.Ordinal));
    }

    /// <summary>
    /// Reads a comma separated list of alphabetic codes, such as the additional currencies setting. A repeated code counts
    /// once, and blank entries are ignored so a trailing comma is harmless.
    /// </summary>
    /// <param name="list">The list text; <see langword="null"/> or blank means none.</param>
    /// <returns>The currencies in order of first appearance.</returns>
    /// <exception cref="FormatException">An entry is not a currency this plugin charges in; the message names the entry, which is a settings value and not a secret.</exception>
    public static IReadOnlyList<RazorpayCurrency> ParseList(string? list)
    {
        var currencies = new List<RazorpayCurrency>();
        foreach (var entry in (list ?? string.Empty).Split(ListSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var currency = FromAlpha(entry)
                ?? throw new FormatException($"'{entry}' is not a currency this plugin charges in.");
            if (!currencies.Contains(currency))
            {
                currencies.Add(currency);
            }
        }

        return currencies;
    }

    /// <summary>Finds a currency by its alphabetic code.</summary>
    /// <param name="alpha">The code, in any case; may be <see langword="null"/>.</param>
    /// <returns>The currency, or <see langword="null"/> when this plugin does not charge in it.</returns>
    public static RazorpayCurrency? FromAlpha(string? alpha)
    {
        return Supported.FirstOrDefault(c => string.Equals(c.Alpha, alpha, StringComparison.OrdinalIgnoreCase));
    }
}
