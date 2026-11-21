using Innovayse.Hostpanel.Plugins.Razorpay.Domain;
using Innovayse.Hostpanel.Plugins.Razorpay.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Tests.Domain;

/// <summary>Reading Razorpay's words into enums.</summary>
public class RazorpayWireTests
{
    /// <summary>Underscored and dotted words name the PascalCase member, in any case.</summary>
    [Fact]
    public void Parse_ReadsUnderscoredAndDottedWords()
    {
        Assert.Equal(RazorpayPaymentLinkStatus.PartiallyPaid, RazorpayWire.Parse("partially_paid", RazorpayPaymentLinkStatus.Unknown));
        Assert.Equal(RazorpayPaymentLinkStatus.Paid, RazorpayWire.Parse("PAID", RazorpayPaymentLinkStatus.Unknown));
    }

    /// <summary>An event name with a dot reads like an underscored word: the dot only separates the words.</summary>
    [Fact]
    public void Parse_ReadsAnEventNameWithDots()
    {
        const RazorpayWebhookEventType unknown = RazorpayWebhookEventType.Unknown;

        Assert.Equal(RazorpayWebhookEventType.PaymentLinkPaid, RazorpayWire.Parse("payment_link.paid", unknown));
        Assert.Equal(RazorpayWebhookEventType.PaymentLinkCancelled, RazorpayWire.Parse("payment_link.cancelled", unknown));
        Assert.Equal(unknown, RazorpayWire.Parse("refund.processed", unknown));
    }

    /// <summary>
    /// A comma separated list, a number or surrounding spaces are not read as a combination of members: <c>Created,Paid</c>
    /// would add up to the value of <c>Cancelled</c>, and a status must never turn into another one that way.
    /// </summary>
    /// <param name="raw">The malformed word.</param>
    [Theory]
    [InlineData("Created,Paid")]
    [InlineData("created, paid")]
    [InlineData("4")]
    [InlineData("0x4")]
    [InlineData(" paid")]
    [InlineData("paid ")]
    [InlineData("pa id")]
    public void Parse_AnswersTheFallbackForAWordThatIsNotOneMemberName(string raw)
    {
        Assert.Equal(RazorpayPaymentLinkStatus.Unknown, RazorpayWire.Parse(raw, RazorpayPaymentLinkStatus.Unknown));
    }

    /// <summary>An empty, numeric or unknown word answers the fallback.</summary>
    /// <param name="raw">The word as Razorpay might send it.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("_")]
    [InlineData("4")]
    [InlineData("settled")]
    public void Parse_AnswersTheFallbackForAWordNotUnderstood(string? raw)
    {
        Assert.Equal(RazorpayPaymentLinkStatus.Unknown, RazorpayWire.Parse(raw, RazorpayPaymentLinkStatus.Unknown));
    }
}
