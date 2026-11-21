using Hostpanel.Sdk.Plugins.Store;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Tests.Support;

/// <summary>A plugin store the webhook never touches: every member refuses, so a call to one is a bug in the code under
/// test.</summary>
internal sealed class StubPluginStore : IPluginStore
{
    /// <inheritdoc/>
    public Task<string?> GetAsync(string key, CancellationToken ct)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public Task SetAsync(string key, string value, CancellationToken ct)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public Task<bool> RemoveAsync(string key, CancellationToken ct)
    {
        throw new NotSupportedException();
    }
}
