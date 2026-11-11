using System.Text;
using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Razorpay.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Razorpay.Domain;
using Innovayse.Hostpanel.Plugins.Razorpay.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Razorpay.Domain.Webhooks;
using Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure;
using Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure.Webhooks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Application;

/// <summary>
/// Razorpay payment gateway plugin, published by Innovayse. A payment is a Razorpay payment link the payer pays on
/// Razorpay's hosted page; the plugin reads the link's state when the host asks for the status after the payer returns, and
/// refunds the captured payment on request. It also answers the Razorpay webhook the host forwards to the callback route
/// declared in <c>plugin.json</c> (<see cref="IPluginEndpoints"/>). It does not implement <see cref="IPaymentCancelPlugin"/>:
/// a link nobody pays lapses on Razorpay's side without a call. Configured from the admin Integrations page through the
/// <c>integration:razorpay:*</c> settings.
/// </summary>
public sealed class RazorpayPaymentGateway : PaymentGatewayBase, IPaymentPlugin, IPluginEndpoints
{
    /// <summary>The plugin id as declared in plugin.json.</summary>
    public const string PluginId = "razorpay";

    /// <summary>The callback path declared in <c>plugin.json</c> under <c>api.callbacks</c>; the host serves it at <c>/api/plugins/razorpay/callback/webhook</c>.</summary>
    public const string WebhookRoute = "/webhook";

    /// <summary>The currency used until an administrator picks another, so a fresh install charges nothing unexpected.</summary>
    private const string DefaultCurrency = "INR";

    /// <summary>The HTTP status Razorpay answers for a path it does not serve.</summary>
    private const int NotFoundStatus = 404;

    /// <summary>The HTTP status Razorpay answers for an id it does not know: a fetch has no body, so an id is the only thing it can reject.</summary>
    private const int BadRequestStatus = 400;

    /// <summary>The media type of every webhook answer: Razorpay reads only the status.</summary>
    private const string TextPlain = "text/plain; charset=utf-8";

    /// <summary>The acknowledgement body of an accepted delivery.</summary>
    private const string Acknowledged = "OK";

    /// <summary>The body of a delivery whose signature did not match; it names nothing about why, so it teaches a forger nothing.</summary>
    private const string Refused = "Invalid signature";

    /// <summary>The body answered when the plugin has no webhook secret and so can verify nothing.</summary>
    private const string NotConfigured = "Webhook is not configured";

    /// <summary>The prefix of the store key under which a seen event is recorded.</summary>
    private const string EventKeyPrefix = "razorpay:event:";

    /// <summary>The longest event id recorded: the store key, with its prefix, must stay within the store's 200 characters.</summary>
    private const int MaxEventIdLength = 150;

    /// <summary>Structured logger, also passed through to the API client.</summary>
    private readonly ILogger<RazorpayPaymentGateway> _logger;

    /// <summary>HTTP client used for every call to Razorpay.</summary>
    private readonly HttpClient _http;

    /// <summary>Guards <see cref="_client"/> and <see cref="_clientOptions"/>, which concurrent calls read and replace.</summary>
    private readonly object _clientGate = new();

    /// <summary>The settings the cached client was built for, or <see langword="null"/> before the first call.</summary>
    private RazorpayClientOptions? _clientOptions;

    /// <summary>The cached client, kept while the credentials stay the same.</summary>
    private IRazorpayApi? _client;

    /// <summary>Initializes the gateway; called by the plugin activator through its public constructor.</summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClientFactory">Factory for the outbound HTTP client.</param>
    public RazorpayPaymentGateway(
        IConfiguration configuration,
        ILogger<RazorpayPaymentGateway> logger,
        IHttpClientFactory httpClientFactory)
        : this(configuration, logger, httpClientFactory.CreateClient(PluginId))
    {
    }

    /// <summary>
    /// Test seam: initializes the gateway with an explicit HTTP client. Internal on purpose, so the activator only ever
    /// sees the factory constructor (a bare <see cref="HttpClient"/> is not registered for injection).
    /// </summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClient">HTTP client used for Razorpay calls.</param>
    internal RazorpayPaymentGateway(
        IConfiguration configuration,
        ILogger<RazorpayPaymentGateway> logger,
        HttpClient httpClient)
        : base(PluginId, configuration, logger)
    {
        _logger = logger;
        _http = httpClient;
    }

    /// <inheritdoc/>
    public string CurrencyCode => ConfiguredCurrency().Numeric;

    /// <inheritdoc/>
    public async Task<PaymentSession> CreatePaymentAsync(PaymentInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);

        // https only: the payer is sent back to this address, so it must not travel in clear.
        if (!Uri.TryCreate(instruction.ReturnUrl, UriKind.Absolute, out var returnUri) || returnUri.Scheme != Uri.UriSchemeHttps)
        {
            throw new ArgumentException("The return URL must be an absolute https address.", nameof(instruction));
        }

        var link = await CreateClient().CreatePaymentLinkAsync(
            instruction, ConfiguredCurrency(), RazorpayReferences.ForOrder(instruction.OrderNumber), ct);

        // The payer is sent to whatever address Razorpay names; only a Razorpay address may be handed to the host.
        if (string.IsNullOrEmpty(link.Id) || !RazorpayHosts.IsRazorpayHttpsUrl(link.ShortUrl))
        {
            throw new RazorpayApiException("create payment link", RazorpayApiException.TransportFailure, null, null);
        }

        return new PaymentSession(link.Id, link.ShortUrl!);
    }

    /// <inheritdoc/>
    public async Task<GatewayPaymentStatus> GetStatusAsync(string gatewayOrderId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gatewayOrderId);

        try
        {
            return RazorpayPaymentLinkStatusMapper.Map(await CreateClient().GetPaymentLinkAsync(gatewayOrderId, ct));
        }
        catch (RazorpayApiException ex) when (ex.HttpStatus is NotFoundStatus or BadRequestStatus)
        {
            // The session is unknown to Razorpay: treated as declined, like a session that never completed.
            return new GatewayPaymentStatus(GatewayPaymentState.Declined, null, ex.ErrorCode);
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// This overload carries no refund id, so every call is a new refund: two refunds of the same amount are both
    /// legitimate. The host calls <see cref="RefundAsync(RefundInstruction, CancellationToken)"/> instead.
    /// </remarks>
    public async Task<string> RefundAsync(string gatewayOrderId, long amountMinor, CancellationToken ct)
    {
        return await RefundCoreAsync(gatewayOrderId, amountMinor, RazorpayReferences.NewRefundId(), false, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Razorpay has no idempotency key for refunds, so the host's <see cref="RefundInstruction.RefundId"/> is stored in the
    /// refund's notes. A retry after a timeout or a crash first looks the id up among the payment's refunds and answers the
    /// refund the first attempt made instead of making a second one.
    /// </remarks>
    public async Task<string> RefundAsync(RefundInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        return await RefundCoreAsync(instruction.GatewayOrderId, instruction.AmountMinor, instruction.RefundId, true, ct);
    }

    /// <summary>
    /// Checks the parameters Razorpay appended to the return address when the payer came back. A true answer proves
    /// Razorpay produced them; it is still only a hint, and the payment is settled by <see cref="GetStatusAsync"/>, which
    /// always reads Razorpay's own state.
    /// </summary>
    /// <param name="payment">The return parameters.</param>
    /// <returns><see langword="true"/> only when the signature matches.</returns>
    /// <exception cref="InvalidOperationException">The <c>key_secret</c> setting is not configured.</exception>
    public bool VerifyReturn(RazorpayReturn payment)
    {
        ArgumentNullException.ThrowIfNull(payment);
        return RazorpaySignatures.IsValidReturn(Require(RazorpayConfigKeys.KeySecret), payment);
    }

    /// <summary>
    /// Verifies a webhook delivery against the webhook secret and, when genuine, reads the event. The caller decides what to
    /// do with the event; the safe use is to treat it as a hint and confirm the payment with <see cref="GetStatusAsync"/>.
    /// </summary>
    /// <param name="delivery">The delivery exactly as received: signature, event id and unmodified body.</param>
    /// <returns>The verification outcome and, when verified, the event.</returns>
    /// <exception cref="InvalidOperationException">The <c>webhook_secret</c> setting is not configured.</exception>
    public RazorpayWebhookResult HandleWebhook(RazorpayWebhookDelivery delivery)
    {
        ArgumentNullException.ThrowIfNull(delivery);

        if (!RazorpaySignatures.IsValidWebhook(Require(RazorpayConfigKeys.WebhookSecret), delivery.Body, delivery.Signature))
        {
            _logger.LogWarning("A Razorpay webhook delivery failed signature verification and was ignored");
            return new RazorpayWebhookResult(false, null);
        }

        return new RazorpayWebhookResult(true, RazorpayWebhookEventParser.Parse(delivery.Body, delivery.EventId));
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Checks the signature, drops an event already seen and answers the plain text acknowledgement Razorpay waits for: 200
    /// for an accepted or repeated delivery, 400 for one whose signature did not match or when no webhook secret is saved.
    /// The SDK gives a callback no way to settle a payment, so the event never decides a payment's state: payments settle
    /// through <see cref="GetStatusAsync"/>, which the host's reconciliation polls and which always reads Razorpay's own state.
    /// </remarks>
    public async Task<PluginReply> HandleAsync(PluginCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);

        if (call.Area != PluginArea.Callback || call.Method != PluginRouteMethod.Post || call.Route != WebhookRoute)
        {
            // The host only forwards declared callback routes; this guards a call made some other way.
            return PluginReply.Problem(404, "route_not_found");
        }

        if (string.IsNullOrWhiteSpace(GetConfig(RazorpayConfigKeys.WebhookSecret)))
        {
            _logger.LogWarning("A Razorpay webhook arrived but webhook_secret is not set, so it cannot be verified");
            return Text(400, NotConfigured);
        }

        var delivery = RazorpayWebhookDelivery.FromHeaders(FirstValues(call.Headers), Encoding.UTF8.GetString(call.Body.Span));
        var result = HandleWebhook(delivery);
        if (!result.Verified)
        {
            return Text(400, Refused);
        }

        // An event the plugin does not act on, or one without a usable id, is acknowledged and dropped: a non 2xx answer
        // would only make Razorpay send it again.
        var webhookEvent = result.Event;
        if (webhookEvent?.Id is not { Length: > 0 and <= MaxEventIdLength } eventId
            || webhookEvent.Type == RazorpayWebhookEventType.Unknown
            || !eventId.All(IsStoreKeyCharacter))
        {
            return Text(200, Acknowledged);
        }

        var key = EventKeyPrefix + eventId;
        if (await call.Store.GetAsync(key, ct) is not null)
        {
            _logger.LogInformation("Razorpay event {EventId} was delivered again and is ignored", eventId);
            return Text(200, Acknowledged);
        }

        // Written only after the signature matched, so an unsigned request can never fill the plugin's store quota. The
        // store has no compare and set, so two simultaneous deliveries may both pass the read; nothing here changes a
        // payment, so the worst case is one extra log line.
        await call.Store.SetAsync(key, $"{webhookEvent.Type};{webhookEvent.State};{webhookEvent.PaymentLinkId}", ct);
        _logger.LogInformation(
            "Razorpay event {EventId} verified: {EventType} implies {State} for payment link {PaymentLinkId}",
            eventId, webhookEvent.Type, webhookEvent.State, webhookEvent.PaymentLinkId);
        return Text(200, Acknowledged);
    }

    /// <summary>Refunds the captured payment of a paid payment link.</summary>
    /// <param name="gatewayOrderId">The payment link id.</param>
    /// <param name="amountMinor">The amount in minor units.</param>
    /// <param name="hostRefundId">The id stored in the refund's notes.</param>
    /// <param name="isRetryable">
    /// Whether the id is the host's stable refund id: an earlier refund under it is then looked up first, and a payment
    /// already refunded in full still counts, so the retry of a refund that took the whole payment finds its refund.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The Razorpay refund id; the same one on a repeat under the same host refund id.</returns>
    /// <exception cref="ArgumentException"><paramref name="gatewayOrderId"/> is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="amountMinor"/> is not above zero.</exception>
    /// <exception cref="InvalidOperationException">The link has no payment that can be refunded.</exception>
    /// <exception cref="RazorpayApiException">Razorpay refused the refund or could not be reached, or the refund did not happen.</exception>
    private async Task<string> RefundCoreAsync(
        string gatewayOrderId, long amountMinor, string hostRefundId, bool isRetryable, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gatewayOrderId);
        if (amountMinor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amountMinor), amountMinor, "A refund amount must be positive.");
        }

        var client = CreateClient();
        var link = await client.GetPaymentLinkAsync(gatewayOrderId, ct);
        var payment = RazorpayPaymentLinkStatusMapper.FindRefundablePayment(link, isRetryable);
        if (payment?.Id is null)
        {
            throw new InvalidOperationException("Razorpay: the payment link has no captured payment that can be refunded.");
        }

        if (isRetryable)
        {
            var earlier = (await client.ListRefundsAsync(payment.Id, ct)).FirstOrDefault(r =>
                r.Id is not null
                && r.HostRefundId == hostRefundId
                && RazorpayWire.Parse(r.Status, RazorpayRefundStatus.Unknown) != RazorpayRefundStatus.Failed);
            if (earlier?.Id is not null)
            {
                return earlier.Id;
            }
        }

        // Razorpay itself refuses a refund beyond what was captured, so a repeated call cannot over-refund the payment.
        var refund = await client.RefundPaymentAsync(payment.Id, amountMinor, hostRefundId, ct);
        var status = RazorpayWire.Parse(refund.Status, RazorpayRefundStatus.Unknown);
        if (string.IsNullOrEmpty(refund.Id) || status is RazorpayRefundStatus.Failed or RazorpayRefundStatus.Unknown)
        {
            _logger.LogWarning("Razorpay refund of payment link {PaymentLinkId} ended with status {Status}", gatewayOrderId, refund.Status);
            throw new RazorpayApiException("refund payment", RazorpayApiException.TransportFailure, refund.Status, null);
        }

        return refund.Id;
    }

    /// <summary>Reduces the forwarded headers to one value per name, the way a delivery is read.</summary>
    /// <param name="headers">The headers the host forwarded; a repeated name keeps its values in order.</param>
    /// <returns>The first value of each header, matched without regard to the case of the name.</returns>
    private static Dictionary<string, string> FirstValues(IReadOnlyDictionary<string, IReadOnlyList<string>> headers)
    {
        var first = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, values) in headers)
        {
            if (values.Count > 0)
            {
                first.TryAdd(name, values[0]);
            }
        }

        return first;
    }

    /// <summary>Tells whether a character may appear in a plugin store key.</summary>
    /// <param name="c">The character.</param>
    /// <returns><see langword="true"/> for an ASCII letter or digit, or <c>.</c>, <c>-</c>, <c>_</c> or <c>:</c>.</returns>
    private static bool IsStoreKeyCharacter(char c)
    {
        return char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' or ':';
    }

    /// <summary>Builds a plain text answer.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="body">The text.</param>
    /// <returns>The raw reply.</returns>
    private static PluginReply Text(int status, string body)
    {
        return PluginReply.Raw(status, Encoding.UTF8.GetBytes(body), TextPlain);
    }

    /// <summary>
    /// Gets the low-level client for the plugin's current settings. The client is kept while the credentials stay the same;
    /// a changed key id or secret builds a new client.
    /// </summary>
    /// <returns>A configured <see cref="IRazorpayApi"/>.</returns>
    /// <exception cref="InvalidOperationException">A required setting is missing.</exception>
    private IRazorpayApi CreateClient()
    {
        var options = new RazorpayClientOptions(Require(RazorpayConfigKeys.KeyId), Require(RazorpayConfigKeys.KeySecret));

        // The gate covers only the swap, never a call to Razorpay.
        lock (_clientGate)
        {
            if (_client is null || _clientOptions is null || !_clientOptions.SameAs(options))
            {
                _client = new RazorpayApiClient(_http, options, _logger);
                _clientOptions = options;
            }

            return _client;
        }
    }

    /// <summary>Reads the <c>currency</c> setting, defaulting to Indian rupees.</summary>
    /// <returns>The currency.</returns>
    /// <exception cref="InvalidOperationException">The setting names a currency this plugin does not charge in.</exception>
    private RazorpayCurrency ConfiguredCurrency()
    {
        var raw = GetConfig(RazorpayConfigKeys.Currency);
        var alpha = string.IsNullOrWhiteSpace(raw) ? DefaultCurrency : raw.Trim();
        return RazorpayCurrencies.FromAlpha(alpha)
            ?? throw new InvalidOperationException($"Razorpay: '{alpha}' is not a currency this plugin charges in.");
    }

    /// <summary>Reads a required setting, throwing when it is not configured.</summary>
    /// <param name="key">The setting key.</param>
    /// <returns>The setting's value.</returns>
    /// <exception cref="InvalidOperationException">The setting is missing or empty.</exception>
    private string Require(string key)
    {
        var value = GetConfig(key);
        return string.IsNullOrWhiteSpace(value)
            ? throw new InvalidOperationException($"Razorpay: '{key}' setting is required.")
            : value;
    }
}
