using SaigonBite.Core.Domain;

namespace SaigonBite.Core.Pricing;

/// <summary>One priced line: unit price x quantity.</summary>
public sealed record PriceLine(decimal UnitPrice, int Quantity);

/// <summary>Voucher data needed by BR9 (decoupled from the EF entity).</summary>
public sealed record VoucherInfo(
    string Code, VoucherType Type, decimal Value, decimal? MaxDiscount,
    decimal MinSubtotal, DateTime ValidFrom, DateTime ValidTo, bool IsActive)
{
    public static VoucherInfo From(Voucher v) =>
        new(v.Code, v.Type, v.Value, v.MaxDiscount, v.MinSubtotal, v.ValidFrom, v.ValidTo, v.IsActive);
}

/// <summary>
/// Everything the engine needs. PlacedAt, HubLoadPct and RainFlag form the price snapshot (BR17):
/// a recalculation after an edit passes the stored snapshot, never the current conditions.
/// </summary>
public sealed record PricingInput(
    IReadOnlyList<PriceLine> Lines,
    decimal DistanceKm,
    DateTime PlacedAt,
    decimal HubLoadPct,
    bool RainFlag,
    VoucherInfo? Voucher = null);

/// <summary>Result of the 9 steps of BR10. Only Total is rounded (BR11).</summary>
public sealed record PriceBreakdown(
    decimal Subtotal,         // S
    decimal QuietDiscount,    // Q
    decimal VoucherDiscount,  // V
    decimal FoodTotal,        // F
    decimal DeliveryFee,      // D
    decimal RushSurcharge,    // R
    decimal RainSurcharge,    // R2
    decimal RawTotal,
    decimal Total,
    bool DeliveryWaived,
    bool VoucherApplied,
    string? VoucherMessage);
