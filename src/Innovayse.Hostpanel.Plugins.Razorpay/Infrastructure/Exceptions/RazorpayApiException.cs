namespace Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure.Exceptions;

/// <summary>
/// A call to Razorpay failed: Razorpay refused it, answered with something unreadable, or did not answer. The message names
/// the operation, the HTTP status and Razorpay's error code and reason, and nothing else: no response body, no
/// credential and no payer data.
/// </summary>
public sealed class RazorpayApiException : Exception
{
    /// <summary>The <see cref="HttpStatus"/> of a failure that produced no HTTP status (a timeout or a broken connection).</summary>
    public const int TransportFailure = 0;

    /// <summary>Initializes the exception.</summary>
    /// <param name="operation">What was being done, for example <c>create payment link</c>.</param>
    /// <param name="httpStatus">The HTTP status, or <see cref="TransportFailure"/>.</param>
    /// <param name="errorCode">Razorpay's error code, or <see langword="null"/> when it gave none.</param>
    /// <param name="reason">Razorpay's short machine reason, or <see langword="null"/> when it gave none.</param>
    /// <param name="isUnknownId">Whether Razorpay rejected the call because the id in it is invalid or not found.</param>
    /// <param name="innerException">The exception that caused the failure, if any.</param>
    public RazorpayApiException(
        string operation,
        int httpStatus,
        string? errorCode,
        string? reason,
        bool isUnknownId = false,
        Exception? innerException = null)
        : base(BuildMessage(operation, httpStatus, errorCode, reason), innerException)
    {
        Operation = operation;
        HttpStatus = httpStatus;
        ErrorCode = errorCode;
        Reason = reason;
        IsUnknownId = isUnknownId;
    }

    /// <summary>Gets what was being done when the call failed.</summary>
    public string Operation { get; }

    /// <summary>Gets the HTTP status, or <see cref="TransportFailure"/> when there was none.</summary>
    public int HttpStatus { get; }

    /// <summary>Gets Razorpay's error code (for example <c>BAD_REQUEST_ERROR</c>), or <see langword="null"/>.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets Razorpay's short machine reason (for example <c>input_validation_failed</c>), or <see langword="null"/>.</summary>
    public string? Reason { get; }

    /// <summary>Gets a value indicating whether Razorpay rejected the call because the id in it is invalid or not found.</summary>
    public bool IsUnknownId { get; }

    /// <summary>Builds the message from the parts that are safe to show.</summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="httpStatus">The HTTP status, or <see cref="TransportFailure"/>.</param>
    /// <param name="errorCode">Razorpay's error code, or <see langword="null"/>.</param>
    /// <param name="reason">Razorpay's reason, or <see langword="null"/>.</param>
    /// <returns>The message.</returns>
    private static string BuildMessage(string operation, int httpStatus, string? errorCode, string? reason)
    {
        var status = httpStatus == TransportFailure ? "no usable response" : $"HTTP {httpStatus}";
        var code = string.IsNullOrEmpty(errorCode) ? string.Empty : $" {errorCode}";
        var why = string.IsNullOrEmpty(reason) ? string.Empty : $" ({reason})";
        return $"Razorpay {operation} failed: {status}{code}{why}.";
    }
}
