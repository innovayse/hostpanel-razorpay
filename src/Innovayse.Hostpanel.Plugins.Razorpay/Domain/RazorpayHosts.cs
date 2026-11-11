namespace Innovayse.Hostpanel.Plugins.Razorpay.Domain;

/// <summary>Recognises addresses that belong to Razorpay, so a plugin never redirects a payer to a foreign one.</summary>
internal static class RazorpayHosts
{
    /// <summary>The registrable domain of Razorpay's own pages.</summary>
    private const string Domain = "razorpay.com";

    /// <summary>The registrable domain of Razorpay's short links, which is where a payment link's <c>short_url</c> lives.</summary>
    private const string ShortLinkDomain = "rzp.io";

    /// <summary>Tells whether an address is an <c>https</c> URL on a Razorpay domain or one of its subdomains.</summary>
    /// <param name="url">The address to check; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when it is a Razorpay https address.</returns>
    public static bool IsRazorpayHttpsUrl(string? url)
    {
        return Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && (IsOn(uri.Host, Domain) || IsOn(uri.Host, ShortLinkDomain));
    }

    /// <summary>Tells whether a host is a domain or one of its subdomains.</summary>
    /// <param name="host">The host name of an address.</param>
    /// <param name="domain">The registrable domain.</param>
    /// <returns><see langword="true"/> for the domain itself or any name below it.</returns>
    private static bool IsOn(string host, string domain)
    {
        return host.Equals(domain, StringComparison.OrdinalIgnoreCase)
            || host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase);
    }
}
