using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure.Dtos;

/// <summary>The answer of <c>GET /v1/payments/{id}/refunds</c>: a collection of refunds.</summary>
/// <param name="Items">The refunds; <see langword="null"/> when Razorpay sent none.</param>
internal sealed record RazorpayRefundListWire([property: JsonPropertyName("items")] IReadOnlyList<RazorpayRefundWire>? Items);
