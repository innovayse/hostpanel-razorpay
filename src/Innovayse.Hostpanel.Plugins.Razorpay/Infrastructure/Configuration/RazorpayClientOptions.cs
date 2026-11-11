namespace Innovayse.Hostpanel.Plugins.Razorpay.Infrastructure.Configuration;

/// <summary>The account credentials a <see cref="RazorpayApiClient"/> calls Razorpay with.</summary>
internal sealed class RazorpayClientOptions
{
    /// <summary>Initializes the options.</summary>
    /// <param name="keyId">The key id of the account.</param>
    /// <param name="keySecret">The key secret of the account.</param>
    /// <exception cref="ArgumentException"><paramref name="keyId"/> or <paramref name="keySecret"/> is empty.</exception>
    public RazorpayClientOptions(string keyId, string keySecret)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(keyId);
        ArgumentException.ThrowIfNullOrWhiteSpace(keySecret);

        KeyId = keyId;
        KeySecret = keySecret;
    }

    /// <summary>Gets the key id of the account.</summary>
    public string KeyId { get; }

    /// <summary>Gets the key secret of the account; never written to a log or an exception message.</summary>
    public string KeySecret { get; }

    /// <summary>Tells whether another set of options would call Razorpay the same way, so a client built for it can be reused.</summary>
    /// <param name="other">The other options.</param>
    /// <returns><see langword="true"/> when the key id and the key secret are both equal.</returns>
    public bool SameAs(RazorpayClientOptions other)
    {
        return string.Equals(KeyId, other.KeyId, StringComparison.Ordinal)
            && string.Equals(KeySecret, other.KeySecret, StringComparison.Ordinal);
    }

    /// <summary>Describes the options without the secret, so a log line or a failed assertion cannot leak it.</summary>
    /// <returns>The description.</returns>
    public override string ToString()
    {
        return $"RazorpayClientOptions {{ KeyId = {KeyId}, KeySecret = *** }}";
    }
}
