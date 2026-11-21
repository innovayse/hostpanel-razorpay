using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Host;
using Innovayse.Hostpanel.Plugins.Razorpay.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Razorpay.Domain;
using Innovayse.Hostpanel.Plugins.Razorpay.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Application;

/// <summary>
/// The Razorpay webhook callback. It never settles a payment: a webhook with a valid signature is a hint that a payment
/// link changed, and the plugin only asks the host to read that link now. The host then calls
/// <see cref="RazorpayPaymentGateway.GetStatusAsync"/>, which reads Razorpay's own state. A host that lacks the
/// request, or ignores it, still settles the payment by its own polling.
/// </summary>
internal sealed class RazorpayWebhookEndpoint
{
    /// <summary>The header that carries the signature.</summary>
    private const string SignatureHeader = "X-Razorpay-Signature";

    /// <summary>The code of the refusal; one code for a missing secret and a bad signature, so a caller learns nothing
    /// about which.</summary>
    private const string RefusedCode = "webhook_refused";

    /// <summary>The HTTP status that refuses a caller.</summary>
    private const int ForbiddenStatus = 403;

    /// <summary>The HTTP status that tells Razorpay the event was received, so it stops retrying.</summary>
    private const int OkStatus = 200;

    /// <summary>The media type of the acknowledgement.</summary>
    private const string PlainText = "text/plain";

    /// <summary>The acknowledgement body.</summary>
    private static readonly byte[] Acknowledgement = Encoding.UTF8.GetBytes("ok");

    /// <summary>Reads the body of a verified webhook.</summary>
    private readonly IRazorpayWebhookParser _parser;

    /// <summary>Structured logger; a body, a signature and a secret are never logged.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes the endpoint.</summary>
    /// <param name="parser">Reads the body of a verified webhook.</param>
    /// <param name="logger">Structured logger.</param>
    public RazorpayWebhookEndpoint(IRazorpayWebhookParser parser, ILogger logger)
    {
        _parser = parser;
        _logger = logger;
    }

    /// <summary>
    /// Answers a webhook call. Without a webhook secret nothing is accepted. The signature is checked on the raw bytes
    /// before anything is parsed. Every verified event is answered 200, an unusable one included, because Razorpay
    /// retries any other answer for about a day and a retry would change nothing.
    /// </summary>
    /// <param name="call">The callback call.</param>
    /// <param name="secret">The webhook secret setting, read for this call; may be <see langword="null"/>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>403 for an unsigned or badly signed call, otherwise 200.</returns>
    public async Task<PluginReply> HandleAsync(PluginCall call, string? secret, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);

        var header = call.Headers.TryGetValue(SignatureHeader, out var values) ? values.FirstOrDefault() : null;
        if (string.IsNullOrEmpty(secret) || !RazorpayWebhookSignature.IsValid(call.Body.Span, header, secret))
        {
            _logger.LogWarning("A Razorpay webhook was refused: no webhook secret is set or the signature is wrong");
            return PluginReply.Problem(ForbiddenStatus, RefusedCode);
        }

        var webhook = _parser.Parse(call.Body.Span);
        if (webhook is { Type: not RazorpayWebhookEventType.Unknown } && call.Host is IPluginHostPaymentApi host)
        {
            await host.RequestOrderReadAsync(webhook.PaymentLinkId, ct);
        }

        return PluginReply.Raw(OkStatus, Acknowledgement, PlainText);
    }
}
