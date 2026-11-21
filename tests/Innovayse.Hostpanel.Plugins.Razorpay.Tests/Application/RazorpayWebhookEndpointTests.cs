using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;
using Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Razorpay.Tests.Domain;
using Innovayse.Hostpanel.Plugins.Razorpay.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Tests.Application;

/// <summary>
/// The webhook callback: it is refused without a secret or with a bad signature, and a verified event only asks the
/// host to read the payment link, never settles anything itself.
/// </summary>
public class RazorpayWebhookEndpointTests
{
    /// <summary>The synthetic webhook secret.</summary>
    private const string Secret = "webhook-secret-VALUE";

    /// <summary>Builds a harness with the webhook secret set, or removed when <see langword="null"/>.</summary>
    /// <param name="secret">The webhook secret setting.</param>
    /// <returns>The harness.</returns>
    private static GatewayHarness HarnessWith(string? secret = Secret)
    {
        return new GatewayHarness(new Dictionary<string, string?> { [RazorpayConfigKeys.WebhookSecret] = secret });
    }

    /// <summary>Builds a webhook body for an event on the sample payment link.</summary>
    /// <param name="eventName">The event name.</param>
    /// <returns>The body text.</returns>
    private static string Body(string eventName)
    {
        return $$"""
            {"entity":"event","event":"{{eventName}}",
            "payload":{"payment_link":{"entity":{"id":"{{RazorpaySamples.LinkId}}","status":"paid"} } } }
            """;
    }

    /// <summary>Builds the callback call Razorpay's request becomes.</summary>
    /// <param name="body">The raw body text.</param>
    /// <param name="signature">The signature header value, or <see langword="null"/> for none.</param>
    /// <param name="host">The host API the call carries.</param>
    /// <returns>The call.</returns>
    private static PluginCall Call(string body, string? signature, IPluginHostApi host)
    {
        var headers = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
        if (signature is not null)
        {
            headers["X-Razorpay-Signature"] = [signature];
        }

        return new PluginCall
        {
            Area = PluginArea.Callback,
            Method = PluginRouteMethod.Post,
            Route = "/webhook",
            Language = "en",
            Caller = new PluginCaller { UserRef = "none" },
            Host = host,
            Store = new StubPluginStore(),
            Headers = headers,
            Body = Encoding.UTF8.GetBytes(body),
        };
    }

    /// <summary>Signs a body text with the sample secret.</summary>
    /// <param name="body">The body text.</param>
    /// <returns>The signature header value.</returns>
    private static string Signed(string body)
    {
        return RazorpayWebhookSignatureTests.Sign(Encoding.UTF8.GetBytes(body), Secret);
    }

    /// <summary>A verified payment link event asks the host once to read that link and is answered 200.</summary>
    /// <param name="eventName">The event name.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("payment_link.paid")]
    [InlineData("payment_link.expired")]
    [InlineData("payment_link.cancelled")]
    public async Task HandleAsync_AVerifiedEventAsksTheHostToReadTheLink(string eventName)
    {
        var host = new RecordingPaymentHostApi();
        var body = Body(eventName);

        var reply = await HarnessWith().Gateway.HandleAsync(Call(body, Signed(body), host), CancellationToken.None);

        Assert.Equal(PluginReplyKind.Raw, reply.Kind);
        Assert.Equal(200, reply.Status);
        Assert.Equal(new[] { RazorpaySamples.LinkId }, host.Requested);
    }

    /// <summary>A call with a bad or missing signature is refused and the host is not asked anything.</summary>
    /// <param name="signature">The signature header value.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0000")]
    public async Task HandleAsync_ABadSignatureIsRefusedAndNothingIsRequested(string? signature)
    {
        var host = new RecordingPaymentHostApi();

        var call = Call(Body("payment_link.paid"), signature, host);

        var reply = await HarnessWith().Gateway.HandleAsync(call, CancellationToken.None);

        Assert.Equal(PluginReplyKind.Problem, reply.Kind);
        Assert.Equal(403, reply.Status);
        Assert.Empty(host.Requested);
    }

    /// <summary>A body changed after it was signed is refused.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_ATamperedBodyIsRefused()
    {
        var host = new RecordingPaymentHostApi();
        var signature = Signed(Body("payment_link.expired"));

        var call = Call(Body("payment_link.paid"), signature, host);

        var reply = await HarnessWith().Gateway.HandleAsync(call, CancellationToken.None);

        Assert.Equal(403, reply.Status);
        Assert.Empty(host.Requested);
    }

    /// <summary>With no webhook secret set every call is refused, even one signed with an empty key.</summary>
    /// <param name="secret">The webhook secret setting.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task HandleAsync_WithoutASecretEveryCallIsRefused(string? secret)
    {
        var host = new RecordingPaymentHostApi();
        var body = Body("payment_link.paid");

        var call = Call(body, Signed(body), host);

        var reply = await HarnessWith(secret).Gateway.HandleAsync(call, CancellationToken.None);

        Assert.Equal(403, reply.Status);
        Assert.Empty(host.Requested);
    }

    /// <summary>A verified event this plugin does not use is answered 200 and asks nothing, so Razorpay does not retry
    /// it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_AnUnusedEventIsAnsweredOkWithoutARequest()
    {
        var host = new RecordingPaymentHostApi();
        var body = Body("refund.processed");

        var reply = await HarnessWith().Gateway.HandleAsync(Call(body, Signed(body), host), CancellationToken.None);

        Assert.Equal(200, reply.Status);
        Assert.Empty(host.Requested);
    }

    /// <summary>A verified body that is not the documented JSON is answered 200 and asks nothing.</summary>
    /// <param name="body">The verified body text.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("{\"event\":\"payment_link.paid\",\"payload\":{}}")]
    public async Task HandleAsync_AVerifiedBodyWithNoLinkIsAnsweredOkWithoutARequest(string body)
    {
        var host = new RecordingPaymentHostApi();

        var reply = await HarnessWith().Gateway.HandleAsync(Call(body, Signed(body), host), CancellationToken.None);

        Assert.Equal(200, reply.Status);
        Assert.Empty(host.Requested);
    }

    /// <summary>A host without the payment capability still gets 200: polling settles the payment.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_AHostWithoutThePaymentCapabilityIsStillAnsweredOk()
    {
        var body = Body("payment_link.paid");

        var call = Call(body, Signed(body), new StubHostApi());

        var reply = await HarnessWith().Gateway.HandleAsync(call, CancellationToken.None);

        Assert.Equal(200, reply.Status);
    }

    /// <summary>The callback never calls Razorpay: nothing is read or settled from the webhook itself.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_NeverCallsRazorpay()
    {
        var harness = HarnessWith();
        var body = Body("payment_link.paid");

        var call = Call(body, Signed(body), new RecordingPaymentHostApi());

        await harness.Gateway.HandleAsync(call, CancellationToken.None);

        Assert.Empty(harness.Handler.Requests);
    }
}
