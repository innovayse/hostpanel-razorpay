using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Razorpay.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Tests.Application;

/// <summary>Reading a payment's state: only a captured payment on a paid link counts as paid, and every unknown state waits.</summary>
public class RazorpayGetStatusTests
{
    /// <summary>Builds a harness whose link answers as given.</summary>
    /// <param name="status">The HTTP status of the answer.</param>
    /// <param name="body">The body of the answer.</param>
    /// <returns>The harness.</returns>
    private static GatewayHarness HarnessWith(HttpStatusCode status, string body)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, RazorpaySamples.LinkPath, status, body);
        return harness;
    }

    /// <summary>A paid link with a captured payment is paid, with the payment id, the amount in minor units and the numeric currency.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_APaidLinkWithACapturedPaymentIsPaid()
    {
        var harness = HarnessWith(HttpStatusCode.OK, RazorpaySamples.Link("paid", "captured"));

        var status = await harness.Gateway.GetStatusAsync(RazorpaySamples.LinkId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Paid, status.State);
        Assert.Equal(RazorpaySamples.PaymentId, status.TransactionId);
        Assert.Equal(125000, status.AmountMinor);
        Assert.Equal("356", status.Currency);
        Assert.Equal("paid/captured", status.RawStatus);
    }

    /// <summary>Links that are not finished, and statuses nobody knows, are pending.</summary>
    /// <param name="linkStatus">The link status word.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("created")]
    [InlineData("partially_paid")]
    [InlineData("settled")]
    public async Task GetStatusAsync_AnUnfinishedOrUnknownLinkIsPending(string linkStatus)
    {
        var harness = HarnessWith(HttpStatusCode.OK, RazorpaySamples.Link(linkStatus));

        var status = await harness.Gateway.GetStatusAsync(RazorpaySamples.LinkId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Null(status.TransactionId);
    }

    /// <summary>A paid link with no captured payment on it is never called paid.</summary>
    /// <param name="paymentStatus">The status of the payment on the link, or <see langword="null"/> for none.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("authorized")]
    [InlineData("failed")]
    [InlineData("refunded")]
    public async Task GetStatusAsync_APaidLinkWithoutACapturedPaymentIsPending(string? paymentStatus)
    {
        var harness = HarnessWith(HttpStatusCode.OK, RazorpaySamples.Link("paid", paymentStatus));

        var status = await harness.Gateway.GetStatusAsync(RazorpaySamples.LinkId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Null(status.TransactionId);
    }

    /// <summary>A link that expired or was cancelled is declined, so the host may open another payment.</summary>
    /// <param name="linkStatus">The link status word.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("expired")]
    [InlineData("cancelled")]
    public async Task GetStatusAsync_AnExpiredOrCancelledLinkIsDeclined(string linkStatus)
    {
        var harness = HarnessWith(HttpStatusCode.OK, RazorpaySamples.Link(linkStatus));

        var status = await harness.Gateway.GetStatusAsync(RazorpaySamples.LinkId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Declined, status.State);
    }

    /// <summary>The payment's amount and currency are reported as Razorpay states them, in the link's own currency.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_ReportsTheCurrencyOfTheLink()
    {
        var harness = HarnessWith(HttpStatusCode.OK, RazorpaySamples.Link("paid", "captured", 4999, "USD"));

        var status = await harness.Gateway.GetStatusAsync(RazorpaySamples.LinkId, CancellationToken.None);

        Assert.Equal(4999, status.AmountMinor);
        Assert.Equal("840", status.Currency);
    }

    /// <summary>A paid link whose payment reports no amount, a zero amount or a currency the plugin does not know is never paid, since the host would skip its check.</summary>
    /// <param name="amount">The amount of the payment, or <see langword="null"/> for none.</param>
    /// <param name="currency">The currency of the link.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null, "INR")]
    [InlineData(0L, "INR")]
    [InlineData(125000L, "XXX")]
    public async Task GetStatusAsync_APaidLinkWithoutAUsableAmountOrCurrencyIsPending(long? amount, string currency)
    {
        var harness = HarnessWith(HttpStatusCode.OK, RazorpaySamples.Link("paid", "captured", amount, currency));

        var status = await harness.Gateway.GetStatusAsync(RazorpaySamples.LinkId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Null(status.TransactionId);
        Assert.Null(status.AmountMinor);
        Assert.Null(status.Currency);
    }

    /// <summary>An id Razorpay says it does not know is declined, whether it answers 404 or a 400 that names the <c>id</c> field, and the status is read with the account's credentials.</summary>
    /// <param name="httpStatus">The HTTP status Razorpay answers for an unknown id.</param>
    /// <param name="field">The field the error names, or <see langword="null"/> for none.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.BadRequest, "id")]
    [InlineData(HttpStatusCode.NotFound, null)]
    public async Task GetStatusAsync_AnUnknownLinkIsDeclined(HttpStatusCode httpStatus, string? field)
    {
        var harness = HarnessWith(httpStatus, RazorpaySamples.Error(field: field));

        var status = await harness.Gateway.GetStatusAsync(RazorpaySamples.LinkId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Declined, status.State);
        Assert.NotNull(harness.Handler.Requests.Single().Headers["Authorization"]);
    }

    /// <summary>
    /// Any other 400 is not a decline: it is raised so the host asks again, since the link may well exist. The free text is
    /// never read, so a description that says the id does not exist decides nothing, and neither does another code or field.
    /// </summary>
    /// <param name="code">The error code.</param>
    /// <param name="field">The field the error names, or <see langword="null"/> for none.</param>
    /// <param name="description">The free text description.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("BAD_REQUEST_ERROR", null, "Authentication failed")]
    [InlineData("BAD_REQUEST_ERROR", null, "The id provided does not exist")]
    [InlineData("BAD_REQUEST_ERROR", "amount", "The id provided does not exist")]
    [InlineData("GATEWAY_ERROR", "id", "Authentication failed")]
    public async Task GetStatusAsync_AnotherBadRequestIsRaised(string code, string? field, string description)
    {
        var harness = HarnessWith(HttpStatusCode.BadRequest, RazorpaySamples.Error(code: code, description: description, field: field));

        var failure = await Assert.ThrowsAsync<RazorpayApiException>(() => harness.Gateway.GetStatusAsync(RazorpaySamples.LinkId, CancellationToken.None));

        Assert.False(failure.IsUnknownId);
        Assert.Equal(400, failure.HttpStatus);
    }

    /// <summary>An outage is raised so the host asks again, instead of being reported as a decline.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_AnOutageIsRaised()
    {
        var harness = HarnessWith(HttpStatusCode.InternalServerError, "{}");

        var failure = await Assert.ThrowsAsync<RazorpayApiException>(() => harness.Gateway.GetStatusAsync(RazorpaySamples.LinkId, CancellationToken.None));

        Assert.Equal(500, failure.HttpStatus);
    }

    /// <summary>An empty order id is refused before anything is sent.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_RefusesAnEmptyId()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(() => harness.Gateway.GetStatusAsync(" ", CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }
}
