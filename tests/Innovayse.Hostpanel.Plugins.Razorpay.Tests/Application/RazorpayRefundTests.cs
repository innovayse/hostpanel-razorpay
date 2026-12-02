using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Razorpay.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Tests.Application;

/// <summary>
/// Refunds: the amount and the host's refund id reach Razorpay, a retry under the same id returns the first refund instead
/// of making another, and a refund that did not happen is raised.
/// </summary>
public class RazorpayRefundTests
{
    /// <summary>The host's refund id used by most tests.</summary>
    private const string HostRefundId = "refund-0001";

    /// <summary>Builds a harness for a paid link whose payment has the given status and whose refunds list is as given.</summary>
    /// <param name="paymentStatus">The status of the payment on the link.</param>
    /// <param name="existingRefunds">The refund objects Razorpay lists for the payment.</param>
    /// <returns>The harness.</returns>
    private static GatewayHarness HarnessWith(string paymentStatus = "captured", params string[] existingRefunds)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, RazorpaySamples.LinkPath, HttpStatusCode.OK, RazorpaySamples.Link("paid", paymentStatus));
        harness.Handler.Reply(HttpMethod.Get, RazorpaySamples.RefundsPath, HttpStatusCode.OK, RazorpaySamples.RefundList(existingRefunds));
        return harness;
    }

    /// <summary>Builds the instruction the host sends.</summary>
    /// <param name="amountMinor">The amount to refund.</param>
    /// <returns>The instruction.</returns>
    private static RefundInstruction Instruction(long amountMinor = 50000)
    {
        return new RefundInstruction(RazorpaySamples.LinkId, amountMinor, HostRefundId, 0);
    }

    /// <summary>A refund goes to the captured payment with the amount, and the host's refund id in the notes, and answers Razorpay's refund id.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_RefundsTheCapturedPaymentAndStoresTheHostRefundId()
    {
        var harness = HarnessWith();
        harness.Handler.Reply(HttpMethod.Post, RazorpaySamples.RefundPath, HttpStatusCode.OK, RazorpaySamples.Refund("processed", HostRefundId));

        var refundId = await harness.Gateway.RefundAsync(Instruction(), CancellationToken.None);

        Assert.Equal(RazorpaySamples.RefundId, refundId);
        using var body = JsonDocument.Parse(harness.Handler.Requests.Single(r => r.Path == RazorpaySamples.RefundPath).Body);
        Assert.Equal(50000, body.RootElement.GetProperty("amount").GetInt64());
        Assert.Equal(HostRefundId, body.RootElement.GetProperty("notes").GetProperty("hostpanelRefundId").GetString());
    }

    /// <summary>
    /// A refund of less than the captured amount is sent as that amount, not the whole payment; a second partial refund under another
    /// refund id is a second refund. Razorpay documents a partial refund as <c>amount</c> below the payment's:
    /// https://razorpay.com/docs/api/refunds/create-normal/.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_APartialRefundSendsOnlyThePartialAmount()
    {
        var harness = HarnessWith("captured");
        harness.Handler.Reply(HttpMethod.Post, RazorpaySamples.RefundPath, HttpStatusCode.OK, RazorpaySamples.Refund("processed", HostRefundId));

        var refundId = await harness.Gateway.RefundAsync(Instruction(30000), CancellationToken.None);

        Assert.Equal(RazorpaySamples.RefundId, refundId);
        var refunds = harness.Handler.Requests.Where(r => r.Method == HttpMethod.Post && r.Path == RazorpaySamples.RefundPath).ToList();
        var request = Assert.Single(refunds);
        using var body = JsonDocument.Parse(request.Body);
        Assert.Equal(30000, body.RootElement.GetProperty("amount").GetInt64());
        Assert.True(body.RootElement.GetProperty("amount").GetInt64() < 125000);
    }

    /// <summary>A retry whose refund id is already among the payment's refunds answers that refund and sends nothing.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_ARetryReturnsTheFirstRefundAndRefundsNothingAgain()
    {
        var harness = HarnessWith("captured", RazorpaySamples.Refund("processed", "another-refund", "rfnd_OTHER"), RazorpaySamples.Refund("processed", HostRefundId));

        var refundId = await harness.Gateway.RefundAsync(Instruction(), CancellationToken.None);

        Assert.Equal(RazorpaySamples.RefundId, refundId);
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Post, RazorpaySamples.RefundPath));
    }

    /// <summary>A retry still finds its refund after the first one took the whole payment.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_ARetryFindsItsRefundOnAFullyRefundedPayment()
    {
        var harness = HarnessWith("refunded", RazorpaySamples.Refund("processed", HostRefundId));

        var refundId = await harness.Gateway.RefundAsync(Instruction(125000), CancellationToken.None);

        Assert.Equal(RazorpaySamples.RefundId, refundId);
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Post, RazorpaySamples.RefundPath));
    }

    /// <summary>Another refund id is another refund: it is sent even though earlier refunds exist, and refunds without notes do not confuse the lookup.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_AnotherRefundIdIsANewRefund()
    {
        var harness = HarnessWith("captured", RazorpaySamples.Refund("processed", null, "rfnd_NONOTES"));
        harness.Handler.Reply(HttpMethod.Post, RazorpaySamples.RefundPath, HttpStatusCode.OK, RazorpaySamples.Refund("processed", HostRefundId));

        await harness.Gateway.RefundAsync(Instruction(), CancellationToken.None);

        Assert.Equal(1, harness.Handler.Count(HttpMethod.Post, RazorpaySamples.RefundPath));
    }

    /// <summary>An earlier refund under the same id that failed does not stand in for a refund: the retry is sent.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_AFailedEarlierRefundIsRetried()
    {
        var harness = HarnessWith("captured", RazorpaySamples.Refund("failed", HostRefundId, "rfnd_FAILED"));
        harness.Handler.Reply(HttpMethod.Post, RazorpaySamples.RefundPath, HttpStatusCode.OK, RazorpaySamples.Refund("pending", HostRefundId));

        var refundId = await harness.Gateway.RefundAsync(Instruction(), CancellationToken.None);

        Assert.Equal(RazorpaySamples.RefundId, refundId);
    }

    /// <summary>A pending refund is accepted, since the money will move back.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_APendingRefundIsAccepted()
    {
        var harness = HarnessWith();
        harness.Handler.Reply(HttpMethod.Post, RazorpaySamples.RefundPath, HttpStatusCode.OK, RazorpaySamples.Refund("pending", HostRefundId));

        Assert.Equal(RazorpaySamples.RefundId, await harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));
    }

    /// <summary>A refund Razorpay reports as failed, or in a state nobody knows, is raised and never reported as done.</summary>
    /// <param name="refundStatus">The refund status word.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("failed")]
    [InlineData("reversed")]
    public async Task RefundAsync_AFailedRefundIsRaised(string refundStatus)
    {
        var harness = HarnessWith();
        harness.Handler.Reply(HttpMethod.Post, RazorpaySamples.RefundPath, HttpStatusCode.OK, RazorpaySamples.Refund(refundStatus, HostRefundId));

        await Assert.ThrowsAsync<RazorpayApiException>(() => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));
    }

    /// <summary>Razorpay refusing the refund (for example more than was captured) is raised without its text.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_ARefusalIsRaisedWithoutTheBody()
    {
        var harness = HarnessWith();
        harness.Handler.Reply(HttpMethod.Post, RazorpaySamples.RefundPath, HttpStatusCode.BadRequest, RazorpaySamples.Error());

        var failure = await Assert.ThrowsAsync<RazorpayApiException>(() => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.DoesNotContain(RazorpaySamples.LeakMarker, failure.Message, StringComparison.Ordinal);
    }

    /// <summary>A link with no captured payment has nothing to refund, and nothing is sent.</summary>
    /// <param name="paymentStatus">The status of the payment on the link.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("authorized")]
    [InlineData("failed")]
    public async Task RefundAsync_ALinkWithoutACapturedPaymentCannotBeRefunded(string paymentStatus)
    {
        var harness = HarnessWith(paymentStatus);

        await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.Equal(0, harness.Handler.Count(HttpMethod.Post, RazorpaySamples.RefundPath));
    }

    /// <summary>The overload without a refund id never looks up an earlier refund and refunds a payment that is not yet refunded in full only.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_WithoutARefundIdAlwaysRefunds()
    {
        var harness = HarnessWith("captured", RazorpaySamples.Refund("processed", HostRefundId));
        harness.Handler.Reply(HttpMethod.Post, RazorpaySamples.RefundPath, HttpStatusCode.OK, RazorpaySamples.Refund("processed", "x"));

        await harness.Gateway.RefundAsync(RazorpaySamples.LinkId, 50000, CancellationToken.None);
        await harness.Gateway.RefundAsync(RazorpaySamples.LinkId, 50000, CancellationToken.None);

        Assert.Equal(2, harness.Handler.Count(HttpMethod.Post, RazorpaySamples.RefundPath));
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Get, RazorpaySamples.RefundsPath));
        var ids = harness.Handler.Requests
            .Where(r => r.Path == RazorpaySamples.RefundPath)
            .Select(r => JsonDocument.Parse(r.Body).RootElement.GetProperty("notes").GetProperty("hostpanelRefundId").GetString())
            .ToArray();
        Assert.NotEqual(ids[0], ids[1]);
    }

    /// <summary>The payment id the host hands back is refunded directly: the payment link is not read at all.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_ATransactionIdIsRefundedWithoutReadingTheLink()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, RazorpaySamples.RefundsPath, HttpStatusCode.OK, RazorpaySamples.RefundList());
        harness.Handler.Reply(
            HttpMethod.Post, RazorpaySamples.RefundPath, HttpStatusCode.OK, RazorpaySamples.Refund("processed", HostRefundId));

        var refundId = await harness.Gateway.RefundAsync(
            Instruction() with { TransactionId = RazorpaySamples.PaymentId }, CancellationToken.None);

        Assert.Equal(RazorpaySamples.RefundId, refundId);
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Get, RazorpaySamples.LinkPath));
        Assert.Equal(1, harness.Handler.Count(HttpMethod.Post, RazorpaySamples.RefundPath));
    }

    /// <summary>A retry with the transaction id still finds the first refund by the host's refund id.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_ARetryWithATransactionIdFindsTheFirstRefund()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            RazorpaySamples.RefundsPath,
            HttpStatusCode.OK,
            RazorpaySamples.RefundList(RazorpaySamples.Refund("processed", HostRefundId)));

        var refundId = await harness.Gateway.RefundAsync(
            Instruction() with { TransactionId = RazorpaySamples.PaymentId }, CancellationToken.None);

        Assert.Equal(RazorpaySamples.RefundId, refundId);
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Get, RazorpaySamples.LinkPath));
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Post, RazorpaySamples.RefundPath));
    }

    /// <summary>An older record or a host with no transaction id, null or blank, reads the link as before.</summary>
    /// <param name="transactionId">The transaction id the host sent.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public async Task RefundAsync_WithoutATransactionIdTheLinkIsRead(string? transactionId)
    {
        var harness = HarnessWith();
        harness.Handler.Reply(
            HttpMethod.Post, RazorpaySamples.RefundPath, HttpStatusCode.OK, RazorpaySamples.Refund("processed", HostRefundId));

        await harness.Gateway.RefundAsync(Instruction() with { TransactionId = transactionId }, CancellationToken.None);

        Assert.Equal(1, harness.Handler.Count(HttpMethod.Get, RazorpaySamples.LinkPath));
        Assert.Equal(1, harness.Handler.Count(HttpMethod.Post, RazorpaySamples.RefundPath));
    }

    /// <summary>A refund of nothing or less is refused before anything is sent.</summary>
    /// <param name="amountMinor">The amount.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task RefundAsync_RefusesAnAmountThatIsNotPositive(long amountMinor)
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => harness.Gateway.RefundAsync(Instruction(amountMinor), CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }
}
