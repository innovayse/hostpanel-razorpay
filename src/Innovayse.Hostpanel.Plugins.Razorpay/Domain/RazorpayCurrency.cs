namespace Innovayse.Hostpanel.Plugins.Razorpay.Domain;

/// <summary>
/// One currency this plugin charges in. Every currency offered has two decimals in ISO 4217 and in Razorpay, so the host's
/// minor units are exactly the amount Razorpay takes and no conversion exists anywhere.
/// </summary>
/// <param name="Alpha">The alphabetic ISO 4217 code Razorpay uses, for example <c>INR</c>.</param>
/// <param name="Numeric">The ISO 4217 numeric code the host uses, for example <c>356</c>.</param>
internal sealed record RazorpayCurrency(string Alpha, string Numeric);
