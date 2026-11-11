using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure.Dtos;

/// <summary>
/// The detail of a Razorpay error. The free text <c>description</c> can echo what the payer typed, so it is only matched to
/// recognise an unknown id and is never stored or reported.
/// </summary>
/// <param name="Code">The error code, for example <c>BAD_REQUEST_ERROR</c>.</param>
/// <param name="Reason">The short machine reason, for example <c>input_validation_failed</c>.</param>
/// <param name="Description">The free text description Razorpay writes.</param>
internal sealed record RazorpayErrorDetailWire(
    [property: JsonPropertyName("code")] string? Code,
    [property: JsonPropertyName("reason")] string? Reason,
    [property: JsonPropertyName("description")] string? Description);
