using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Razorpay.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Tests.Application;

/// <summary>
/// Refunds that finish later (<see cref="IPaymentRefundStatePlugin"/>): a started refund reports whether Razorpay has
/// processed it, a read reports where it stands, and a refund that did not happen is never reported as started.
/// </summary>
public class RazorpayRefundStateTests
{
    /// <summary>The host's refund id used by these tests.</summary>
    private const string HostRefundId = "refund-0001";

    /// <summary>The instruction the host sends.</summary>
    private static readonly RefundInstruction Instruction = new(RazorpaySamples.LinkId, 50000, HostRefundId, 0);

    /// <summary>Builds a harness for a paid link with a captured payment and no earlier refunds.</summary>
    /// <returns>The harness.</returns>
    private static GatewayHarness Harness()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, RazorpaySamples.LinkPath, HttpStatusCode.OK, RazorpaySamples.Link("paid", "captured"));
        harness.Handler.Reply(HttpMethod.Get, RazorpaySamples.RefundsPath, HttpStatusCode.OK, RazorpaySamples.RefundList());
        return harness;
    }

    /// <summary>A refund Razorpay has processed starts as completed, and one it accepted for later starts as pending.</summary>
    /// <param name="status">The refund status word Razorpay answers.</param>
    /// <param name="expected">The state the host holds the refund in.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("processed", PaymentRefundState.Completed)]
    [InlineData("pending", PaymentRefundState.Pending)]
    public async Task StartRefundAsync_ReportsWhetherRazorpayProcessedTheRefund(string status, PaymentRefundState expected)
    {
        var harness = Harness();
        harness.Handler.Reply(HttpMethod.Post, RazorpaySamples.RefundPath, HttpStatusCode.OK, RazorpaySamples.Refund(status, HostRefundId));

        var result = await harness.Gateway.StartRefundAsync(Instruction, CancellationToken.None);

        Assert.Equal(expected, result.State);
        Assert.Equal(RazorpaySamples.RefundId, result.GatewayReference);
    }

    /// <summary>A retry under the same refund id answers the refund the first attempt made, with its current state, and refunds nothing again.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task StartRefundAsync_ARetryAnswersTheFirstRefund()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, RazorpaySamples.LinkPath, HttpStatusCode.OK, RazorpaySamples.Link("paid", "captured"));
        harness.Handler.Reply(
            HttpMethod.Get, RazorpaySamples.RefundsPath, HttpStatusCode.OK, RazorpaySamples.RefundList(RazorpaySamples.Refund("processed", HostRefundId)));

        var result = await harness.Gateway.StartRefundAsync(Instruction, CancellationToken.None);

        Assert.Equal(PaymentRefundState.Completed, result.State);
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Post, RazorpaySamples.RefundPath));
    }

    /// <summary>A refund that failed, or has a status nobody knows, is raised and never reported as started.</summary>
    /// <param name="status">The refund status word.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("failed")]
    [InlineData("mystery")]
    public async Task StartRefundAsync_RaisesARefundThatDidNotHappen(string status)
    {
        var harness = Harness();
        harness.Handler.Reply(HttpMethod.Post, RazorpaySamples.RefundPath, HttpStatusCode.OK, RazorpaySamples.Refund(status, HostRefundId));

        await Assert.ThrowsAsync<RazorpayApiException>(() => harness.Gateway.StartRefundAsync(Instruction, CancellationToken.None));
    }

    /// <summary>A read maps the three refund statuses to completed, pending and failed, and changes nothing at Razorpay.</summary>
    /// <param name="status">The refund status word.</param>
    /// <param name="expected">The state the host holds the refund in.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("processed", PaymentRefundState.Completed)]
    [InlineData("pending", PaymentRefundState.Pending)]
    [InlineData("failed", PaymentRefundState.Failed)]
    public async Task GetRefundStateAsync_ReadsWhereTheRefundStands(string status, PaymentRefundState expected)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, RazorpaySamples.RefundReadPath, HttpStatusCode.OK, RazorpaySamples.Refund(status, HostRefundId));

        var result = await harness.Gateway.GetRefundStateAsync(Instruction, RazorpaySamples.RefundId, CancellationToken.None);

        Assert.Equal(expected, result.State);
        Assert.Equal(RazorpaySamples.RefundId, result.GatewayReference);
        Assert.All(harness.Handler.Requests, r => Assert.Equal(HttpMethod.Get, r.Method));
    }

    /// <summary>A status this plugin does not know is an unknown state: raised so the host asks again, never guessed.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetRefundStateAsync_RaisesAnUnknownStatus()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, RazorpaySamples.RefundReadPath, HttpStatusCode.OK, RazorpaySamples.Refund("mystery", HostRefundId));

        await Assert.ThrowsAsync<RazorpayApiException>(
            () => harness.Gateway.GetRefundStateAsync(Instruction, RazorpaySamples.RefundId, CancellationToken.None));
    }

    /// <summary>A refusal from Razorpay on the read is raised without its free text.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetRefundStateAsync_RaisesARefusalWithoutItsText()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, RazorpaySamples.RefundReadPath, HttpStatusCode.BadRequest, RazorpaySamples.Error());

        var failure = await Assert.ThrowsAsync<RazorpayApiException>(
            () => harness.Gateway.GetRefundStateAsync(Instruction, RazorpaySamples.RefundId, CancellationToken.None));

        Assert.DoesNotContain(RazorpaySamples.LeakMarker, failure.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.KeySecret, failure.Message, StringComparison.Ordinal);
    }
}
