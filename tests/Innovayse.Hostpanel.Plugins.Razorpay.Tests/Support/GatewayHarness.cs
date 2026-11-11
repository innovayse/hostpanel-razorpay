using Innovayse.Hostpanel.Plugins.Razorpay.Application;
using Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Tests.Support;

/// <summary>A gateway wired to the fake Razorpay with test settings, ready for one test.</summary>
internal sealed class GatewayHarness
{
    /// <summary>The key id every harness is configured with.</summary>
    public const string KeyId = "rzp_test_SYNTHETIC";

    /// <summary>The key secret every harness is configured with; tests assert it never leaks.</summary>
    public const string KeySecret = "test-key-secret-VALUE";

    /// <summary>The webhook secret every harness is configured with; tests assert it never leaks.</summary>
    public const string WebhookSecret = "test-webhook-secret-VALUE";

    /// <summary>Initializes the harness.</summary>
    /// <param name="overrides">Settings to replace; a <see langword="null"/> value removes the setting.</param>
    public GatewayHarness(IReadOnlyDictionary<string, string?>? overrides = null)
    {
        var settings = new Dictionary<string, string?>
        {
            [Key(RazorpayConfigKeys.KeyId)] = KeyId,
            [Key(RazorpayConfigKeys.KeySecret)] = KeySecret,
            [Key(RazorpayConfigKeys.WebhookSecret)] = WebhookSecret,
            [Key(RazorpayConfigKeys.Currency)] = "INR",
        };
        foreach (var (name, value) in overrides ?? new Dictionary<string, string?>())
        {
            settings[Key(name)] = value;
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        Gateway = new RazorpayPaymentGateway(configuration, NullLogger<RazorpayPaymentGateway>.Instance, new HttpClient(Handler));
    }

    /// <summary>Gets the fake Razorpay the gateway talks to.</summary>
    public FakeHttpMessageHandler Handler { get; } = new();

    /// <summary>Gets the gateway under test.</summary>
    public RazorpayPaymentGateway Gateway { get; }

    /// <summary>Builds the full configuration key of a setting, the way the SDK base class reads it.</summary>
    /// <param name="name">The setting key.</param>
    /// <returns>The key.</returns>
    private static string Key(string name)
    {
        return $"integration:{RazorpayPaymentGateway.PluginId}:{name}";
    }
}
