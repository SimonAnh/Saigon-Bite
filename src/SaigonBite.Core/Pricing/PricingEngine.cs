using SaigonBite.Core.Abstractions;
using SaigonBite.Core.Domain;

namespace SaigonBite.Core.Pricing;

public interface IPricingEngine
{
    PriceBreakdown Calculate(PricingInput input);
}

/// <summary>
/// Pure pricing function (no database, no clock, no UI) implementing BR1-BR11 in the fixed
/// order of BR10. Lives in the Business Logic Layer so every threshold can be unit-tested (NFR5)
/// and a new pricing rule from a Change Request touches this class only (NFR2).
/// </summary>
public sealed class PricingEngine : IPricingEngine
{
    public const decimal MinimumSubtotal = 50_000m;           // BR1
    public const decimal MaxDistanceKm = 8.0m;                // BR2
    public const decimal FreeDeliveryThreshold = 300_000m;    // BR6
    public const decimal QuietLoadThresholdPct = 30m;         // BR7
    public const decimal QuietDiscountRate = 0.10m;           // BR7
    public const decimal RushRate = 0.20m;                    // BR4
    public const decimal RainSurchargeAmount = 10_000m;       // BR5

    public PriceBreakdown Calculate(PricingInput input)
    {
        if (input.Lines is null || input.Lines.Count == 0)
            throw new BusinessRuleException("BR12", "An order must have at least one line.");

        // (1) S = sum of price x quantity
        decimal s = input.Lines.Sum(l => l.UnitPrice * l.Quantity);
        if (s < MinimumSubtotal)
            throw new BusinessRuleException("BR1", $"Minimum order is {MinimumSubtotal:N0} VND (subtotal {s:N0}).");
        if (input.DistanceKm < 0)
            throw new BusinessRuleException("BR2", "Distance cannot be negative.");
        if (input.DistanceKm > MaxDistanceKm)
            throw new BusinessRuleException("BR2", $"Delivery address is {input.DistanceKm} km away; coverage is {MaxDistanceKm} km.");

        // (2) Q per BR7: 10% of S when load at placement is below 30% (exactly 30% gives no discount)
        decimal q = input.HubLoadPct < QuietLoadThresholdPct ? s * QuietDiscountRate : 0m;

        // (3) V per BR9
        var (v, applied, message) = VoucherDiscount(input.Voucher, s, q, input.PlacedAt);

        // (4) F = S - Q - V
        decimal f = s - q - v;

        // (5) D per BR3, waived per BR6
        bool waived = s >= FreeDeliveryThreshold;
        decimal d = waived ? 0m : DeliveryFee(input.DistanceKm);

        // (6) R per BR4, only if D is not waived
        decimal r = !waived && IsRushHour(input.PlacedAt) ? d * RushRate : 0m;

        // (7) R2 per BR5 (still applies with free delivery)
        decimal r2 = input.RainFlag ? RainSurchargeAmount : 0m;

        // (8) Raw total, (9) round once at the end (BR11)
        decimal raw = f + d + r + r2;
        decimal total = RoundToThousand(raw);

        return new PriceBreakdown(s, q, v, f, d, r, r2, raw, total, waived, applied, message);
    }

    /// <summary>
    /// BR3: up to 2.0 km = 15,000; over 2.0 up to 5.0 km = 15,000 + 5,000 x ceil(km - 2);
    /// over 5.0 up to 8.0 km = 30,000 + 7,000 x ceil(km - 5). 2.01 km counts as 1 extra km.
    /// </summary>
    public static decimal DeliveryFee(decimal km)
    {
        if (km <= 2.0m) return 15_000m;
        if (km <= 5.0m) return 15_000m + 5_000m * Math.Ceiling(km - 2.0m);
        return 30_000m + 7_000m * Math.Ceiling(km - 5.0m);
    }

    /// <summary>BR4: [11:00, 13:00) or [17:30, 19:30) — start inclusive, end exclusive.</summary>
    public static bool IsRushHour(DateTime placedAt)
    {
        var t = placedAt.TimeOfDay;
        return (t >= new TimeSpan(11, 0, 0) && t < new TimeSpan(13, 0, 0))
            || (t >= new TimeSpan(17, 30, 0) && t < new TimeSpan(19, 30, 0));
    }

    /// <summary>BR11: nearest 1,000, half rounds up (64,500 -> 65,000; 64,499 -> 64,000).</summary>
    public static decimal RoundToThousand(decimal raw) =>
        Math.Round(raw / 1000m, 0, MidpointRounding.AwayFromZero) * 1000m;

    /// <summary>
    /// BR9: active, within validity dates (end date inclusive, checked at the snapshot time, A-06),
    /// minimum subtotal checked against S. PERCENT: p% of (S - Q) capped; FIXED: never more than (S - Q).
    /// An invalid voucher gives V = 0 with a message; the order can still go ahead (UC1.1 A5).
    /// </summary>
    public static (decimal discount, bool applied, string? message) VoucherDiscount(VoucherInfo? v, decimal s, decimal q, DateTime at)
    {
        if (v is null) return (0m, false, null);
        if (!v.IsActive) return (0m, false, $"Voucher {v.Code} is not active.");
        if (at.Date < v.ValidFrom.Date || at.Date > v.ValidTo.Date) return (0m, false, $"Voucher {v.Code} is not valid on {at:dd/MM/yyyy}.");
        if (s < v.MinSubtotal) return (0m, false, $"Voucher {v.Code} needs a subtotal of at least {v.MinSubtotal:N0} VND.");

        decimal baseAmount = s - q;
        decimal discount = v.Type == VoucherType.Percent
            ? baseAmount * v.Value / 100m
            : v.Value;
        if (v.Type == VoucherType.Percent && v.MaxDiscount.HasValue) discount = Math.Min(discount, v.MaxDiscount.Value);
        discount = Math.Min(discount, baseAmount);
        return (discount, true, null);
    }
}
