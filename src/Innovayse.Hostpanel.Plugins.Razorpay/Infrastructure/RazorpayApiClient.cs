using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Razorpay.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Razorpay.Domain;
using Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure.Dtos;
using Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure.Exceptions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure;

/// <summary>
/// Low-level HTTP client for the Razorpay REST APIs this plugin uses: Payment Links and Payment refunds. Every call carries
/// the account's key id and key secret as basic authentication. It turns every failure into a
/// <see cref="RazorpayApiException"/> and never logs or reports a credential or a response body.
/// </summary>
internal sealed class RazorpayApiClient : IRazorpayApi
{
    /// <summary>The scheme of the account credentials.</summary>
    private const string BasicScheme = "Basic";

    /// <summary>The HTTP status Razorpay answers for a path or id it does not serve.</summary>
    private const int NotFoundStatus = 404;

    /// <summary>The HTTP status Razorpay answers for a rejected request, which can include an id it cannot find.</summary>
    private const int BadRequestStatus = 400;

    /// <summary>The error code Razorpay gives to a request it rejects for a bad input, an id it cannot find included.</summary>
    private const string BadRequestCode = "BAD_REQUEST_ERROR";

    /// <summary>The request field Razorpay names in the error when the id in the path is the problem.</summary>
    private const string IdField = "id";

    /// <summary>The most bytes of an answer of Razorpay that are read; a longer body is a transport failure.</summary>
    private const int MaxResponseBytes = 1024 * 1024;

    /// <summary>The longest the headers, and then the body, of one call may take before it fails.</summary>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>HTTP client used for every call to Razorpay.</summary>
    private readonly HttpClient _http;

    /// <summary>The SDK helper that sends under a deadline, checks the final host and reads a bounded body.</summary>
    private readonly PluginHttp _pluginHttp;

    /// <summary>The value of the <c>Authorization</c> header, computed once from the credentials.</summary>
    private readonly AuthenticationHeaderValue _authorization;

    /// <summary>Structured logger; credentials and bodies are never logged.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes the client.</summary>
    /// <param name="http">HTTP client used for every call.</param>
    /// <param name="pluginHttp">The SDK helper every call is sent and read through.</param>
    /// <param name="options">The account credentials.</param>
    /// <param name="logger">Structured logger.</param>
    public RazorpayApiClient(HttpClient http, PluginHttp pluginHttp, RazorpayClientOptions options, ILogger logger)
    {
        _http = http;
        _pluginHttp = pluginHttp;
        _logger = logger;
        _authorization = new AuthenticationHeaderValue(
            BasicScheme,
            Convert.ToBase64String(Encoding.UTF8.GetBytes($"{options.KeyId}:{options.KeySecret}")));
    }

    /// <inheritdoc/>
    /// <exception cref="RazorpayApiException">Razorpay refused the call or could not be reached.</exception>
    public async Task<RazorpayPaymentLink> CreatePaymentLinkAsync(
        PaymentInstruction instruction, RazorpayCurrency currency, string referenceId, DateTimeOffset expiresAt, CancellationToken ct)
    {
        var body = RazorpayRequests.CreatePaymentLink(instruction, currency, referenceId, expiresAt);
        var text = await SendAsync(HttpMethod.Post, RazorpayEndpoints.PaymentLinks, "create payment link", body, ct);
        return Read<RazorpayPaymentLinkWire>(text, "create payment link").ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="RazorpayApiException">Razorpay refused the call or could not be reached.</exception>
    public async Task<RazorpayPaymentLink> CancelPaymentLinkAsync(string paymentLinkId, CancellationToken ct)
    {
        var text = await SendAsync(HttpMethod.Post, RazorpayEndpoints.CancelPaymentLink(paymentLinkId), "cancel payment link", null, ct);
        return Read<RazorpayPaymentLinkWire>(text, "cancel payment link").ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="RazorpayApiException">Razorpay refused the call or could not be reached.</exception>
    public async Task<RazorpayPaymentLink> GetPaymentLinkAsync(string paymentLinkId, CancellationToken ct)
    {
        var text = await SendAsync(HttpMethod.Get, RazorpayEndpoints.PaymentLink(paymentLinkId), "fetch payment link", null, ct);
        return Read<RazorpayPaymentLinkWire>(text, "fetch payment link").ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="RazorpayApiException">Razorpay refused the call or could not be reached.</exception>
    public async Task<IReadOnlyList<RazorpayRefund>> ListRefundsAsync(string paymentId, CancellationToken ct)
    {
        var text = await SendAsync(HttpMethod.Get, RazorpayEndpoints.PaymentRefunds(paymentId), "list refunds", null, ct);
        var list = Read<RazorpayRefundListWire>(text, "list refunds");
        return (list.Items ?? []).Select(r => r.ToDomain()).ToList();
    }

    /// <inheritdoc/>
    /// <exception cref="RazorpayApiException">Razorpay refused the call or could not be reached.</exception>
    public async Task<RazorpayRefund> GetRefundAsync(string refundId, CancellationToken ct)
    {
        var text = await SendAsync(HttpMethod.Get, RazorpayEndpoints.Refund(refundId), "read refund", null, ct);
        return Read<RazorpayRefundWire>(text, "read refund").ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="RazorpayApiException">Razorpay refused the call or could not be reached.</exception>
    public async Task<RazorpayRefund> RefundPaymentAsync(string paymentId, long amountMinor, string hostRefundId, CancellationToken ct)
    {
        var body = RazorpayRequests.Refund(amountMinor, hostRefundId);
        var text = await SendAsync(HttpMethod.Post, RazorpayEndpoints.RefundPayment(paymentId), "refund payment", body, ct);
        return Read<RazorpayRefundWire>(text, "refund payment").ToDomain();
    }

    /// <summary>Sends an authorised call and returns the body of a success answer.</summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="path">The path below the API host, with its query when it has one.</param>
    /// <param name="operation">What is being done, for the error message.</param>
    /// <param name="jsonBody">The JSON body, or <see langword="null"/> for none.</param>
    /// <param name="ct">Cancellation token of the caller; a cancellation the caller asked for stays a cancellation.</param>
    /// <returns>The response body text.</returns>
    /// <exception cref="RazorpayApiException">Razorpay answered with a failure status, or could not be reached in time.</exception>
    private async Task<string> SendAsync(HttpMethod method, string path, string operation, string? jsonBody, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, new Uri(RazorpayEndpoints.BaseAddress + path));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Authorization = _authorization;
        if (jsonBody is not null)
        {
            request.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
        }

        try
        {
            using var response = await _pluginHttp.SendAsync(_http, request, RequestTimeout, ct);
            PluginHttp.EnsureFinalHost(response, request.RequestUri!);
            var bytes = await _pluginHttp.ReadBoundedAsync(response, MaxResponseBytes, RequestTimeout, ct);
            var text = Encoding.UTF8.GetString(bytes);
            if (response.IsSuccessStatusCode)
            {
                return text;
            }

            throw Failure(operation, (int)response.StatusCode, text);
        }
        catch (PluginHttpException ex)
        {
            throw Transport(operation, ex);
        }
    }

    /// <summary>Maps a failed transport step to the error.</summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="ex">The SDK exception; its fixed message holds no address, so only its fault is logged.</param>
    /// <returns>The exception to throw.</returns>
    private RazorpayApiException Transport(string operation, PluginHttpException ex)
    {
        _logger.LogWarning("Razorpay {Operation} failed in transport: {Fault}", operation, ex.Fault);
        return new RazorpayApiException(operation, RazorpayApiException.TransportFailure, null, null);
    }

    /// <summary>
    /// Builds the exception for a failure answer. Only the error code and reason are kept, and the free text description is
    /// never read: an unknown id is a 404, or a 400 whose error code is <c>BAD_REQUEST_ERROR</c> and whose field is <c>id</c>.
    /// </summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="httpStatus">The HTTP status.</param>
    /// <param name="text">The response body text; read for the two safe fields and discarded.</param>
    /// <returns>The exception.</returns>
    private RazorpayApiException Failure(string operation, int httpStatus, string text)
    {
        string? code = null;
        string? reason = null;
        var isUnknownId = httpStatus == NotFoundStatus;
        try
        {
            var error = JsonSerializer.Deserialize<RazorpayErrorWire>(text, RazorpayJson.Options)?.Error;
            code = error?.Code;
            reason = error?.Reason;
            isUnknownId |= httpStatus == BadRequestStatus
                && string.Equals(error?.Code, BadRequestCode, StringComparison.Ordinal)
                && string.Equals(error?.Field, IdField, StringComparison.Ordinal);
        }
        catch (JsonException)
        {
            // An HTML or empty error page: the status alone is reported.
        }

        _logger.LogWarning(
            "Razorpay {Operation} answered HTTP {Status} {ErrorCode} ({Reason})",
            operation,
            httpStatus,
            code,
            reason);
        return new RazorpayApiException(operation, httpStatus, code, reason, isUnknownId);
    }

    /// <summary>Reads a success body into a wire record.</summary>
    /// <typeparam name="T">The wire record.</typeparam>
    /// <param name="text">The response body text.</param>
    /// <param name="operation">What was being done, for the error message.</param>
    /// <returns>The record.</returns>
    /// <exception cref="RazorpayApiException">The body is not the JSON the call promises.</exception>
    private static T Read<T>(string text, string operation)
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(text, RazorpayJson.Options)
                ?? throw new RazorpayApiException(operation, RazorpayApiException.TransportFailure, null, null);
        }
        catch (JsonException ex)
        {
            throw new RazorpayApiException(operation, RazorpayApiException.TransportFailure, null, null, innerException: ex);
        }
    }
}
