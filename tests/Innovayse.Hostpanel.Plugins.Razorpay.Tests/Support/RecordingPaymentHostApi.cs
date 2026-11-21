using Hostpanel.Sdk.Plugins.Host;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Tests.Support;

/// <summary>A host API with the optional payment capability that records which gateway orders the plugin asked it to
/// read.</summary>
internal sealed class RecordingPaymentHostApi : StubHostApi, IPluginHostPaymentApi
{
    /// <summary>Gets the gateway order ids the plugin asked the host to read, in order.</summary>
    public List<string> Requested { get; } = [];

    /// <inheritdoc/>
    public Task RequestOrderReadAsync(string gatewayOrderId, CancellationToken ct)
    {
        Requested.Add(gatewayOrderId);
        return Task.CompletedTask;
    }
}
