namespace Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure.Configuration;

/// <summary>The setting keys of this plugin, exactly as <c>plugin.json</c> declares them.</summary>
internal static class RazorpayConfigKeys
{
    /// <summary>The key id of the Razorpay account; a <c>rzp_test_</c> id selects test mode and a <c>rzp_live_</c> id live mode.</summary>
    public const string KeyId = "key_id";

    /// <summary>The key secret of the Razorpay account; stored encrypted by the host.</summary>
    public const string KeySecret = "key_secret";

    /// <summary>The alphabetic ISO 4217 currency the plugin charges in.</summary>
    public const string Currency = "currency";

    /// <summary>
    /// Further alphabetic ISO 4217 currencies the plugin charges in besides <see cref="Currency"/>, separated by commas; empty
    /// means the plugin charges in the one currency only.
    /// </summary>
    public const string ExtraCurrencies = "extra_currencies";

    /// <summary>The secret of the webhook set up in the Razorpay dashboard; empty means the webhook is not used and is
    /// refused.</summary>
    public const string WebhookSecret = "webhook_secret";
}
