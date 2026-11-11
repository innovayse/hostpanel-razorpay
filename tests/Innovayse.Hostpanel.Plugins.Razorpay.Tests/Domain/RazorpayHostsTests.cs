using Innovayse.Hostpanel.Plugins.Razorpay.Domain;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Tests.Domain;

/// <summary>Which addresses count as Razorpay's own.</summary>
public class RazorpayHostsTests
{
    /// <summary>Only https addresses on Razorpay's domains are accepted; look-alike hosts, other schemes and junk are not.</summary>
    /// <param name="url">The address to check.</param>
    /// <param name="expected">Whether it counts as Razorpay's.</param>
    [Theory]
    [InlineData("https://rzp.io/i/abc", true)]
    [InlineData("https://razorpay.com/payment-link/plink_1", true)]
    [InlineData("https://pages.razorpay.com/x", true)]
    [InlineData("http://rzp.io/i/abc", false)]
    [InlineData("https://rzp.io.evil.example/i/abc", false)]
    [InlineData("https://evilrazorpay.com/x", false)]
    [InlineData("https://example.com/razorpay.com", false)]
    [InlineData("not a url", false)]
    [InlineData(null, false)]
    public void IsRazorpayHttpsUrl_AcceptsOnlyRazorpayHosts(string? url, bool expected)
    {
        Assert.Equal(expected, RazorpayHosts.IsRazorpayHttpsUrl(url));
    }
}
