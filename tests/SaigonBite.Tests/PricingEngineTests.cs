using SaigonBite.Core.Abstractions;
using SaigonBite.Core.Domain;
using SaigonBite.Core.Pricing;

namespace SaigonBite.Tests;

/// <summary>
/// EP/BVA tests for every numeric threshold of the pricing rules BR1–BR11 (report section 3.4.2).
/// Test IDs (T-xx) are the first argument of each case and match the Test Plan table.
/// </summary>
public class PricingEngineTests
{
    private static readonly PricingEngine Engine = new();
    private static readonly DateTime At1500 = new(2026, 11, 17, 15, 0, 0);

    /// <summary>Default input: not quiet (load 50%), no rush, no rain, 1 km.</summary>
    private static PricingInput Input(decimal subtotal, decimal km = 1m, DateTime? at = null, decimal load = 50m, bool rain = false, VoucherInfo? v = null) =>
        new(new[] { new PriceLine(subtotal, 1) }, km, at ?? At1500, load, rain, v);

    // ---------- BR1 minimum order (boundary 49,999 / 50,000) ----------
    [Theory]
    [InlineData("T-01", 49_999, false)]   // just below boundary -> invalid partition
    [InlineData("T-02", 50_000, true)]    // on boundary -> valid
    [InlineData("T-03", 30_000, false)]   // EP: clearly invalid
    [InlineData("T-04", 120_000, true)]   // EP: clearly valid
    public void BR1_MinimumOrder(string id, int subtotal, bool accepted)
    {
        _ = id;
        if (accepted) Assert.Equal(subtotal, Engine.Calculate(Input(subtotal)).Subtotal);
        else Assert.Equal("BR1", Assert.Throws<BusinessRuleException>(() => Engine.Calculate(Input(subtotal))).RuleId);
    }

    // ---------- BR2 coverage (boundary 8.0 / 8.01 km) ----------
    [Theory]
    [InlineData("T-05", "8.0", true)]
    [InlineData("T-06", "8.01", false)]
    [InlineData("T-07", "0", true)]       // EP: same building
    [InlineData("T-08", "12.5", false)]   // EP: far outside
    public void BR2_Coverage(string id, string km, bool accepted)
    {
        _ = id;
        var input = Input(100_000, decimal.Parse(km, System.Globalization.CultureInfo.InvariantCulture));
        if (accepted) Engine.Calculate(input);
        else Assert.Equal("BR2", Assert.Throws<BusinessRuleException>(() => Engine.Calculate(input)).RuleId);
    }

    // ---------- BR3 delivery fee bands ----------
    [Theory]
    [InlineData("T-09", "0.5", 15_000)]
    [InlineData("T-10", "2.0", 15_000)]   // upper edge of band 1
    [InlineData("T-11", "2.01", 20_000)]  // 2.01 km counts as 1 extra km
    [InlineData("T-12", "3.2", 25_000)]   // spec worked example
    [InlineData("T-13", "5.0", 30_000)]   // upper edge of band 2
    [InlineData("T-14", "5.01", 37_000)]  // first km of band 3
    [InlineData("T-15", "8.0", 51_000)]   // upper edge of band 3
    public void BR3_DeliveryFeeBands(string id, string km, int expectedFee)
    {
        _ = id;
        var d = decimal.Parse(km, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(expectedFee, PricingEngine.DeliveryFee(d));
        Assert.Equal(expectedFee, Engine.Calculate(Input(100_000, d)).DeliveryFee);
    }

    // ---------- BR4 rush-hour windows [11:00,13:00) and [17:30,19:30) ----------
    [Theory]
    [InlineData("T-16", 10, 59, false)]
    [InlineData("T-17", 11, 0, true)]     // start inclusive
    [InlineData("T-18", 12, 59, true)]
    [InlineData("T-19", 13, 0, false)]    // end exclusive
    [InlineData("T-20", 17, 29, false)]
    [InlineData("T-21", 17, 30, true)]
    [InlineData("T-22", 19, 29, true)]
    [InlineData("T-23", 19, 30, false)]
    public void BR4_RushHour(string id, int hour, int minute, bool rush)
    {
        _ = id;
        var at = new DateTime(2026, 11, 17, hour, minute, 0);
        var p = Engine.Calculate(Input(100_000, 3.2m, at));      // D = 25,000
        Assert.Equal(rush ? 5_000m : 0m, p.RushSurcharge);       // R = 20% of D
    }

    // ---------- BR5 heavy-rain surcharge ----------
    [Theory]
    [InlineData("T-24", true, 10_000)]
    [InlineData("T-25", false, 0)]
    public void BR5_RainSurcharge(string id, bool rain, int expected)
    {
        _ = id;
        Assert.Equal(expected, Engine.Calculate(Input(100_000, rain: rain)).RainSurcharge);
    }

    // ---------- BR6 free delivery (boundary 299,999 / 300,000) ----------
    [Theory]
    [InlineData("T-26", 299_999, false)]
    [InlineData("T-27", 300_000, true)]
    public void BR6_FreeDelivery(string id, int subtotal, bool waived)
    {
        _ = id;
        var rushAt = new DateTime(2026, 11, 17, 12, 0, 0);
        var p = Engine.Calculate(Input(subtotal, 3.2m, rushAt, rain: true));
        Assert.Equal(waived, p.DeliveryWaived);
        Assert.Equal(waived ? 0m : 25_000m, p.DeliveryFee);
        Assert.Equal(waived ? 0m : 5_000m, p.RushSurcharge);     // R waived together with D
        Assert.Equal(10_000m, p.RainSurcharge);                  // R2 still applies
    }

    // ---------- BR7 Quiet Kitchen (boundary 29% / 30%) ----------
    [Theory]
    [InlineData("T-28", "29", 10_000)]
    [InlineData("T-29", "29.99", 10_000)]
    [InlineData("T-30", "30", 0)]         // exactly 30% -> no discount
    [InlineData("T-31", "0", 10_000)]     // EP: empty kitchen
    public void BR7_QuietKitchen(string id, string load, int expectedQ)
    {
        _ = id;
        var p = Engine.Calculate(Input(100_000, load: decimal.Parse(load, System.Globalization.CultureInfo.InvariantCulture)));
        Assert.Equal(expectedQ, p.QuietDiscount);
    }

    // ---------- BR9 vouchers (cap, minimum subtotal, type, validity) ----------
    private static VoucherInfo Percent10Cap30k(bool active = true) =>
        new("SAVE10", VoucherType.Percent, 10, 30_000, 100_000, new DateTime(2026, 11, 1), new DateTime(2026, 11, 30), active);

    [Fact(DisplayName = "T-32 BR9 percent voucher limited by its cap")]
    public void BR9_PercentCapped()
    {
        var p = Engine.Calculate(Input(500_000, v: Percent10Cap30k()));        // 10% of 500,000 = 50,000 -> cap 30,000
        Assert.Equal(30_000m, p.VoucherDiscount);
    }

    [Fact(DisplayName = "T-33 BR9 percent applies to (S - Q), below the cap")]
    public void BR9_PercentOnSMinusQ()
    {
        var p = Engine.Calculate(Input(200_000, load: 20m, v: Percent10Cap30k()));   // Q = 20,000; V = 10% x 180,000
        Assert.Equal(18_000m, p.VoucherDiscount);
        Assert.Equal(162_000m, p.FoodTotal);
    }

    [Theory]
    [InlineData("T-34", 99_999, false)]   // min subtotal checked against S
    [InlineData("T-35", 100_000, true)]
    public void BR9_MinimumSubtotal(string id, int subtotal, bool applied)
    {
        _ = id;
        var p = Engine.Calculate(Input(subtotal, v: Percent10Cap30k()));
        Assert.Equal(applied, p.VoucherApplied);
        if (!applied) Assert.Equal(0m, p.VoucherDiscount);
    }

    [Fact(DisplayName = "T-36 BR9 fixed voucher never more than (S - Q)")]
    public void BR9_FixedNeverAboveSMinusQ()
    {
        var v = new VoucherInfo("BIG", VoucherType.Fixed, 80_000, null, 0, new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), true);
        var p = Engine.Calculate(Input(60_000, load: 10m, v: v));               // S - Q = 54,000
        Assert.Equal(54_000m, p.VoucherDiscount);
        Assert.Equal(0m, p.FoodTotal);
    }

    [Theory]
    [InlineData("T-37", 30, true)]        // last valid day (end date inclusive, A-06)
    [InlineData("T-38", 31, false)]       // day after expiry
    public void BR9_ValidityDates(string id, int dayInNovOrDec, bool applied)
    {
        _ = id;
        var at = dayInNovOrDec == 31 ? new DateTime(2026, 12, 1, 15, 0, 0) : new DateTime(2026, 11, dayInNovOrDec, 15, 0, 0);
        Assert.Equal(applied, Engine.Calculate(Input(200_000, at: at, v: Percent10Cap30k())).VoucherApplied);
    }

    [Fact(DisplayName = "T-39 BR9 inactive voucher gives no discount")]
    public void BR9_Inactive() =>
        Assert.False(Engine.Calculate(Input(200_000, v: Percent10Cap30k(active: false))).VoucherApplied);

    // ---------- BR10 order of calculation ----------
    [Fact(DisplayName = "T-40 BR10 spec worked example = 205,000")]
    public void BR10_WorkedExample()
    {
        var p = Engine.Calculate(new PricingInput(new[] { new PriceLine(50_000, 4) }, 3.2m, At1500, 20m, false));
        Assert.Equal(200_000m, p.Subtotal);
        Assert.Equal(20_000m, p.QuietDiscount);
        Assert.Equal(0m, p.VoucherDiscount);
        Assert.Equal(180_000m, p.FoodTotal);
        Assert.Equal(25_000m, p.DeliveryFee);
        Assert.Equal(0m, p.RushSurcharge);
        Assert.Equal(0m, p.RainSurcharge);
        Assert.Equal(205_000m, p.Total);
    }

    [Fact(DisplayName = "T-41 BR10 all components together in the fixed order")]
    public void BR10_AllComponents()
    {
        // S=250,000; Q=25,000; V=10% of 225,000=22,500; F=202,500; D(6.3km)=30,000+7,000x2=44,000;
        // R=8,800 (rush 18:00); R2=10,000; raw=265,300 -> 265,000
        var p = Engine.Calculate(new PricingInput(new[] { new PriceLine(125_000, 2) }, 6.3m,
            new DateTime(2026, 11, 17, 18, 0, 0), 10m, true, Percent10Cap30k()));
        Assert.Equal(new[] { 250_000m, 25_000m, 22_500m, 202_500m, 44_000m, 8_800m, 10_000m, 265_300m, 265_000m },
                     new[] { p.Subtotal, p.QuietDiscount, p.VoucherDiscount, p.FoodTotal, p.DeliveryFee, p.RushSurcharge, p.RainSurcharge, p.RawTotal, p.Total });
    }

    // ---------- BR11 rounding once, nearest 1,000, half up ----------
    [Theory]
    [InlineData("T-42", 64_950, 65_000)]
    [InlineData("T-43", 64_499, 64_000)]
    [InlineData("T-44", 64_500, 65_000)]  // exactly half rounds up
    [InlineData("T-45", 65_000, 65_000)]
    public void BR11_RoundToThousand(string id, int raw, int expected)
    {
        _ = id;
        Assert.Equal(expected, PricingEngine.RoundToThousand(raw));
    }

    [Fact(DisplayName = "T-46 BR11 engine rounds only the raw total (intermediate values not rounded)")]
    public void BR11_OnlyTotalRounded()
    {
        // S = 55,500 at 0% load: Q = 5,550 (not rounded), F = 49,950, D = 15,000, raw = 64,950 -> 65,000
        var p = Engine.Calculate(Input(55_500, load: 0m));
        Assert.Equal(5_550m, p.QuietDiscount);
        Assert.Equal(64_950m, p.RawTotal);
        Assert.Equal(65_000m, p.Total);
    }
}
