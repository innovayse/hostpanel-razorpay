using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure.Dtos;

/// <summary>
/// The detail of a Razorpay error. Razorpay's free text <c>description</c> is deliberately not read: it can echo what the
/// payer typed, and the code and reason are enough to act on.
/// </summary>
/// <param name="Code">The error code, for example <c>BAD_REQUEST_ERROR</c>.</param>
/// <param name="Reason">The short machine reason, for example <c>input_validation_failed</c>.</param>
internal sealed record RazorpayErrorDetailWire(
    [property: JsonPropertyName("code")] string? Code,
    [property: JsonPropertyName("reason")] string? Reason);
