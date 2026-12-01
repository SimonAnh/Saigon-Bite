namespace SaigonBite.Core.Domain;

/// <summary>
/// UC1 aggregate root. Stores the price snapshot (BR17) and the full price breakdown (BR10),
/// so prices stay reproducible and reports stay correct. Never hard-deleted.
/// </summary>
public class Order
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public CustomerType CustomerType { get; set; }
    public int HubId { get; set; }
    public int? ShipperId { get; set; }
    public string DeliveryAddress { get; set; } = "";
    public decimal DistanceKm { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.Placed;

    // ---- Price snapshot taken at placement (BR17) ----
    public DateTime PlacedAt { get; set; }
    public decimal SnapHubLoadPct { get; set; }
    public bool SnapRainFlag { get; set; }

    // ---- Voucher (BR9) ----
    public int? VoucherId { get; set; }
    public string? VoucherCode { get; set; }

    // ---- Price breakdown (BR10) ----
    public decimal Subtotal { get; set; }          // S
    public decimal QuietDiscount { get; set; }     // Q
    public decimal VoucherDiscount { get; set; }   // V
    public decimal FoodTotal { get; set; }         // F
    public decimal DeliveryFee { get; set; }       // D
    public decimal RushSurcharge { get; set; }     // R
    public decimal RainSurcharge { get; set; }     // R2
    public decimal RawTotal { get; set; }
    public decimal Total { get; set; }             // rounded once (BR11)

    // ---- Payment (BR13, BR14) ----
    public string PaymentMethod { get; set; } = "";
    public bool CashCollected { get; set; }
    public string? CancelReason { get; set; }

    public List<OrderLine> Lines { get; set; } = new();
    public List<OrderStatusHistory> History { get; set; } = new();
    public List<Payment> Payments { get; set; } = new();

    public bool IsTerminal => Status is OrderStatus.Delivered or OrderStatus.Cancelled or OrderStatus.Failed;
    public bool IsCashOnDelivery => PaymentMethod == Payment.CashOnDeliveryCode;

    /// <summary>Net amount actually paid online (successful charges minus refunds).</summary>
    public decimal NetPaid =>
        Payments.Where(p => p.Kind == PaymentKind.Charge && p.Status is PaymentStatus.Paid or PaymentStatus.Refunded or PaymentStatus.PartiallyRefunded).Sum(p => p.Amount)
        - Payments.Where(p => p.Kind == PaymentKind.Refund).Sum(p => p.Amount);
}

/// <summary>Order line with item data copied at order time (unit price snapshot, BR17).</summary>
public class OrderLine
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int MenuItemId { get; set; }
    public string ItemName { get; set; } = "";
    public string BrandName { get; set; } = "";
    public string Category { get; set; } = "";
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public decimal LineTotal => UnitPrice * Quantity;
}

/// <summary>Audit trail of every status change (NFR7). Also feeds Report R2 preparation time.</summary>
public class OrderStatusHistory
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public OrderStatus? FromStatus { get; set; }
    public OrderStatus ToStatus { get; set; }
    public int? ActorUserId { get; set; }
    public ActorRole ActorRole { get; set; }
    public DateTime At { get; set; }
    public string? Reason { get; set; }
}

/// <summary>One row per charge or refund (simulated gateways).</summary>
public class Payment
{
    public const string CashOnDeliveryCode = "COD";

    public int Id { get; set; }
    public int OrderId { get; set; }
    public string Method { get; set; } = "";
    public PaymentKind Kind { get; set; }
    public decimal Amount { get; set; }
    public PaymentStatus Status { get; set; }
    public string Reference { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}
