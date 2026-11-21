using Innovayse.Hostpanel.Plugins.Razorpay.Domain;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Tests.Domain;

/// <summary>Shaping a payer's phone number for Razorpay.</summary>
public class RazorpayPhoneTests
{
    /// <summary>A number with a plus keeps its digits and loses the separators people type.</summary>
    /// <param name="raw">The number as typed.</param>
    /// <param name="expected">The number Razorpay is sent.</param>
    [Theory]
    [InlineData("+919876543210", "+919876543210")]
    [InlineData("+91 98765 43210", "+919876543210")]
    [InlineData("+91-(987)-654-3210", "+919876543210")]
    public void Normalize_KeepsTheDigitsOfANumberWithAPlus(string raw, string expected)
    {
        Assert.Equal(expected, RazorpayPhone.Normalize(raw));
    }

    /// <summary>A number with no plus, with letters, too short or too long, or with nothing in it is not sent: no
    /// country is guessed.</summary>
    /// <param name="raw">The number as typed.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("9876543210")]
    [InlineData("+9876")]
    [InlineData("+1234567890123456")]
    [InlineData("+91 98765 4321x")]
    [InlineData("++919876543210")]
    [InlineData("+91.9876543210")]
    public void Normalize_AnswersNullForANumberRazorpayWouldRefuse(string? raw)
    {
        Assert.Null(RazorpayPhone.Normalize(raw));
    }
}
