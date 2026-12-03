using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Razorpay.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Tests.Application;

/// <summary>Reading the settings: required values, the currency and its host code, and credentials that follow a change of settings.</summary>
public class RazorpayConfigurationTests
{
    /// <summary>A valid instruction.</summary>
    private static readonly PaymentInstruction Instruction = new("INV-1", 10000, "https://panel.example.com/return", null, null);

    /// <summary>Builds an override map.</summary>
    /// <param name="key">The setting key.</param>
    /// <param name="value">The value, or <see langword="null"/> to remove the setting.</param>
    /// <returns>The map.</returns>
    private static Dictionary<string, string?> With(string key, string? value)
    {
        return new Dictionary<string, string?> { [key] = value };
    }

    /// <summary>The currency code the host reads is the ISO numeric code of the configured currency, rupees by default.</summary>
    [Fact]
    public void CurrencyCode_IsTheNumericCodeOfTheConfiguredCurrency()
    {
        Assert.Equal("356", new GatewayHarness().Gateway.CurrencyCode);
        Assert.Equal("840", new GatewayHarness(With(RazorpayConfigKeys.Currency, "usd")).Gateway.CurrencyCode);
        Assert.Equal("356", new GatewayHarness(With(RazorpayConfigKeys.Currency, null)).Gateway.CurrencyCode);
    }

    /// <summary>The host's currency check accepts only the configured currency's numeric code, through the SDK's default of <see cref="IPaymentPlugin.AcceptsCurrency"/>, which compares with <see cref="IPaymentPlugin.CurrencyCode"/>.</summary>
    [Fact]
    public void AcceptsCurrency_AcceptsOnlyTheConfiguredCurrency()
    {
        IPaymentPlugin rupees = new GatewayHarness().Gateway;
        IPaymentPlugin dollars = new GatewayHarness(With(RazorpayConfigKeys.Currency, "USD")).Gateway;

        Assert.True(rupees.AcceptsCurrency("356"));
        Assert.False(rupees.AcceptsCurrency("840"));
        Assert.False(rupees.AcceptsCurrency("INR"));
        Assert.True(dollars.AcceptsCurrency("840"));
        Assert.False(dollars.AcceptsCurrency("356"));
    }

    /// <summary>The additional currencies are accepted next to the default one, and nothing else is.</summary>
    [Fact]
    public void AcceptsCurrency_AcceptsTheDefaultAndTheAdditionalCurrencies()
    {
        IPaymentPlugin gateway = new GatewayHarness(With(RazorpayConfigKeys.ExtraCurrencies, "USD, eur")).Gateway;

        Assert.True(gateway.AcceptsCurrency("356"));
        Assert.True(gateway.AcceptsCurrency("840"));
        Assert.True(gateway.AcceptsCurrency("978"));
        Assert.False(gateway.AcceptsCurrency("826"));
        Assert.Equal("356", gateway.CurrencyCode);
    }

    /// <summary>A code in the additional currencies that the plugin does not charge in is refused, naming the setting.</summary>
    [Fact]
    public void AcceptsCurrency_RefusesAnUnsupportedAdditionalCurrency()
    {
        IPaymentPlugin gateway = new GatewayHarness(With(RazorpayConfigKeys.ExtraCurrencies, "USD,XXX")).Gateway;

        var failure = Assert.Throws<InvalidOperationException>(() => gateway.AcceptsCurrency("840"));

        Assert.Contains(RazorpayConfigKeys.ExtraCurrencies, failure.Message, StringComparison.Ordinal);
    }

    /// <summary>A currency the plugin does not charge in is refused instead of guessed.</summary>
    [Fact]
    public void CurrencyCode_RefusesAnUnsupportedCurrency()
    {
        var harness = new GatewayHarness(With(RazorpayConfigKeys.Currency, "XXX"));

        Assert.Throws<InvalidOperationException>(() => harness.Gateway.CurrencyCode);
    }

    /// <summary>A missing key id or key secret stops the call before anything is sent, and the message names the setting but no value.</summary>
    /// <param name="key">The setting left out.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(RazorpayConfigKeys.KeyId)]
    [InlineData(RazorpayConfigKeys.KeySecret)]
    public async Task CreatePaymentAsync_RequiresTheCredentials(string key)
    {
        var harness = new GatewayHarness(With(key, null));

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Contains(key, failure.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.KeySecret, failure.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }
}
