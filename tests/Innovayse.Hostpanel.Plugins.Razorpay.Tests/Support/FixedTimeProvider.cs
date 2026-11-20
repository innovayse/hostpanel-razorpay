namespace Innovayse.Hostpanel.Plugins.Razorpay.Tests.Support;

/// <summary>A clock that always reads the same moment, so a test can assert a time counted from it.</summary>
internal sealed class FixedTimeProvider : TimeProvider
{
    /// <summary>The moment the clock reads.</summary>
    private readonly DateTimeOffset _now;

    /// <summary>Initializes the clock.</summary>
    /// <param name="now">The moment the clock reads.</param>
    public FixedTimeProvider(DateTimeOffset now)
    {
        _now = now;
    }

    /// <summary>Gets the fixed moment.</summary>
    /// <returns>The moment the clock was built with.</returns>
    public override DateTimeOffset GetUtcNow()
    {
        return _now;
    }
}
