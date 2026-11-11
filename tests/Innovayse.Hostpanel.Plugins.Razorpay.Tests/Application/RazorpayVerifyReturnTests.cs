using System.Security.Cryptography;
using System.Text;
using Innovayse.Hostpanel.Plugins.Razorpay.Domain;
using Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Razorpay.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Tests.Application;

/// <summary>The check of the signed parameters Razorpay appends to the return address.</summary>
public class RazorpayVerifyReturnTests
{
    /// <summary>Signs the return values the way Razorpay does, with the key secret and independently of the code under test.</summary>
    /// <param name="status">The link status in the parameters.</param>
    /// <returns>The signed parameters.</returns>
    private static RazorpayReturn Signed(string status)
    {
        var payload = $"{RazorpaySamples.LinkId}|INV-1001|{status}|{RazorpaySamples.PaymentId}";
        var signature = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(GatewayHarness.KeySecret), Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
        return new RazorpayReturn(RazorpaySamples.LinkId, "INV-1001", status, RazorpaySamples.PaymentId, signature);
    }

    /// <summary>Parameters signed with the account's key secret are accepted, without any call to Razorpay.</summary>
    [Fact]
    public void VerifyReturn_AcceptsParametersSignedWithTheKeySecret()
    {
        var harness = new GatewayHarness();

        Assert.True(harness.Gateway.VerifyReturn(Signed("paid")));
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>Parameters changed after signing are refused.</summary>
    [Fact]
    public void VerifyReturn_RefusesChangedParameters()
    {
        var harness = new GatewayHarness();

        Assert.False(harness.Gateway.VerifyReturn(Signed("created") with { Status = "paid" }));
    }

    /// <summary>Without a key secret nothing can be checked, and the message names the setting only.</summary>
    [Fact]
    public void VerifyReturn_RequiresTheKeySecret()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [RazorpayConfigKeys.KeySecret] = null });

        var failure = Assert.Throws<InvalidOperationException>(() => harness.Gateway.VerifyReturn(Signed("paid")));

        Assert.Contains(RazorpayConfigKeys.KeySecret, failure.Message, StringComparison.Ordinal);
    }
}
