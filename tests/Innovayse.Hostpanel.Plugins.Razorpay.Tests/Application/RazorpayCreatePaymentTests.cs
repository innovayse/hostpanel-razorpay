using System.Net;
using System.Text;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Razorpay.Application;
using Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Razorpay.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Tests.Application;

/// <summary>Starting a payment: the payment link request, the redirect handed to the host, and what a refusal reveals.</summary>
public class RazorpayCreatePaymentTests
{
    /// <summary>A valid instruction for 1250.00 rupees.</summary>
    private static readonly PaymentInstruction Instruction =
        new("INV-1001", 125000, "https://panel.example.com/return", "Hosting, one month", "en");

    /// <summary>The link request carries the amount in minor units, the currency, the reference, the callback and no partial payment, with basic authentication.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_PostsAFullAmountPaymentLink()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Post, RazorpaySamples.LinksPath, HttpStatusCode.OK, RazorpaySamples.Created);

        await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        var sent = Assert.Single(harness.Handler.Requests);
        Assert.Equal("api.razorpay.com", sent.Host);
        var expectedCredentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{GatewayHarness.KeyId}:{GatewayHarness.KeySecret}"));
        Assert.Equal($"Basic {expectedCredentials}", sent.Headers["Authorization"]);
        using var body = JsonDocument.Parse(sent.Body);
        var root = body.RootElement;
        Assert.Equal(125000, root.GetProperty("amount").GetInt64());
        Assert.Equal("INR", root.GetProperty("currency").GetString());
        Assert.False(root.GetProperty("accept_partial").GetBoolean());
        Assert.Equal("INV-1001", root.GetProperty("reference_id").GetString());
        Assert.Equal("https://panel.example.com/return", root.GetProperty("callback_url").GetString());
        Assert.Equal("get", root.GetProperty("callback_method").GetString());
        Assert.Equal("Hosting, one month", root.GetProperty("description").GetString());
        Assert.False(root.GetProperty("reminder_enable").GetBoolean());
    }

    /// <summary>An instruction in an additional currency creates the link in that currency, not in the default one.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_ChargesTheInstructionsOwnCurrency()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { ["extra_currencies"] = "USD" });
        harness.Handler.Reply(HttpMethod.Post, RazorpaySamples.LinksPath, HttpStatusCode.OK, RazorpaySamples.Created);

        await harness.Gateway.CreatePaymentAsync(Instruction with { Currency = "840" }, CancellationToken.None);

        using var body = JsonDocument.Parse(harness.Handler.Requests.Single().Body);
        Assert.Equal("USD", body.RootElement.GetProperty("currency").GetString());
    }

    /// <summary>A host that sends no currency gets the default one, as before.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_UsesTheDefaultCurrencyWhenTheInstructionHasNone()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { ["currency"] = "EUR" });
        harness.Handler.Reply(HttpMethod.Post, RazorpaySamples.LinksPath, HttpStatusCode.OK, RazorpaySamples.Created);

        await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        using var body = JsonDocument.Parse(harness.Handler.Requests.Single().Body);
        Assert.Equal("EUR", body.RootElement.GetProperty("currency").GetString());
    }

    /// <summary>An instruction in a currency the plugin is not set up for is refused before anything is sent.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_RefusesACurrencyThatIsNotConfigured()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction with { Currency = "840" }, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>The host receives the link id as the gateway order id and the hosted page as the redirect.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_ReturnsTheLinkIdAndTheHostedPage()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Post, RazorpaySamples.LinksPath, HttpStatusCode.OK, RazorpaySamples.Created);

        var session = await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        Assert.Equal(RazorpaySamples.LinkId, session.GatewayOrderId);
        Assert.Equal(RazorpaySamples.ShortUrl, session.RedirectUrl);
    }

    /// <summary>An order number longer than Razorpay's reference limit is sent as a 40 character digest, never cut.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_DigestsAnOrderNumberThatIsTooLongForAReference()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Post, RazorpaySamples.LinksPath, HttpStatusCode.OK, RazorpaySamples.Created);

        await harness.Gateway.CreatePaymentAsync(Instruction with { OrderNumber = new string('9', 70) }, CancellationToken.None);

        using var body = JsonDocument.Parse(harness.Handler.Requests.Single().Body);
        Assert.Equal(40, body.RootElement.GetProperty("reference_id").GetString()!.Length);
    }

    /// <summary>A description is optional: without one the request has none.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_OmitsAnEmptyDescription()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Post, RazorpaySamples.LinksPath, HttpStatusCode.OK, RazorpaySamples.Created);

        await harness.Gateway.CreatePaymentAsync(Instruction with { Description = null }, CancellationToken.None);

        using var body = JsonDocument.Parse(harness.Handler.Requests.Single().Body);
        Assert.False(body.RootElement.TryGetProperty("description", out _));
    }

    /// <summary>The link stops being payable after its lifetime: <c>expire_by</c> is the Unix time of now plus the lifetime.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_SendsTheMomentTheLinkStopsBeingPayable()
    {
        var now = new DateTimeOffset(2026, 11, 20, 10, 0, 0, TimeSpan.Zero);
        var harness = new GatewayHarness(timeProvider: new FixedTimeProvider(now));
        harness.Handler.Reply(HttpMethod.Post, RazorpaySamples.LinksPath, HttpStatusCode.OK, RazorpaySamples.Created);

        await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        using var body = JsonDocument.Parse(harness.Handler.Requests.Single().Body);
        var expected = (now + RazorpayPaymentGateway.LinkLifetime).ToUnixTimeSeconds();
        Assert.Equal(expected, body.RootElement.GetProperty("expire_by").GetInt64());
    }

    /// <summary>The payer's e-mail address prefills the customer, and no notification is requested for it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_PrefillsTheCustomerEmail()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Post, RazorpaySamples.LinksPath, HttpStatusCode.OK, RazorpaySamples.Created);

        await harness.Gateway.CreatePaymentAsync(Instruction with { PayerEmail = "payer@example.com" }, CancellationToken.None);

        using var body = JsonDocument.Parse(harness.Handler.Requests.Single().Body);
        Assert.Equal("payer@example.com", body.RootElement.GetProperty("customer").GetProperty("email").GetString());
        Assert.False(body.RootElement.TryGetProperty("notify", out _));
    }

    /// <summary>A host that knows no address leaves the customer out of the request.</summary>
    /// <param name="email">The payer e-mail the host sent.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public async Task CreatePaymentAsync_OmitsTheCustomerWithoutAnEmail(string? email)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Post, RazorpaySamples.LinksPath, HttpStatusCode.OK, RazorpaySamples.Created);

        await harness.Gateway.CreatePaymentAsync(Instruction with { PayerEmail = email }, CancellationToken.None);

        using var body = JsonDocument.Parse(harness.Handler.Requests.Single().Body);
        Assert.False(body.RootElement.TryGetProperty("customer", out _));
    }

    /// <summary>The payer's name and a phone number Razorpay accepts prefill the customer together with the e-mail
    /// address.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_PrefillsTheCustomerNameEmailAndPhone()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Post, RazorpaySamples.LinksPath, HttpStatusCode.OK, RazorpaySamples.Created);

        await harness.Gateway.CreatePaymentAsync(
            Instruction with
            {
                PayerName = "Asha Rao",
                PayerEmail = "payer@example.com",
                PayerPhone = "+91 98765-43210",
            },
            CancellationToken.None);

        using var body = JsonDocument.Parse(harness.Handler.Requests.Single().Body);
        var customer = body.RootElement.GetProperty("customer");
        Assert.Equal("Asha Rao", customer.GetProperty("name").GetString());
        Assert.Equal("payer@example.com", customer.GetProperty("email").GetString());
        Assert.Equal("+919876543210", customer.GetProperty("contact").GetString());
    }

    /// <summary>Each payer detail on its own makes a customer with that member alone.</summary>
    /// <param name="name">The payer name the host sent.</param>
    /// <param name="phone">The payer phone the host sent.</param>
    /// <param name="member">The one member the customer must carry.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("Asha Rao", null, "name")]
    [InlineData(null, "+919876543210", "contact")]
    public async Task CreatePaymentAsync_AloneEachPayerDetailMakesACustomer(string? name, string? phone, string member)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Post, RazorpaySamples.LinksPath, HttpStatusCode.OK, RazorpaySamples.Created);

        await harness.Gateway.CreatePaymentAsync(
            Instruction with { PayerName = name, PayerPhone = phone }, CancellationToken.None);

        using var body = JsonDocument.Parse(harness.Handler.Requests.Single().Body);
        var customer = body.RootElement.GetProperty("customer");
        Assert.Equal(member, Assert.Single(customer.EnumerateObject()).Name);
    }

    /// <summary>A phone number Razorpay would refuse is left out, and with nothing else known so is the
    /// customer.</summary>
    /// <param name="phone">The phone as the client typed it.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("9876543210")]
    [InlineData("call me")]
    [InlineData("+12")]
    public async Task CreatePaymentAsync_LeavesOutAPhoneRazorpayWouldRefuse(string phone)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Post, RazorpaySamples.LinksPath, HttpStatusCode.OK, RazorpaySamples.Created);

        await harness.Gateway.CreatePaymentAsync(Instruction with { PayerPhone = phone }, CancellationToken.None);

        using var body = JsonDocument.Parse(harness.Handler.Requests.Single().Body);
        Assert.False(body.RootElement.TryGetProperty("customer", out _));
    }

    /// <summary>A return address that is not https is refused before anything is sent.</summary>
    /// <param name="returnUrl">The return address.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("http://panel.example.com/return")]
    [InlineData("/return")]
    [InlineData("")]
    public async Task CreatePaymentAsync_RefusesAReturnAddressThatIsNotHttps(string returnUrl)
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction with { ReturnUrl = returnUrl }, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A payer is never sent to an address outside Razorpay, whatever the answer names.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_RefusesAForeignRedirectAddress()
    {
        var harness = new GatewayHarness();
        var foreign = RazorpaySamples.Created.Replace(RazorpaySamples.ShortUrl, "https://evil.example.com/pay", StringComparison.Ordinal);
        harness.Handler.Reply(HttpMethod.Post, RazorpaySamples.LinksPath, HttpStatusCode.OK, foreign);

        await Assert.ThrowsAsync<RazorpayApiException>(() => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));
    }

    /// <summary>A refusal raises a typed exception that carries the status, code and reason, and repeats neither the body text nor a credential.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_ARefusalRevealsNeitherTheBodyNorACredential()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Post, RazorpaySamples.LinksPath, HttpStatusCode.BadRequest, RazorpaySamples.Error());

        var failure = await Assert.ThrowsAsync<RazorpayApiException>(() => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Equal(400, failure.HttpStatus);
        Assert.Equal("BAD_REQUEST_ERROR", failure.ErrorCode);
        Assert.Equal("input_validation_failed", failure.Reason);
        Assert.DoesNotContain(RazorpaySamples.LeakMarker, failure.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.KeySecret, failure.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.KeyId, failure.Message, StringComparison.Ordinal);
    }

    /// <summary>An answer that is not JSON is a failure of the call, not a crash.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_AnUnreadableAnswerIsATypedFailure()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Post, RazorpaySamples.LinksPath, HttpStatusCode.OK, "<html>maintenance</html>");

        var failure = await Assert.ThrowsAsync<RazorpayApiException>(() => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Equal(RazorpayApiException.TransportFailure, failure.HttpStatus);
    }
}
