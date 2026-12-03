using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Razorpay.Domain;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Tests.Domain;

/// <summary>The currencies the plugin charges in.</summary>
public class RazorpayCurrenciesTests
{
    /// <summary>A code is found in any case, and an unknown or empty one is not found.</summary>
    [Fact]
    public void FromAlpha_FindsACurrencyInAnyCase()
    {
        Assert.Equal("356", RazorpayCurrencies.FromAlpha("inr")?.Numeric);
        Assert.Equal("840", RazorpayCurrencies.FromAlpha("USD")?.Numeric);
        Assert.Null(RazorpayCurrencies.FromAlpha("XXX"));
        Assert.Null(RazorpayCurrencies.FromAlpha(null));
    }

    /// <summary>A currency is found by its numeric code, and an unknown, alphabetic or empty one is not found.</summary>
    [Fact]
    public void FromNumeric_FindsACurrencyByItsNumericCode()
    {
        Assert.Equal("INR", RazorpayCurrencies.FromNumeric("356")?.Alpha);
        Assert.Equal("USD", RazorpayCurrencies.FromNumeric("840")?.Alpha);
        Assert.Null(RazorpayCurrencies.FromNumeric("999"));
        Assert.Null(RazorpayCurrencies.FromNumeric("INR"));
        Assert.Null(RazorpayCurrencies.FromNumeric(null));
    }

    /// <summary>A currency list is read in order, each currency once, with blanks and case ignored.</summary>
    [Fact]
    public void ParseList_ReadsCodesInOrderOnceEach()
    {
        var list = RazorpayCurrencies.ParseList(" usd, EUR ,,usd,");

        Assert.Equal(["USD", "EUR"], list.Select(c => c.Alpha));
        Assert.Empty(RazorpayCurrencies.ParseList(null));
        Assert.Empty(RazorpayCurrencies.ParseList("  "));
    }

    /// <summary>An entry that is not a currency the plugin charges in is refused, not skipped.</summary>
    [Fact]
    public void ParseList_RefusesAnUnknownCode()
    {
        Assert.Throws<FormatException>(() => RazorpayCurrencies.ParseList("USD,XXX"));
    }

    /// <summary>
    /// Every offered currency has two decimals in the SDK table, by its alphabetic and by its numeric code, so the amount in
    /// minor units goes to Razorpay unchanged and the plugin needs no conversion of its own.
    /// </summary>
    /// <param name="alpha">The alphabetic code.</param>
    [Theory]
    [InlineData("AED")]
    [InlineData("AUD")]
    [InlineData("CAD")]
    [InlineData("CHF")]
    [InlineData("EUR")]
    [InlineData("GBP")]
    [InlineData("HKD")]
    [InlineData("INR")]
    [InlineData("MYR")]
    [InlineData("NZD")]
    [InlineData("SGD")]
    [InlineData("USD")]
    public void EveryOfferedCurrency_HasTwoMinorUnitDigits(string alpha)
    {
        var currency = RazorpayCurrencies.FromAlpha(alpha);

        Assert.NotNull(currency);
        Assert.Equal(2, PluginMoney.GetMinorUnitDigits(alpha));
        Assert.Equal(2, PluginMoney.GetMinorUnitDigits(currency.Numeric));
    }

    /// <summary>Every currency the plugin offers is found by its alphabetic code and answers its ISO numeric code.</summary>
    /// <param name="alpha">The alphabetic code.</param>
    /// <param name="numeric">The ISO 4217 numeric code.</param>
    [Theory]
    [InlineData("AED", "784")]
    [InlineData("AUD", "036")]
    [InlineData("CAD", "124")]
    [InlineData("CHF", "756")]
    [InlineData("EUR", "978")]
    [InlineData("GBP", "826")]
    [InlineData("HKD", "344")]
    [InlineData("INR", "356")]
    [InlineData("MYR", "458")]
    [InlineData("NZD", "554")]
    [InlineData("SGD", "702")]
    [InlineData("USD", "840")]
    public void FromAlpha_AnswersTheIsoNumericCodeOfEveryOfferedCurrency(string alpha, string numeric)
    {
        var currency = RazorpayCurrencies.FromAlpha(alpha);

        Assert.NotNull(currency);
        Assert.Equal(alpha, currency.Alpha);
        Assert.Equal(numeric, currency.Numeric);
    }
}
