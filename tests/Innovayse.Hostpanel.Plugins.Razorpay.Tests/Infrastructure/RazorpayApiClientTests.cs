using System.Net;
using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure;
using Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Razorpay.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Tests.Infrastructure;

/// <summary>The API client on its own: paths, escaping, parsing of the vendor payloads and what a failure reveals.</summary>
public class RazorpayApiClientTests
{
    /// <summary>Builds a client over a fake Razorpay.</summary>
    /// <param name="handler">The fake Razorpay.</param>
    /// <returns>The client.</returns>
    private static RazorpayApiClient ClientOver(FakeHttpMessageHandler handler)
    {
        return new RazorpayApiClient(
            new HttpClient(handler),
            new PluginHttp(TimeProvider.System),
            new RazorpayClientOptions(GatewayHarness.KeyId, GatewayHarness.KeySecret),
            NullLogger.Instance);
    }

    /// <summary>An id is escaped before it is put in a path, so it can never change the path.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetPaymentLinkAsync_EscapesTheIdInThePath()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, "/v1/payment_links/a%2F..%2Fb", HttpStatusCode.OK, RazorpaySamples.Link("created"));

        await ClientOver(handler).GetPaymentLinkAsync("a/../b", CancellationToken.None);

        Assert.Single(handler.Requests);
    }

    /// <summary>A link answered with a null payments list reads as a link with no payments.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetPaymentLinkAsync_ReadsANullPaymentsListAsEmpty()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, RazorpaySamples.LinkPath, HttpStatusCode.OK, RazorpaySamples.Link("created"));

        var link = await ClientOver(handler).GetPaymentLinkAsync(RazorpaySamples.LinkId, CancellationToken.None);

        Assert.Empty(link.Payments);
        Assert.Equal("created", link.Status);
    }

    /// <summary>The refund list reads the host refund id from notes that are an object, and treats an empty array of notes as none.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ListRefundsAsync_ReadsNotesThatAreAnObjectOrAnEmptyArray()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get,
            RazorpaySamples.RefundsPath,
            HttpStatusCode.OK,
            RazorpaySamples.RefundList(RazorpaySamples.Refund("processed", "host-1", "rfnd_A"), RazorpaySamples.Refund("processed", null, "rfnd_B")));

        var refunds = await ClientOver(handler).ListRefundsAsync(RazorpaySamples.PaymentId, CancellationToken.None);

        Assert.Equal(new string?[] { "host-1", null }, refunds.Select(r => r.HostRefundId).ToArray());
    }

    /// <summary>A failure answer that is not JSON reports the status alone, and a credential never appears in the message.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetPaymentLinkAsync_AnHtmlFailureReportsTheStatusAlone()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, RazorpaySamples.LinkPath, HttpStatusCode.BadGateway, "<html>bad gateway</html>");

        var failure = await Assert.ThrowsAsync<RazorpayApiException>(
            () => ClientOver(handler).GetPaymentLinkAsync(RazorpaySamples.LinkId, CancellationToken.None));

        Assert.Equal(502, failure.HttpStatus);
        Assert.Null(failure.ErrorCode);
        Assert.DoesNotContain(GatewayHarness.KeySecret, failure.Message, StringComparison.Ordinal);
    }

    /// <summary>A dropped connection is a transport failure that keeps neither the address nor the cause.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetPaymentLinkAsync_ReportsABrokenConnectionAsATransportFailure()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Fail(
            HttpMethod.Get, RazorpaySamples.LinkPath, new HttpRequestException("connect to api.razorpay.com refused"));

        var failure = await Assert.ThrowsAsync<RazorpayApiException>(
            () => ClientOver(handler).GetPaymentLinkAsync(RazorpaySamples.LinkId, CancellationToken.None));

        Assert.Equal(RazorpayApiException.TransportFailure, failure.HttpStatus);
        Assert.Null(failure.InnerException);
        Assert.DoesNotContain("api.razorpay.com", failure.ToString(), StringComparison.Ordinal);
    }

    /// <summary>An answer larger than the size limit is refused as a transport failure, not read into memory.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetPaymentLinkAsync_RefusesABodyOverTheLimit()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, RazorpaySamples.LinkPath, HttpStatusCode.OK, new string('a', 1024 * 1024 + 1));

        var failure = await Assert.ThrowsAsync<RazorpayApiException>(
            () => ClientOver(handler).GetPaymentLinkAsync(RazorpaySamples.LinkId, CancellationToken.None));

        Assert.Equal(RazorpayApiException.TransportFailure, failure.HttpStatus);
    }

    /// <summary>The client of the host transport does not follow a redirect.</summary>
    /// <returns>A task that completes when the check has run.</returns>
    [Fact]
    public async Task HttpClient_DoesNotFollowARedirect()
    {
        await PluginHttpContract.AssertRedirectIsNotFollowedAsync(
            () => new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }));
    }

    /// <summary>The options hide the secret from their text form and compare by value.</summary>
    [Fact]
    public void Options_HideTheSecretAndCompareByValue()
    {
        var options = new RazorpayClientOptions("id", "very-secret");

        Assert.DoesNotContain("very-secret", options.ToString(), StringComparison.Ordinal);
        Assert.True(options.SameAs(new RazorpayClientOptions("id", "very-secret")));
        Assert.False(options.SameAs(new RazorpayClientOptions("id", "other")));
        Assert.False(options.SameAs(new RazorpayClientOptions("other", "very-secret")));
    }
}
