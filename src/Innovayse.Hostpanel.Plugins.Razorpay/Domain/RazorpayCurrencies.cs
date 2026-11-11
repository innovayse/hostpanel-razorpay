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

    /// <summary>Gets every supported currency.</summary>
    public static IReadOnlyList<RazorpayCurrency> All => Supported;

    /// <summary>Finds a currency by its alphabetic code.</summary>
    /// <param name="alpha">The code, in any case; may be <see langword="null"/>.</param>
    /// <returns>The currency, or <see langword="null"/> when this plugin does not charge in it.</returns>
    public static RazorpayCurrency? FromAlpha(string? alpha)
    {
        return Supported.FirstOrDefault(c => string.Equals(c.Alpha, alpha, StringComparison.OrdinalIgnoreCase));
    }
}
