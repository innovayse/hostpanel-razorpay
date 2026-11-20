using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Razorpay.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Tests.Application;

/// <summary>Cancelling a payment link: only an unpaid link is cancelled, and the answer rests on the link's status, never on the text of a refusal.</summary>
public class RazorpayCancelPaymentTests
{
    /// <summary>Builds a harness whose link is read with the given status.</summary>
    /// <param name="linkStatus">The link status word the read answers.</param>
    /// <param name="paymentStatus">The status of the payment on the link, or <see langword="null"/> for none.</param>
    /// <returns>The harness.</returns>
    private static GatewayHarness HarnessWith(string linkStatus, string? paymentStatus = null)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, RazorpaySamples.LinkPath, HttpStatusCode.OK, RazorpaySamples.Link(linkStatus, paymentStatus));
        return harness;
    }

    /// <summary>A link nobody has paid is cancelled at Razorpay and the link id is the reference.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CancelPaymentAsync_CancelsAnUnpaidLink()
    {
        var harness = HarnessWith("created");
        harness.Handler.Reply(HttpMethod.Post, RazorpaySamples.CancelPath, HttpStatusCode.OK, RazorpaySamples.Link("cancelled"));

        var result = await harness.Gateway.CancelPaymentAsync(RazorpaySamples.LinkId, CancellationToken.None);

        Assert.Equal(PaymentCancelOutcome.Cancelled, result.Outcome);
        Assert.Equal(RazorpaySamples.LinkId, result.GatewayReference);
        Assert.Equal(1, harness.Handler.Count(HttpMethod.Post, RazorpaySamples.CancelPath));
        Assert.NotNull(harness.Handler.Requests.Last().Headers["Authorization"]);
    }

    /// <summary>A link that is already cancelled, or has lapsed, answers already cancelled and nothing is sent to cancel it.</summary>
    /// <param name="linkStatus">The link status word.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("cancelled")]
    [InlineData("expired")]
    public async Task CancelPaymentAsync_ALinkThatIsAlreadyDeadIsAlreadyCancelled(string linkStatus)
    {
        var harness = HarnessWith(linkStatus);

        var result = await harness.Gateway.CancelPaymentAsync(RazorpaySamples.LinkId, CancellationToken.None);

        Assert.Equal(PaymentCancelOutcome.AlreadyCancelled, result.Outcome);
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Post, RazorpaySamples.CancelPath));
    }

    /// <summary>A link that holds a payment, or has a status nobody knows, is not cancellable and nothing is sent to cancel it.</summary>
    /// <param name="linkStatus">The link status word.</param>
    /// <param name="paymentStatus">The status of the payment on the link, or <see langword="null"/> for none.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("paid", "captured")]
    [InlineData("partially_paid", "captured")]
    [InlineData("settled", null)]
    public async Task CancelPaymentAsync_APaidOrUnknownLinkIsNotCancellable(string linkStatus, string? paymentStatus)
    {
        var harness = HarnessWith(linkStatus, paymentStatus);

        var result = await harness.Gateway.CancelPaymentAsync(RazorpaySamples.LinkId, CancellationToken.None);

        Assert.Equal(PaymentCancelOutcome.NotCancellable, result.Outcome);
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Post, RazorpaySamples.CancelPath));
    }

    /// <summary>A refused cancel (a link paid between the read and the cancel) is raised, not reported as an outcome, and reveals no body text.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CancelPaymentAsync_ARefusedCancelIsRaised()
    {
        var harness = HarnessWith("created");
        harness.Handler.Reply(HttpMethod.Post, RazorpaySamples.CancelPath, HttpStatusCode.BadRequest, RazorpaySamples.Error());

        var failure = await Assert.ThrowsAsync<RazorpayApiException>(() => harness.Gateway.CancelPaymentAsync(RazorpaySamples.LinkId, CancellationToken.None));

        Assert.Equal(400, failure.HttpStatus);
        Assert.DoesNotContain(RazorpaySamples.LeakMarker, failure.Message, StringComparison.Ordinal);
    }

    /// <summary>A cancel that Razorpay answers with a link that is not cancelled is raised, never reported as cancelled.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CancelPaymentAsync_ALinkThatStaysOpenIsRaised()
    {
        var harness = HarnessWith("created");
        harness.Handler.Reply(HttpMethod.Post, RazorpaySamples.CancelPath, HttpStatusCode.OK, RazorpaySamples.Link("created"));

        await Assert.ThrowsAsync<RazorpayApiException>(() => harness.Gateway.CancelPaymentAsync(RazorpaySamples.LinkId, CancellationToken.None));
    }

    /// <summary>An empty order id is refused before anything is sent.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CancelPaymentAsync_RefusesAnEmptyId()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(() => harness.Gateway.CancelPaymentAsync(" ", CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }
}
