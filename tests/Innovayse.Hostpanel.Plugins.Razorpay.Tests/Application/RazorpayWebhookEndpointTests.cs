using System.Security.Cryptography;
using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Razorpay.Domain.Webhooks;
using Innovayse.Hostpanel.Plugins.Razorpay.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Tests.Application;

/// <summary>
/// The webhook as the host delivers it: a callback call with the raw body and the headers, answered with a plain
/// acknowledgement. A delivery with a valid signature is accepted and recorded once, a forged or unsigned one is refused, a
/// redelivery is a no-op, and an event the plugin does not act on is acknowledged so Razorpay stops sending it.
/// </summary>
public class RazorpayWebhookEndpointTests
{
    /// <summary>A payment link paid event written the way Razorpay writes it, with spacing the plugin must not disturb.</summary>
    private const string PaidEvent =
        "{ \"entity\" : \"event\", \"event\":\"payment_link.paid\",\n"
        + "  \"payload\":{\"payment_link\":{\"entity\":{\"id\":\"" + RazorpaySamples.LinkId + "\",\"status\":\"paid\"}},"
        + "\"payment\":{\"entity\":{\"id\":\"" + RazorpaySamples.PaymentId + "\",\"status\":\"captured\"}}} }";

    /// <summary>The event id header of the sample delivery.</summary>
    private const string EventId = "evt_TEST000001";

    /// <summary>The plugin store the call carries.</summary>
    private readonly FakePluginStore _store = new();

    /// <summary>Signs a body the way Razorpay does, independently of the code under test.</summary>
    /// <param name="body">The body.</param>
    /// <param name="secret">The webhook secret.</param>
    /// <returns>The lower-case hexadecimal HMAC SHA-256.</returns>
    private static string Sign(string body, string secret = GatewayHarness.WebhookSecret)
    {
        return Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(body))).ToLowerInvariant();
    }

    /// <summary>Builds the callback call the host would forward.</summary>
    /// <param name="body">The raw body.</param>
    /// <param name="signature">The signature header, or <see langword="null"/> to send none.</param>
    /// <param name="eventId">The event id header, or <see langword="null"/> to send none.</param>
    /// <param name="area">The area the call is made through.</param>
    /// <param name="route">The declared route that matched.</param>
    /// <returns>The call.</returns>
    private PluginCall CallWith(
        string body,
        string? signature,
        string? eventId = EventId,
        PluginArea area = PluginArea.Callback,
        string route = "/webhook")
    {
        var headers = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["Content-Type"] = ["application/json"],
        };
        if (signature is not null)
        {
            headers["x-razorpay-signature"] = [signature];
        }

        if (eventId is not null)
        {
            headers["x-razorpay-event-id"] = [eventId];
        }

        return new PluginCall
        {
            Area = area,
            Method = PluginRouteMethod.Post,
            Route = route,
            Language = "en",
            Caller = new PluginCaller { UserRef = "callback" },
            Host = new FakePluginHost(),
            Store = _store,
            Headers = headers,
            Body = Encoding.UTF8.GetBytes(body),
            ContentType = "application/json",
        };
    }

    /// <summary>Reads the text of a raw reply.</summary>
    /// <param name="reply">The reply.</param>
    /// <returns>The body as text.</returns>
    private static string TextOf(PluginReply reply)
    {
        return Encoding.UTF8.GetString(reply.RawBody.Span);
    }

    /// <summary>A delivery with a valid signature is accepted with a plain 200, recorded once under its event id with the state it implies, and verified without any call to Razorpay.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_AcceptsADeliveryWithAValidSignature()
    {
        var harness = new GatewayHarness();

        var reply = await harness.Gateway.HandleAsync(CallWith(PaidEvent, Sign(PaidEvent)), CancellationToken.None);

        Assert.Equal(PluginReplyKind.Raw, reply.Kind);
        Assert.Equal(200, reply.Status);
        Assert.StartsWith("text/plain", reply.ContentType, StringComparison.Ordinal);
        Assert.Equal("OK", TextOf(reply));
        Assert.Equal($"PaymentLinkPaid;Paid;{RazorpaySamples.LinkId}", _store.Values["razorpay:event:" + EventId]);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>The signature is checked over the body exactly as received, spacing included.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_RefusesABodyChangedAfterSigning()
    {
        var harness = new GatewayHarness();

        var reply = await harness.Gateway.HandleAsync(CallWith(PaidEvent.Replace(" ", string.Empty, StringComparison.Ordinal), Sign(PaidEvent)), CancellationToken.None);

        Assert.Equal(400, reply.Status);
        Assert.Equal(0, _store.Writes);
    }

    /// <summary>A forged signature is refused with a plain 400 that says nothing about why, and nothing is recorded.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_RefusesAForgedSignature()
    {
        var harness = new GatewayHarness();

        var reply = await harness.Gateway.HandleAsync(CallWith(PaidEvent, Sign(PaidEvent, "attacker-secret")), CancellationToken.None);

        Assert.Equal(400, reply.Status);
        Assert.StartsWith("text/plain", reply.ContentType, StringComparison.Ordinal);
        Assert.Equal("Invalid signature", TextOf(reply));
        Assert.Equal(0, _store.Writes);
    }

    /// <summary>A request without the signature header is refused.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_RefusesARequestWithoutASignature()
    {
        var harness = new GatewayHarness();

        var reply = await harness.Gateway.HandleAsync(CallWith(PaidEvent, null), CancellationToken.None);

        Assert.Equal(400, reply.Status);
        Assert.Equal(0, _store.Writes);
    }

    /// <summary>Without a webhook secret nothing can be verified, so every delivery is refused and the answer does not repeat any secret.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_RefusesEverythingWhenNoWebhookSecretIsSaved()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { ["webhook_secret"] = null });

        var reply = await harness.Gateway.HandleAsync(CallWith(PaidEvent, Sign(PaidEvent)), CancellationToken.None);

        Assert.Equal(400, reply.Status);
        Assert.Equal("Webhook is not configured", TextOf(reply));
        Assert.DoesNotContain(GatewayHarness.WebhookSecret, TextOf(reply), StringComparison.Ordinal);
        Assert.Equal(0, _store.Writes);
    }

    /// <summary>A redelivery of the same event is answered 200 and changes nothing.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_DropsARedelivery()
    {
        var harness = new GatewayHarness();
        await harness.Gateway.HandleAsync(CallWith(PaidEvent, Sign(PaidEvent)), CancellationToken.None);

        var reply = await harness.Gateway.HandleAsync(CallWith(PaidEvent, Sign(PaidEvent)), CancellationToken.None);

        Assert.Equal(200, reply.Status);
        Assert.Equal(1, _store.Writes);
    }

    /// <summary>An event the plugin does not act on is acknowledged, so Razorpay stops sending it, and is not recorded.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_AcknowledgesAnEventItDoesNotActOn()
    {
        var harness = new GatewayHarness();
        const string body = "{\"event\":\"order.paid\",\"payload\":{}}";

        var reply = await harness.Gateway.HandleAsync(CallWith(body, Sign(body)), CancellationToken.None);

        Assert.Equal(200, reply.Status);
        Assert.Equal(0, _store.Writes);
    }

    /// <summary>A verified event without a usable id is acknowledged and not recorded.</summary>
    /// <param name="eventId">The event id header, or <see langword="null"/> for none.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("evt bad id")]
    public async Task HandleAsync_AcknowledgesAnEventWithoutAUsableId(string? eventId)
    {
        var harness = new GatewayHarness();

        var reply = await harness.Gateway.HandleAsync(CallWith(PaidEvent, Sign(PaidEvent), eventId), CancellationToken.None);

        Assert.Equal(200, reply.Status);
        Assert.Equal(0, _store.Writes);
    }

    /// <summary>A call that is not the declared callback route is answered with a problem and verifies nothing.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_AnswersAProblemForAnotherRoute()
    {
        var harness = new GatewayHarness();

        var reply = await harness.Gateway.HandleAsync(CallWith(PaidEvent, Sign(PaidEvent), route: "/other"), CancellationToken.None);

        Assert.Equal(PluginReplyKind.Problem, reply.Kind);
        Assert.Equal(404, reply.Status);
    }

    /// <summary>A signed body that is not valid UTF-8 passes the signature check, because the check runs over the raw bytes, and is then acknowledged and dropped as no event.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_ChecksTheRawBytesOfTheBody()
    {
        var harness = new GatewayHarness();
        byte[] raw = [0x7B, 0xFF, 0xFE, 0x7D];
        var signature = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(GatewayHarness.WebhookSecret), raw)).ToLowerInvariant();
        var template = CallWith(PaidEvent, signature);
        var rawCall = new PluginCall
        {
            Area = template.Area,
            Method = template.Method,
            Route = template.Route,
            Language = template.Language,
            Caller = template.Caller,
            Host = template.Host,
            Store = template.Store,
            Headers = template.Headers,
            Body = raw,
        };

        var reply = await harness.Gateway.HandleAsync(rawCall, CancellationToken.None);

        Assert.Equal(200, reply.Status);
        Assert.Equal(0, _store.Writes);
    }

    /// <summary>A delivery's text form hides its signature and its body.</summary>
    [Fact]
    public void Delivery_ToStringHidesTheSignatureAndTheBody()
    {
        var text = new RazorpayWebhookDelivery("secret-signature", EventId, Encoding.UTF8.GetBytes(PaidEvent)).ToString();

        Assert.DoesNotContain("secret-signature", text, StringComparison.Ordinal);
        Assert.DoesNotContain("payment_link", text, StringComparison.Ordinal);
    }
}
