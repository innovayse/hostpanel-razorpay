using System.Security.Cryptography;
using System.Text;
using Innovayse.Hostpanel.Plugins.Razorpay.Domain;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Tests.Domain;

/// <summary>The webhook signature check: HMAC-SHA256 of the raw body under the webhook secret, as a hex
/// digest.</summary>
public class RazorpayWebhookSignatureTests
{
    /// <summary>The synthetic webhook secret.</summary>
    private const string Secret = "webhook-secret-VALUE";

    /// <summary>The synthetic body.</summary>
    private static readonly byte[] Body = Encoding.UTF8.GetBytes("{\"event\":\"payment_link.paid\"}");

    /// <summary>Signs a body the way Razorpay does.</summary>
    /// <param name="body">The raw body.</param>
    /// <param name="secret">The webhook secret.</param>
    /// <returns>The lower case hex digest.</returns>
    public static string Sign(byte[] body, string secret)
    {
        return Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), body)).ToLowerInvariant();
    }

    /// <summary>The digest of the body under the secret is accepted.</summary>
    [Fact]
    public void IsValid_AcceptsTheRightSignature()
    {
        Assert.True(RazorpayWebhookSignature.IsValid(Body, Sign(Body, Secret), Secret));
    }

    /// <summary>Upper case hex is the same digest and is accepted.</summary>
    [Fact]
    public void IsValid_AcceptsUpperCaseHex()
    {
        Assert.True(RazorpayWebhookSignature.IsValid(Body, Sign(Body, Secret).ToUpperInvariant(), Secret));
    }

    /// <summary>A digest made under another secret is refused.</summary>
    [Fact]
    public void IsValid_RefusesAWrongSecret()
    {
        Assert.False(RazorpayWebhookSignature.IsValid(Body, Sign(Body, "another-secret"), Secret));
    }

    /// <summary>A body changed after signing is refused.</summary>
    [Fact]
    public void IsValid_RefusesATamperedBody()
    {
        var tampered = Encoding.UTF8.GetBytes("{\"event\":\"payment_link.expired\"}");

        Assert.False(RazorpayWebhookSignature.IsValid(tampered, Sign(Body, Secret), Secret));
    }

    /// <summary>A header that is missing, empty, not hex or the wrong length is refused, and so is an empty
    /// secret.</summary>
    /// <param name="header">The header value.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-hex")]
    [InlineData("abc")]
    [InlineData("abcd")]
    public void IsValid_RefusesAHeaderThatIsNotADigest(string? header)
    {
        Assert.False(RazorpayWebhookSignature.IsValid(Body, header, Secret));
    }

    /// <summary>With no secret nothing is valid, even the digest made with an empty key.</summary>
    [Fact]
    public void IsValid_RefusesAnEmptySecret()
    {
        Assert.False(RazorpayWebhookSignature.IsValid(Body, Sign(Body, string.Empty), string.Empty));
    }
}
