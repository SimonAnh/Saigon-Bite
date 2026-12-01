using SaigonBite.Core.Abstractions;
using SaigonBite.Core.Domain;
using SaigonBite.Core.Hubs;
using SaigonBite.Core.Orders;
using SaigonBite.Core.Payments;

namespace SaigonBite.Tests;

/// <summary>EP/BVA for BR8 (hub load), BR12 (lines) and BR13/BR14 (payment strategies).</summary>
public class OrderRulesAndPaymentTests
{
    // ---------- BR8 hub protection (boundary 89% / 90%) ----------
    [Theory]
    [InlineData("T-47", 89, 100, false)]  // 89% -> accepted
    [InlineData("T-48", 90, 100, true)]   // 90% -> rejected
    [InlineData("T-49", 8, 10, false)]    // 80%
    [InlineData("T-50", 9, 10, true)]     // 90%
    [InlineData("T-51", 11, 10, true)]    // above 100% after capacity cut (A-09)
    public void BR8_HubProtection(string id, int active, int capacity, bool protectedHub)
    {
        _ = id;
        Assert.Equal(protectedHub, new HubLoad(1, active, capacity).IsProtected);
    }

    [Theory]
    [InlineData("T-52", 2, 10, true)]     // 20% -> quiet
    [InlineData("T-53", 3, 10, false)]    // exactly 30% -> not quiet
    public void BR7_QuietFromLoad(string id, int active, int capacity, bool quiet)
    {
        _ = id;
        Assert.Equal(quiet, new HubLoad(1, active, capacity).IsQuiet);
    }

    // ---------- BR12 quantity per line (0/1, 20/21) and lines per order (30/31) ----------
    [Theory]
    [InlineData("T-54", 0, false)]
    [InlineData("T-55", 1, true)]
    [InlineData("T-56", 20, true)]
    [InlineData("T-57", 21, false)]
    public void BR12_QuantityPerLine(string id, int qty, bool valid)
    {
        _ = id;
        var lines = new[] { new CartLine(1, qty) };
        if (valid) OrderRules.ValidateLineLimits(lines);
        else Assert.Equal("BR12", Assert.Throws<BusinessRuleException>(() => OrderRules.ValidateLineLimits(lines)).RuleId);
    }

    [Theory]
    [InlineData("T-58", 0, false)]
    [InlineData("T-59", 1, true)]
    [InlineData("T-60", 30, true)]
    [InlineData("T-61", 31, false)]
    public void BR12_LinesPerOrder(string id, int lineCount, bool valid)
    {
        _ = id;
        var lines = Enumerable.Range(1, lineCount).Select(i => new CartLine(i, 1)).ToArray();
        if (valid) OrderRules.ValidateLineLimits(lines);
        else Assert.Equal("BR12", Assert.Throws<BusinessRuleException>(() => OrderRules.ValidateLineLimits(lines)).RuleId);
    }

    // ---------- BR13 methods by actor type (Strategy selection) ----------
    private static readonly PaymentStrategyRegistry Registry = new(new IPaymentStrategy[]
        { new MoMoPayment(), new VNPayPayment(), new ApplePayPayment(), new PayPalPayment(), new CashOnDeliveryPayment() });

    [Fact(DisplayName = "T-62 BR13 Local Customer sees MoMo, VNPay, COD only")]
    public void BR13_Local() =>
        Assert.Equal(new[] { "MOMO", "VNPAY", "COD" }, Registry.Available(CustomerType.Local, 200_000).Select(s => s.Code));

    [Fact(DisplayName = "T-63 BR13 Foreign Tourist sees Apple Pay, PayPal, COD only")]
    public void BR13_Tourist() =>
        Assert.Equal(new[] { "APPLEPAY", "PAYPAL", "COD" }, Registry.Available(CustomerType.Tourist, 200_000).Select(s => s.Code));

    [Theory]
    [InlineData("T-64", "PAYPAL", CustomerType.Local)]
    [InlineData("T-65", "MOMO", CustomerType.Tourist)]
    public void BR13_OtherGroupRejected(string id, string code, CustomerType type)
    {
        _ = id;
        Assert.Equal("BR13", Assert.Throws<BusinessRuleException>(() => Registry.Resolve(code, type, 200_000)).RuleId);
    }

    // ---------- BR14 COD limit (boundary 1,000,000 / 1,001,000) ----------
    [Theory]
    [InlineData("T-66", 1_000_000, true)]
    [InlineData("T-67", 1_001_000, false)]
    public void BR14_CodLimit(string id, int total, bool allowed)
    {
        _ = id;
        Assert.Equal(allowed, Registry.Available(CustomerType.Local, total).Any(s => s.Code == "COD"));
        if (!allowed)
            Assert.Equal("BR14", Assert.Throws<BusinessRuleException>(() => Registry.Resolve("COD", CustomerType.Local, total)).RuleId);
    }

    // ---------- NFR2 / Change Request readiness ----------
    private sealed class ZaloPayPayment : OnlineGatewayPayment
    {
        public override string Code => "ZALOPAY";
        public override string DisplayName => "ZaloPay";
        public override bool IsAllowedFor(CustomerType t) => t == CustomerType.Local;
    }

    [Fact(DisplayName = "C-01 NFR2 a new payment method plugs in without editing existing strategies")]
    public void NewMethodPlugsIn()
    {
        var registry = new PaymentStrategyRegistry(new IPaymentStrategy[]
            { new MoMoPayment(), new VNPayPayment(), new ApplePayPayment(), new PayPalPayment(), new CashOnDeliveryPayment(), new ZaloPayPayment() });
        Assert.Contains("ZALOPAY", registry.Available(CustomerType.Local, 200_000).Select(s => s.Code));
        Assert.DoesNotContain("ZALOPAY", registry.Available(CustomerType.Tourist, 200_000).Select(s => s.Code));
    }
}
