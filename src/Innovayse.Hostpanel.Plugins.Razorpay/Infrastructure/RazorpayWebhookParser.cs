using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Razorpay.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Razorpay.Domain;
using Innovayse.Hostpanel.Plugins.Razorpay.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure.Dtos;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure;

/// <summary>Reads Razorpay webhook bodies into <see cref="RazorpayWebhookEvent"/>.</summary>
internal sealed class RazorpayWebhookParser : IRazorpayWebhookParser
{
    /// <inheritdoc/>
    public RazorpayWebhookEvent? Parse(ReadOnlySpan<byte> body)
    {
        RazorpayWebhookWire? wire;
        try
        {
            wire = JsonSerializer.Deserialize<RazorpayWebhookWire>(body, RazorpayJson.Options);
        }
        catch (JsonException)
        {
            // A body that is not the documented JSON names no payment link; the caller treats it as no event.
            return null;
        }

        var linkId = wire?.Payload?.PaymentLink?.Entity?.Id;
        return string.IsNullOrWhiteSpace(linkId)
            ? null
            : new RazorpayWebhookEvent(RazorpayWire.Parse(wire!.Event, RazorpayWebhookEventType.Unknown), linkId);
    }
}
