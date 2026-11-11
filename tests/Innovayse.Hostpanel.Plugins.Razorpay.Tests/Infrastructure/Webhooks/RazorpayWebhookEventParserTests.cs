using System.Text;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Razorpay.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure.Webhooks;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Tests.Infrastructure.Webhooks;

/// <summary>Reading the fields the plugin needs out of an event body.</summary>
public class RazorpayWebhookEventParserTests
{
    /// <summary>Each understood event type maps to the payment state it implies, or to none.</summary>
    /// <param name="name">The event name.</param>
    /// <param name="type">The expected event type.</param>
    /// <param name="state">The expected implied state, or <see langword="null"/> for none.</param>
    [Theory]
    [InlineData("payment.authorized", RazorpayWebhookEventType.PaymentAuthorized, GatewayPaymentState.Pending)]
    [InlineData("payment.captured", RazorpayWebhookEventType.PaymentCaptured, GatewayPaymentState.Paid)]
    [InlineData("payment.failed", RazorpayWebhookEventType.PaymentFailed, null)]
    [InlineData("payment_link.paid", RazorpayWebhookEventType.PaymentLinkPaid, GatewayPaymentState.Paid)]
    [InlineData("payment_link.expired", RazorpayWebhookEventType.PaymentLinkExpired, GatewayPaymentState.Declined)]
    [InlineData("payment_link.cancelled", RazorpayWebhookEventType.PaymentLinkCancelled, GatewayPaymentState.Declined)]
    [InlineData("refund.processed", RazorpayWebhookEventType.RefundProcessed, null)]
    [InlineData("refund.failed", RazorpayWebhookEventType.RefundFailed, null)]
    [InlineData("order.paid", RazorpayWebhookEventType.Unknown, null)]
    public void Parse_MapsTheEventTypeAndItsState(string name, RazorpayWebhookEventType type, GatewayPaymentState? state)
    {
        var parsed = RazorpayWebhookEventParser.Parse(Encoding.UTF8.GetBytes($"{{\"event\":\"{name}\"}}"), "evt_1");

        Assert.NotNull(parsed);
        Assert.Equal(type, parsed.Type);
        Assert.Equal(state, parsed.State);
        Assert.Equal("evt_1", parsed.Id);
    }

    /// <summary>The payment id and the payment link id are read from the entities of the payload.</summary>
    [Fact]
    public void Parse_ReadsThePaymentAndTheLinkFromThePayload()
    {
        const string body = "{\"event\":\"payment_link.paid\",\"payload\":{\"payment_link\":{\"entity\":{\"id\":\"plink_1\"}},\"payment\":{\"entity\":{\"id\":\"pay_1\"}}}}";

        var parsed = RazorpayWebhookEventParser.Parse(Encoding.UTF8.GetBytes(body), null);

        Assert.Equal("plink_1", parsed!.PaymentLinkId);
        Assert.Equal("pay_1", parsed.PaymentId);
        Assert.Null(parsed.Id);
    }

    /// <summary>An event with no payload, or a payload of the wrong shape, still parses with no ids.</summary>
    /// <param name="body">The event body.</param>
    [Theory]
    [InlineData("{\"event\":\"payment.captured\"}")]
    [InlineData("{\"event\":\"payment.captured\",\"payload\":[]}")]
    [InlineData("{\"event\":\"payment.captured\",\"payload\":{\"payment\":{\"entity\":\"x\"}}}")]
    public void Parse_ToleratesAMissingOrOddPayload(string body)
    {
        var parsed = RazorpayWebhookEventParser.Parse(Encoding.UTF8.GetBytes(body), "evt_1");

        Assert.NotNull(parsed);
        Assert.Null(parsed.PaymentId);
        Assert.Null(parsed.PaymentLinkId);
    }

    /// <summary>A body that is not a JSON object naming an event is not an event.</summary>
    /// <param name="body">The body.</param>
    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("{\"event\":\"\"}")]
    [InlineData("{\"event\":5}")]
    public void Parse_AnswersNullForAnythingThatIsNotAnEvent(string body)
    {
        Assert.Null(RazorpayWebhookEventParser.Parse(Encoding.UTF8.GetBytes(body), "evt_1"));
    }
}
