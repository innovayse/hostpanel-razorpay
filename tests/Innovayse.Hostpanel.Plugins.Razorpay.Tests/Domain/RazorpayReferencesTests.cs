using Innovayse.Hostpanel.Plugins.Razorpay.Domain;

namespace Innovayse.Hostpanel.Plugins.Razorpay.Tests.Domain;

/// <summary>The references handed to Razorpay.</summary>
public class RazorpayReferencesTests
{
    /// <summary>An order number that fits is used as it is.</summary>
    [Fact]
    public void ForOrder_KeepsAShortOrderNumber()
    {
        Assert.Equal("INV-1001", RazorpayReferences.ForOrder("INV-1001"));
    }

    /// <summary>A long order number becomes a 40 character digest, the same on every call and different for numbers that differ only at the end.</summary>
    [Fact]
    public void ForOrder_DigestsALongOrderNumberWithoutCuttingIt()
    {
        var prefix = new string('A', 60);

        var first = RazorpayReferences.ForOrder(prefix + "1");
        var second = RazorpayReferences.ForOrder(prefix + "2");

        Assert.Equal(40, first.Length);
        Assert.Equal(first, RazorpayReferences.ForOrder(prefix + "1"));
        Assert.NotEqual(first, second);
    }

    /// <summary>A fresh refund id is new every time.</summary>
    [Fact]
    public void NewRefundId_IsDifferentOnEveryCall()
    {
        Assert.NotEqual(RazorpayReferences.NewRefundId(), RazorpayReferences.NewRefundId());
    }
}
