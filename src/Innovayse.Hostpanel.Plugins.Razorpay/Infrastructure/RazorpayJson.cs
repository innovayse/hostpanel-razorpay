using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure;

/// <summary>How every JSON body of Razorpay is read, in one place: the API answers and the webhook bodies
/// alike.</summary>
internal static class RazorpayJson
{
    /// <summary>Reading options: property names are given on the wire records, and their case is not
    /// significant.</summary>
    public static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };
}
