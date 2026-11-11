using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure.Dtos;

/// <summary>The error body of a failed call: <c>{"error":{"code":...,"description":...,"reason":...}}</c>.</summary>
/// <param name="Error">The error detail, or <see langword="null"/> when the body is not a Razorpay error.</param>
internal sealed record RazorpayErrorWire([property: JsonPropertyName("error")] RazorpayErrorDetailWire? Error);
