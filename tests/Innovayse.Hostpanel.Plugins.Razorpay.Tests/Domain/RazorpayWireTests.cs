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
        Assert.Equal(RazorpayWebhookEventType.PaymentLinkPaid, RazorpayWire.Parse("payment_link.paid", RazorpayWebhookEventType.Unknown));
        Assert.Equal(RazorpayWebhookEventType.PaymentCaptured, RazorpayWire.Parse("payment.captured", RazorpayWebhookEventType.Unknown));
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
