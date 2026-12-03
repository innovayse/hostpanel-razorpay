using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Razorpay.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Razorpay.Domain;
using Innovayse.Hostpanel.Plugins.Razorpay.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure;
using Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure.Exceptions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Application;

/// <summary>
/// Razorpay payment gateway plugin, published by Innovayse. A payment is a Razorpay payment link the payer pays on
/// Razorpay's hosted page; the plugin reads the link's state when the host asks for the status after the payer returns,
/// and refunds the captured payment on request. Payments settle through <see cref="GetStatusAsync"/>, which the host
/// polls and which always reads Razorpay's own state; the optional webhook (<see cref="HandleAsync"/>) only asks the
/// host to read a link sooner. A link stops being payable after <see cref="LinkLifetime"/>, and an unpaid one is
/// cancelled on request through <see cref="IPaymentCancelPlugin"/>. The payer's name, e-mail address and phone number
/// prefill the hosted page. Instruction fields that a payment link has no place for are not used: <see
/// cref="PaymentInstruction.Language"/> (the hosted page has no language parameter), <see
/// cref="PaymentInstruction.CustomerRef"/> (no payment method is saved),
/// <see cref="PaymentInstruction.BillingCountry"/>, <see cref="PaymentInstruction.ClientTaxId"/> and
/// <see cref="PaymentInstruction.Lines"/> (a payment link takes no billing country, tax id or line items),
/// <see cref="PaymentInstruction.DueAt"/> (an overdue invoice can still be paid, and the link already lapses after
/// <see cref="LinkLifetime"/>) and <see cref="PaymentInstruction.CallbackBaseUrl"/> (a payment link has no notification
/// address of its own; the merchant registers the webhook in the dashboard). The plugin charges in the configured
/// default currency and in any additional ones the operator lists, each invoice in its own currency. A refund can
/// finish after the call that starts it, which the plugin reports through <see cref="IPaymentRefundStatePlugin"/>.
/// Configured from the admin Integrations page through the <c>integration:razorpay:*</c> settings.
/// </summary>
public sealed class RazorpayPaymentGateway : PaymentGatewayBase, IPaymentPlugin, IPaymentCancelPlugin, IPaymentRefundStatePlugin, IPluginEndpoints
{
    /// <summary>The plugin id as declared in plugin.json.</summary>
    public const string PluginId = "razorpay";

    /// <summary>
    /// How long a payment link stays payable after it is created. The host opens a new link per attempt, so a lapsed one only
    /// costs the payer another click, while an open one would stay payable for an invoice that may be paid another way.
    /// </summary>
    public static readonly TimeSpan LinkLifetime = TimeSpan.FromDays(7);

    /// <summary>The currency used until an administrator picks another, so a fresh install charges nothing unexpected.</summary>
    private const string DefaultCurrency = "INR";

    /// <summary>Structured logger, also passed through to the API client.</summary>
    private readonly ILogger<RazorpayPaymentGateway> _logger;

    /// <summary>HTTP client used for every call to Razorpay.</summary>
    private readonly HttpClient _http;

    /// <summary>The SDK helper every call to Razorpay is sent and read through, on the system clock.</summary>
    private readonly PluginHttp _pluginHttp = new(TimeProvider.System);

    /// <summary>The clock the expiry of a new payment link is counted from.</summary>
    private readonly TimeProvider _time;

    /// <summary>Answers the webhook callback.</summary>
    private readonly RazorpayWebhookEndpoint _webhook;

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
    /// <param name="timeProvider">The clock the link expiry is counted from; the system clock when <see langword="null"/>.</param>
    internal RazorpayPaymentGateway(
        IConfiguration configuration,
        ILogger<RazorpayPaymentGateway> logger,
        HttpClient httpClient,
        TimeProvider? timeProvider = null)
        : base(PluginId, configuration, logger)
    {
        _logger = logger;
        _http = httpClient;
        _time = timeProvider ?? TimeProvider.System;
        _webhook = new RazorpayWebhookEndpoint(new RazorpayWebhookParser(), logger);
    }

    /// <inheritdoc/>
    public string CurrencyCode => ConfiguredCurrency().Numeric;

    /// <inheritdoc/>
    public bool AcceptsCurrency(string currencyNumeric)
    {
        return ChargeableCurrencies().Any(c => string.Equals(c.Numeric, currencyNumeric, StringComparison.Ordinal));
    }

    /// <inheritdoc/>
    /// <exception cref="ArgumentException">The return URL is not an absolute https address, or the instruction names a currency this plugin is not set up to charge in.</exception>
    public async Task<PaymentSession> CreatePaymentAsync(PaymentInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);

        // https only: the payer is sent back to this address, so it must not travel in clear.
        if (!Uri.TryCreate(instruction.ReturnUrl, UriKind.Absolute, out var returnUri) || returnUri.Scheme != Uri.UriSchemeHttps)
        {
            throw new ArgumentException("The return URL must be an absolute https address.", nameof(instruction));
        }

        var link = await CreateClient().CreatePaymentLinkAsync(
            instruction,
            CurrencyOf(instruction),
            RazorpayReferences.ForOrder(instruction.OrderNumber),
            _time.GetUtcNow() + LinkLifetime,
            ct);

        // The payer is sent to whatever address Razorpay names; only a Razorpay address may be handed to the host.
        if (string.IsNullOrEmpty(link.Id) || !RazorpayHosts.IsRazorpayHttpsUrl(link.ShortUrl))
        {
            throw new RazorpayApiException("create payment link", RazorpayApiException.TransportFailure, null, null);
        }

        return new PaymentSession(link.Id, link.ShortUrl!);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The one callback route is the Razorpay webhook. It settles nothing: a verified event only asks the host to read
    /// the payment link, and the host then asks <see cref="GetStatusAsync"/>.
    /// </remarks>
    public async Task<PluginReply> HandleAsync(PluginCall call, CancellationToken ct)
    {
        return await _webhook.HandleAsync(call, GetConfig(RazorpayConfigKeys.WebhookSecret), ct);
    }

    /// <inheritdoc/>
    public async Task<GatewayPaymentStatus> GetStatusAsync(string gatewayOrderId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gatewayOrderId);

        try
        {
            return RazorpayPaymentLinkStatusMapper.Map(await CreateClient().GetPaymentLinkAsync(gatewayOrderId, ct), _logger);
        }
        catch (RazorpayApiException ex) when (ex.IsUnknownId)
        {
            // Only an id Razorpay says it does not know is declined; any other failure is raised so the host asks again.
            return new GatewayPaymentStatus(GatewayPaymentState.Declined, null, ex.ErrorCode);
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The link is read first, so the answer never rests on the text of a refusal: a <c>created</c> link is cancelled, a
    /// <c>cancelled</c> or <c>expired</c> one is already dead, and a link that holds a payment (<c>paid</c> or
    /// <c>partially_paid</c>) or has a status this plugin does not know is not cancellable, because the money is undone by a
    /// refund. A link paid between the read and the cancel makes Razorpay refuse the cancel; that is raised, and the host's
    /// retry reads the paid link and answers not cancellable.
    /// </remarks>
    /// <exception cref="ArgumentException"><paramref name="gatewayOrderId"/> is empty.</exception>
    /// <exception cref="RazorpayApiException">Razorpay refused a call or could not be reached, or the cancelled link is not reported as cancelled.</exception>
    public async Task<PaymentCancelResult> CancelPaymentAsync(string gatewayOrderId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gatewayOrderId);

        var client = CreateClient();
        var link = await client.GetPaymentLinkAsync(gatewayOrderId, ct);
        switch (RazorpayWire.Parse(link.Status, RazorpayPaymentLinkStatus.Unknown))
        {
            case RazorpayPaymentLinkStatus.Created:
                break;
            case RazorpayPaymentLinkStatus.Cancelled:
            case RazorpayPaymentLinkStatus.Expired:
                return new PaymentCancelResult(PaymentCancelOutcome.AlreadyCancelled, link.Id);
            default:
                return new PaymentCancelResult(PaymentCancelOutcome.NotCancellable, link.Id);
        }

        var cancelled = await client.CancelPaymentLinkAsync(gatewayOrderId, ct);
        if (RazorpayWire.Parse(cancelled.Status, RazorpayPaymentLinkStatus.Unknown) != RazorpayPaymentLinkStatus.Cancelled)
        {
            _logger.LogWarning("Razorpay payment link {PaymentLinkId} answered status {Status} to a cancel", gatewayOrderId, cancelled.Status);
            throw new RazorpayApiException("cancel payment link", RazorpayApiException.TransportFailure, null, null);
        }

        return new PaymentCancelResult(PaymentCancelOutcome.Cancelled, cancelled.Id);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// This overload carries no refund id, so every call is a new refund: two refunds of the same amount are both
    /// legitimate. The host calls <see cref="RefundAsync(RefundInstruction, CancellationToken)"/> instead.
    /// </remarks>
    public async Task<string> RefundAsync(string gatewayOrderId, long amountMinor, CancellationToken ct)
    {
        return (await RefundCoreAsync(gatewayOrderId, amountMinor, RazorpayReferences.NewRefundId(), null, false, ct)).Id
            ?? throw new RazorpayApiException("refund payment", RazorpayApiException.TransportFailure, null, null);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Razorpay has no idempotency key for refunds, so the host's <see cref="RefundInstruction.RefundId"/> is stored in
    /// the refund's notes. A retry after a timeout or a crash first looks the id up among the payment's refunds and
    /// answers the refund the first attempt made instead of making a second one. When the host hands back <see
    /// cref="RefundInstruction.TransactionId"/>, the payment id this plugin reported as the transaction id, the refund
    /// goes to that payment and the link is not read.
    /// </remarks>
    public async Task<string> RefundAsync(RefundInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        var refund = await RefundCoreAsync(
            instruction.GatewayOrderId, instruction.AmountMinor, instruction.RefundId, instruction.TransactionId, true, ct);
        return refund.Id ?? throw new RazorpayApiException("refund payment", RazorpayApiException.TransportFailure, null, null);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The same refund as <see cref="RefundAsync(RefundInstruction, CancellationToken)"/>, retried the same way through the
    /// host's refund id in the notes. Razorpay accepts a refund as <c>pending</c> and settles it later as <c>processed</c>,
    /// so the answer says which of the two it is and the host asks <see cref="GetRefundStateAsync"/> until it is
    /// processed. A refund that failed, or has a status this plugin does not know, is raised, never reported as started.
    /// </remarks>
    /// <exception cref="RazorpayApiException">Razorpay refused the refund, could not be reached, or answered a refund that did not happen.</exception>
    public async Task<PaymentRefundResult> StartRefundAsync(RefundInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        var refund = await RefundCoreAsync(
            instruction.GatewayOrderId, instruction.AmountMinor, instruction.RefundId, instruction.TransactionId, true, ct);
        var result = ToRefundResult(refund);
        if (result.State == PaymentRefundState.Failed)
        {
            throw new RazorpayApiException("refund payment", RazorpayApiException.TransportFailure, refund.Status, null);
        }

        return result;
    }

    /// <inheritdoc/>
    /// <remarks>Reads <c>GET /v1/refunds/{id}</c> and changes nothing at Razorpay.</remarks>
    /// <exception cref="ArgumentException"><paramref name="gatewayReference"/> is empty.</exception>
    /// <exception cref="RazorpayApiException">Razorpay could not be reached, refused the read, or reports a status this plugin does not know, so the state is unknown and the host asks again.</exception>
    public async Task<PaymentRefundResult> GetRefundStateAsync(
        RefundInstruction instruction, string gatewayReference, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentException.ThrowIfNullOrWhiteSpace(gatewayReference);
        return ToRefundResult(await CreateClient().GetRefundAsync(gatewayReference, ct));
    }

    /// <summary>Maps a Razorpay refund to the state the host holds it in.</summary>
    /// <param name="refund">The refund as Razorpay reports it.</param>
    /// <returns>The result: <c>processed</c> is completed, <c>pending</c> is pending and <c>failed</c> is failed.</returns>
    /// <exception cref="RazorpayApiException">The refund has no id, or a status this plugin does not know, so its state is unknown.</exception>
    private static PaymentRefundResult ToRefundResult(RazorpayRefund refund)
    {
        if (string.IsNullOrEmpty(refund.Id))
        {
            throw new RazorpayApiException("read refund", RazorpayApiException.TransportFailure, refund.Status, null);
        }

        return RazorpayWire.Parse(refund.Status, RazorpayRefundStatus.Unknown) switch
        {
            RazorpayRefundStatus.Processed => PaymentRefundResult.Completed(refund.Id),
            RazorpayRefundStatus.Pending => PaymentRefundResult.Pending(refund.Id),
            RazorpayRefundStatus.Failed => PaymentRefundResult.Failed(refund.Id),
            _ => throw new RazorpayApiException("read refund", RazorpayApiException.TransportFailure, refund.Status, null),
        };
    }

    /// <summary>Refunds the captured payment of a paid payment link.</summary>
    /// <param name="gatewayOrderId">The payment link id.</param>
    /// <param name="amountMinor">The amount in minor units.</param>
    /// <param name="hostRefundId">The id stored in the refund's notes.</param>
    /// <param name="transactionId">The payment id the host hands back, or <see langword="null"/> or blank when it has
    /// none.</param>
    /// <param name="isRetryable">
    /// Whether the id is the host's stable refund id: an earlier refund under it is then looked up first, and a payment
    /// already refunded in full still counts, so the retry of a refund that took the whole payment finds its refund.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The Razorpay refund, with its status; the same refund on a repeat under the same host refund id.</returns>
    /// <exception cref="ArgumentException"><paramref name="gatewayOrderId"/> is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="amountMinor"/> is not above zero.</exception>
    /// <exception cref="InvalidOperationException">The link has no payment that can be refunded.</exception>
    /// <exception cref="RazorpayApiException">Razorpay refused the refund or could not be reached, or the refund did not happen.</exception>
    private async Task<RazorpayRefund> RefundCoreAsync(
        string gatewayOrderId,
        long amountMinor,
        string hostRefundId,
        string? transactionId,
        bool isRetryable,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gatewayOrderId);
        if (amountMinor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amountMinor), amountMinor, "A refund amount must be positive.");
        }

        var client = CreateClient();
        var paymentId = await ResolvePaymentIdAsync(client, gatewayOrderId, transactionId, isRetryable, ct);

        if (isRetryable)
        {
            var earlier = (await client.ListRefundsAsync(paymentId, ct)).FirstOrDefault(r =>
                r.Id is not null
                && r.HostRefundId == hostRefundId
                && RazorpayWire.Parse(r.Status, RazorpayRefundStatus.Unknown) != RazorpayRefundStatus.Failed);
            if (earlier?.Id is not null)
            {
                return earlier;
            }
        }

        // Razorpay itself refuses a refund beyond what was captured, so a repeated call cannot over-refund the payment.
        var refund = await client.RefundPaymentAsync(paymentId, amountMinor, hostRefundId, ct);
        var status = RazorpayWire.Parse(refund.Status, RazorpayRefundStatus.Unknown);
        if (string.IsNullOrEmpty(refund.Id) || status is RazorpayRefundStatus.Failed or RazorpayRefundStatus.Unknown)
        {
            _logger.LogWarning("Razorpay refund of payment link {PaymentLinkId} ended with status {Status}", gatewayOrderId, refund.Status);
            throw new RazorpayApiException("refund payment", RazorpayApiException.TransportFailure, refund.Status, null);
        }

        return refund;
    }

    /// <summary>
    /// Names the payment a refund goes to: the transaction id the host hands back, or, for an older record or a host
    /// that sends none, the payment found on the link. The host's <c>TransactionId</c> is the payment this plugin
    /// itself reported when the link was paid, so it is used as the payment id without a second read.
    /// </summary>
    /// <param name="client">The Razorpay client.</param>
    /// <param name="gatewayOrderId">The payment link id.</param>
    /// <param name="transactionId">The payment id the host hands back, or <see langword="null"/> or blank when it has
    /// none.</param>
    /// <param name="includeRefunded">Whether a payment refunded in full counts when the link is read.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The Razorpay payment id.</returns>
    /// <exception cref="InvalidOperationException">No transaction id was given and the link has no payment that can be
    /// refunded.</exception>
    private static async Task<string> ResolvePaymentIdAsync(
        IRazorpayApi client, string gatewayOrderId, string? transactionId, bool includeRefunded, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(transactionId))
        {
            return transactionId.Trim();
        }

        var link = await client.GetPaymentLinkAsync(gatewayOrderId, ct);
        return RazorpayPaymentLinkStatusMapper.FindRefundablePayment(link, includeRefunded)?.Id
            ?? throw new InvalidOperationException(
                "Razorpay: the payment link has no captured payment that can be refunded.");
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
                _client = new RazorpayApiClient(_http, _pluginHttp, options, _logger);
                _clientOptions = options;
            }

            return _client;
        }
    }

    /// <summary>Picks the currency a payment link is charged in: the instruction's own, or the default one for a host that sends none.</summary>
    /// <param name="instruction">The host's payment instruction.</param>
    /// <returns>The currency.</returns>
    /// <exception cref="ArgumentException">The instruction names a currency this plugin is not set up to charge in.</exception>
    private RazorpayCurrency CurrencyOf(PaymentInstruction instruction)
    {
        if (instruction.Currency is null)
        {
            return ConfiguredCurrency();
        }

        return ChargeableCurrencies().FirstOrDefault(c => string.Equals(c.Numeric, instruction.Currency, StringComparison.Ordinal))
            ?? throw new ArgumentException("The payment currency is not one this plugin is set up to charge in.", nameof(instruction));
    }

    /// <summary>The default currency followed by the additional ones the operator listed, each once.</summary>
    /// <returns>The currencies the plugin charges in.</returns>
    /// <exception cref="InvalidOperationException">A setting names a currency this plugin does not charge in.</exception>
    private IReadOnlyList<RazorpayCurrency> ChargeableCurrencies()
    {
        IReadOnlyList<RazorpayCurrency> extra;
        try
        {
            extra = RazorpayCurrencies.ParseList(GetConfig(RazorpayConfigKeys.ExtraCurrencies));
        }
        catch (FormatException ex)
        {
            throw new InvalidOperationException($"Razorpay: the '{RazorpayConfigKeys.ExtraCurrencies}' setting is invalid. {ex.Message}", ex);
        }

        var currencies = new List<RazorpayCurrency> { ConfiguredCurrency() };
        currencies.AddRange(extra.Where(c => !currencies.Contains(c)));
        return currencies;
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
