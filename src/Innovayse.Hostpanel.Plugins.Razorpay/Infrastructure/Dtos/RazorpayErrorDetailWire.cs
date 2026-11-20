using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure.Dtos;

/// <summary>
/// The detail of a Razorpay error. The free text <c>description</c> can echo what the payer typed, so it is not read at all:
/// the machine members below are enough to recognise an unknown id.
/// </summary>
/// <param name="Code">The error code, for example <c>BAD_REQUEST_ERROR</c>.</param>
/// <param name="Reason">The short machine reason, for example <c>input_validation_failed</c>.</param>
/// <param name="Field">The name of the request field the error is about, for example <c>id</c>, or <see langword="null"/> when there is none.</param>
internal sealed record RazorpayErrorDetailWire(
    [property: JsonPropertyName("code")] string? Code,
    [property: JsonPropertyName("reason")] string? Reason,
    [property: JsonPropertyName("field")] string? Field);
