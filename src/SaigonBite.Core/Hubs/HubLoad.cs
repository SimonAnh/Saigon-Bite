namespace SaigonBite.Core.Hubs;

/// <summary>
/// BR8 hub load = (orders in Confirmed or Preparing) / capacity. The order being placed is not counted.
/// </summary>
public sealed record HubLoad(int HubId, int ActiveOrders, int Capacity)
{
    public const decimal ProtectionThresholdPct = 90m;

    public decimal Percent => Capacity <= 0 ? 100m : ActiveOrders * 100m / Capacity;
    /// <summary>BR7: Quiet Kitchen discount applies below 30%.</summary>
    public bool IsQuiet => Percent < Pricing.PricingEngine.QuietLoadThresholdPct;
    /// <summary>BR8: at 90% or above the hub rejects new orders.</summary>
    public bool IsProtected => Percent >= ProtectionThresholdPct;
}
