using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Razorpay.Domain;
using Innovayse.Hostpanel.Plugins.Razorpay.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Razorpay.Domain.Webhooks;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure.Webhooks;

/// <summary>Reads the fields this plugin needs out of a webhook event body.</summary>
internal static class RazorpayWebhookEventParser
{
    /// <summary>The member of the body that names the event, for example <c>payment.captured</c>.</summary>
    private const string EventMember = "event";

    /// <summary>The member of the body that holds the entities the event is about.</summary>
    private const string PayloadMember = "payload";

    /// <summary>The member of an entity wrapper that holds the entity itself.</summary>
    private const string EntityMember = "entity";

    /// <summary>The payload member that holds the payment.</summary>
    private const string PaymentMember = "payment";

    /// <summary>The payload member that holds the payment link.</summary>
    private const string PaymentLinkMember = "payment_link";

    /// <summary>The member of an entity that holds its id.</summary>
    private const string IdMember = "id";

    /// <summary>Parses an event body. Only call this for a delivery whose signature has matched.</summary>
    /// <param name="body">The raw event body, UTF-8 JSON bytes.</param>
    /// <param name="eventId">The event id from the delivery header.</param>
    /// <returns>The event, or <see langword="null"/> when the body is not JSON or names no event.</returns>
    public static RazorpayWebhookEvent? Parse(ReadOnlyMemory<byte> body, string? eventId)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || Text(root, EventMember) is not { Length: > 0 } name)
            {
                return null;
            }

            var type = RazorpayWire.Parse(name, RazorpayWebhookEventType.Unknown);
            var payload = Member(root, PayloadMember);
            var paymentId = IdOfEntity(payload, PaymentMember);
            var paymentLinkId = IdOfEntity(payload, PaymentLinkMember);
            return new RazorpayWebhookEvent(eventId, type, paymentId, paymentLinkId, StateOf(type));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Maps an event type to the payment state it implies. A failed payment attempt implies none, since the link stays open
    /// for another attempt, and a refund implies none: money moved back, and declined would tell the host the payment never
    /// happened.
    /// </summary>
    /// <param name="type">The event type.</param>
    /// <returns>The state, or <see langword="null"/> for a type that implies none.</returns>
    private static GatewayPaymentState? StateOf(RazorpayWebhookEventType type)
    {
        return type switch
        {
            RazorpayWebhookEventType.PaymentAuthorized => GatewayPaymentState.Pending,
            RazorpayWebhookEventType.PaymentCaptured => GatewayPaymentState.Paid,
            RazorpayWebhookEventType.PaymentLinkPaid => GatewayPaymentState.Paid,
            RazorpayWebhookEventType.PaymentLinkExpired => GatewayPaymentState.Declined,
            RazorpayWebhookEventType.PaymentLinkCancelled => GatewayPaymentState.Declined,
            _ => null,
        };
    }

    /// <summary>Finds the id of an entity inside the payload, as <c>payload.{name}.entity.id</c>.</summary>
    /// <param name="payload">The <c>payload</c> object, if the event has one.</param>
    /// <param name="name">The payload member that wraps the entity.</param>
    /// <returns>The id, or <see langword="null"/> when the payload has no such entity.</returns>
    private static string? IdOfEntity(JsonElement? payload, string name)
    {
        var wrapper = payload is { } p ? Member(p, name) : null;
        var entity = wrapper is { } w ? Member(w, EntityMember) : null;
        return entity is { } e ? Text(e, IdMember) : null;
    }

    /// <summary>Reads an object member of an object.</summary>
    /// <param name="element">The object.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The member, or <see langword="null"/> when it is missing or not an object.</returns>
    private static JsonElement? Member(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Object ? value : null;
    }

    /// <summary>Reads a string member of an object.</summary>
    /// <param name="element">The object.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The text, or <see langword="null"/> when the member is missing or not a string.</returns>
    private static string? Text(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }
}
