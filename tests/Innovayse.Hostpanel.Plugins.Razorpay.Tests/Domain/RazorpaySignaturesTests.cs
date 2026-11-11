using System.Text;
using Innovayse.Hostpanel.Plugins.Razorpay.Domain;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Tests.Domain;

/// <summary>The HMAC signature of a webhook delivery.</summary>
public class RazorpaySignaturesTests
{
    /// <summary>The webhook secret the samples are signed with.</summary>
    private const string Secret = "synthetic-webhook-secret";

    /// <summary>The body the samples are signed with.</summary>
    private static readonly byte[] Body = Encoding.UTF8.GetBytes("{\"event\":\"payment.captured\"}");

    /// <summary>The signature of a known text under a known key equals the published HMAC SHA-256 test vector.</summary>
    [Fact]
    public void Compute_MatchesTheKnownHmacVector()
    {
        var signature = RazorpaySignatures.Compute("key", Encoding.UTF8.GetBytes("The quick brown fox jumps over the lazy dog"));

        Assert.Equal("f7bc83f430538424b13298e6aa6fb143ef4d59a14946175997479dbc2d1a3cd8", signature);
    }

    /// <summary>A delivery signed with the webhook secret validates.</summary>
    [Fact]
    public void IsValidWebhook_AcceptsTheMatchingSignature()
    {
        Assert.True(RazorpaySignatures.IsValidWebhook(Secret, Body, RazorpaySignatures.Compute(Secret, Body)));
    }

    /// <summary>A body that is not valid UTF-8 is still checked over its exact bytes.</summary>
    [Fact]
    public void IsValidWebhook_ChecksTheExactBytesOfABodyThatIsNotUtf8()
    {
        byte[] raw = [0x7B, 0xFF, 0xFE, 0x7D];

        Assert.True(RazorpaySignatures.IsValidWebhook(Secret, raw, RazorpaySignatures.Compute(Secret, raw)));
    }

    /// <summary>A changed body, another secret, a missing secret and a missing or empty signature are all refused.</summary>
    /// <param name="secret">The secret to check with.</param>
    /// <param name="useRealSignature">Whether to present the genuine signature of the body; otherwise <paramref name="signature"/> is used.</param>
    /// <param name="signature">The signature to present when the genuine one is not used.</param>
    /// <param name="changeBody">Whether the checked body differs from the signed one.</param>
    [Theory]
    [InlineData(Secret, true, null, true)]
    [InlineData("another-secret", true, null, false)]
    [InlineData("", true, null, false)]
    [InlineData(null, true, null, false)]
    [InlineData(Secret, false, null, false)]
    [InlineData(Secret, false, "", false)]
    [InlineData(Secret, false, "deadbeef", false)]
    public void IsValidWebhook_RefusesEverythingElse(string? secret, bool useRealSignature, string? signature, bool changeBody)
    {
        var presented = useRealSignature ? RazorpaySignatures.Compute(Secret, Body) : signature;
        byte[] checkedBody = changeBody ? [.. Body, (byte)' '] : Body;

        Assert.False(RazorpaySignatures.IsValidWebhook(secret, checkedBody, presented));
    }

    /// <summary>The hexadecimal signature is accepted in upper case too.</summary>
    [Fact]
    public void IsValidWebhook_IgnoresTheCaseOfTheHexadecimal()
    {
        Assert.True(RazorpaySignatures.IsValidWebhook(Secret, Body, RazorpaySignatures.Compute(Secret, Body).ToUpperInvariant()));
    }
}
