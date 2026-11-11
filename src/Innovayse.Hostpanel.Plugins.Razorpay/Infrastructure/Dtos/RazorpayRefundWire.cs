using System.Text.Json;
using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.Razorpay.Domain;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure.Dtos;

/// <summary>A refund as the Payments API returns it (create and list).</summary>
/// <param name="Id">The refund id; the reference this plugin hands back to the host.</param>
/// <param name="Status">The refund status word, for example <c>processed</c>.</param>
/// <param name="Notes">The notes of the refund. Razorpay writes an object, or an empty array when there are no notes, so it is read as raw JSON.</param>
internal sealed record RazorpayRefundWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("notes")] JsonElement? Notes = null)
{
    /// <summary>Converts the wire refund into the plugin's own refund.</summary>
    /// <returns>The refund, with the host refund id read from the notes when they carry one.</returns>
    public RazorpayRefund ToDomain()
    {
        string? hostRefundId = null;
        if (Notes is { ValueKind: JsonValueKind.Object } notes
            && notes.TryGetProperty(RazorpayReferences.RefundNoteKey, out var note)
            && note.ValueKind == JsonValueKind.String)
        {
            hostRefundId = note.GetString();
        }

        return new RazorpayRefund(Id, Status, hostRefundId);
    }
}
