using Innovayse.Hostpanel.Plugins.Razorpay.Domain;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Tests.Domain;

/// <summary>The HMAC signatures of a webhook delivery and of a payment link return.</summary>
public class RazorpaySignaturesTests
{
    /// <summary>The secret the return samples are signed with.</summary>
    private const string Secret = "synthetic-key-secret";

    /// <summary>The body the webhook samples are signed with.</summary>
    private const string Body = "{\"event\":\"payment.captured\"}";

    /// <summary>Builds a return signed the way Razorpay signs it.</summary>
    /// <param name="status">The link status in the parameters.</param>
    /// <returns>The parameters with a matching signature.</returns>
    private static RazorpayReturn SignedReturn(string status = "paid")
    {
        var signature = RazorpaySignatures.Compute(Secret, $"plink_1|REF-1|{status}|pay_1");
        return new RazorpayReturn("plink_1", "REF-1", status, "pay_1", signature);
    }

    /// <summary>The signature of a known text under a known key equals the published HMAC SHA-256 test vector.</summary>
    [Fact]
    public void Compute_MatchesTheKnownHmacVector()
    {
        var signature = RazorpaySignatures.Compute("key", "The quick brown fox jumps over the lazy dog");

        Assert.Equal("f7bc83f430538424b13298e6aa6fb143ef4d59a14946175997479dbc2d1a3cd8", signature);
    }

    /// <summary>A delivery signed with the webhook secret validates.</summary>
    [Fact]
    public void IsValidWebhook_AcceptsTheMatchingSignature()
    {
        Assert.True(RazorpaySignatures.IsValidWebhook(Secret, Body, RazorpaySignatures.Compute(Secret, Body)));
    }

    /// <summary>A changed body, another secret, a missing secret and a missing or empty signature are all refused.</summary>
    /// <param name="secret">The secret to check with.</param>
    /// <param name="body">The body to check.</param>
    /// <param name="useRealSignature">Whether to present the genuine signature of <see cref="Body"/>; otherwise <paramref name="signature"/> is used.</param>
    /// <param name="signature">The signature to present when the genuine one is not used.</param>
    [Theory]
    [InlineData(Secret, Body + " ", true, null)]
    [InlineData("another-secret", Body, true, null)]
    [InlineData("", Body, true, null)]
    [InlineData(null, Body, true, null)]
    [InlineData(Secret, Body, false, null)]
    [InlineData(Secret, Body, false, "")]
    [InlineData(Secret, Body, false, "deadbeef")]
    public void IsValidWebhook_RefusesEverythingElse(string? secret, string body, bool useRealSignature, string? signature)
    {
        var presented = useRealSignature ? RazorpaySignatures.Compute(Secret, Body) : signature;

        Assert.False(RazorpaySignatures.IsValidWebhook(secret, body, presented));
    }

    /// <summary>The hexadecimal signature is accepted in upper case too.</summary>
    [Fact]
    public void IsValidWebhook_IgnoresTheCaseOfTheHexadecimal()
    {
        Assert.True(RazorpaySignatures.IsValidWebhook(Secret, Body, RazorpaySignatures.Compute(Secret, Body).ToUpperInvariant()));
    }

    /// <summary>A return signed over link, reference, status and payment validates.</summary>
    [Fact]
    public void IsValidReturn_AcceptsTheMatchingSignature()
    {
        Assert.True(RazorpaySignatures.IsValidReturn(Secret, SignedReturn()));
    }

    /// <summary>A return whose status was changed after signing is refused.</summary>
    [Fact]
    public void IsValidReturn_RefusesATamperedStatus()
    {
        var tampered = SignedReturn("created") with { Status = "paid" };

        Assert.False(RazorpaySignatures.IsValidReturn(Secret, tampered));
    }

    /// <summary>A return checked with another secret is refused.</summary>
    [Fact]
    public void IsValidReturn_RefusesAnotherSecret()
    {
        Assert.False(RazorpaySignatures.IsValidReturn("another-secret", SignedReturn()));
    }

    /// <summary>A return missing the link, the status, the payment or the signature is refused.</summary>
    [Fact]
    public void IsValidReturn_RefusesMissingParameters()
    {
        var good = SignedReturn();

        Assert.False(RazorpaySignatures.IsValidReturn(Secret, good with { PaymentLinkId = null }));
        Assert.False(RazorpaySignatures.IsValidReturn(Secret, good with { Status = "" }));
        Assert.False(RazorpaySignatures.IsValidReturn(Secret, good with { PaymentId = null }));
        Assert.False(RazorpaySignatures.IsValidReturn(Secret, good with { Signature = null }));
    }

    /// <summary>A link made without a reference is signed over the empty text, so a missing reference validates against that signature.</summary>
    [Fact]
    public void IsValidReturn_TreatsAMissingReferenceAsEmpty()
    {
        var signature = RazorpaySignatures.Compute(Secret, "plink_1||paid|pay_1");

        Assert.True(RazorpaySignatures.IsValidReturn(Secret, new RazorpayReturn("plink_1", null, "paid", "pay_1", signature)));
    }

    /// <summary>The return parameters are read from the query under Razorpay's parameter names.</summary>
    [Fact]
    public void FromQuery_ReadsTheRazorpayParameters()
    {
        var query = new Dictionary<string, string>
        {
            ["razorpay_payment_link_id"] = "plink_1",
            ["razorpay_payment_link_reference_id"] = "REF-1",
            ["razorpay_payment_link_status"] = "paid",
            ["razorpay_payment_id"] = "pay_1",
            ["razorpay_signature"] = "sig",
        };

        Assert.Equal(new RazorpayReturn("plink_1", "REF-1", "paid", "pay_1", "sig"), RazorpayReturn.FromQuery(query));
    }
}
