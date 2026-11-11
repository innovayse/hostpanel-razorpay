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

    /// <summary>Alphabetic and numeric codes are unique and well formed.</summary>
    [Fact]
    public void All_HasUniqueWellFormedCodes()
    {
        Assert.Equal(RazorpayCurrencies.All.Count, RazorpayCurrencies.All.Select(c => c.Alpha).Distinct().Count());
        Assert.Equal(RazorpayCurrencies.All.Count, RazorpayCurrencies.All.Select(c => c.Numeric).Distinct().Count());
        Assert.All(RazorpayCurrencies.All, c => Assert.Matches("^[A-Z]{3}$", c.Alpha));
        Assert.All(RazorpayCurrencies.All, c => Assert.Matches("^[0-9]{3}$", c.Numeric));
    }
}
