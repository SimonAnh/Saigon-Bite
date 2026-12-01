using SaigonBite.Core.Domain;

namespace SaigonBite.Core.Payments;

// ---- Local Customer methods (BR13) ----
public sealed class MoMoPayment : OnlineGatewayPayment
{
    public override string Code => "MOMO";
    public override string DisplayName => "MoMo";
    public override bool IsAllowedFor(CustomerType t) => t == CustomerType.Local;
}

public sealed class VNPayPayment : OnlineGatewayPayment
{
    public override string Code => "VNPAY";
    public override string DisplayName => "VNPay";
    public override bool IsAllowedFor(CustomerType t) => t == CustomerType.Local;
}

// ---- Foreign Tourist methods (BR13) ----
public sealed class ApplePayPayment : OnlineGatewayPayment
{
    public override string Code => "APPLEPAY";
    public override string DisplayName => "Apple Pay";
    public override bool IsAllowedFor(CustomerType t) => t == CustomerType.Tourist;
}

public sealed class PayPalPayment : OnlineGatewayPayment
{
    public override string Code => "PAYPAL";
    public override string DisplayName => "PayPal";
    public override bool IsAllowedFor(CustomerType t) => t == CustomerType.Tourist;
}

// ---- Both groups ----
/// <summary>
/// BR14: Cash on Delivery only if the rounded total is 1,000,000 VND or less.
/// Nothing is charged at placement; the shipper confirms cash before Delivered.
/// </summary>
public sealed class CashOnDeliveryPayment : IPaymentStrategy
{
    public const decimal Limit = 1_000_000m;

    public string Code => Payment.CashOnDeliveryCode;
    public string DisplayName => "Cash on Delivery";
    public bool IsOnline => false;
    public bool IsAllowedFor(CustomerType t) => true;
    public bool AcceptsAmount(decimal roundedTotal) => roundedTotal <= Limit;

    public PaymentResult Pay(PaymentRequest request) =>
        new(true, PaymentStatus.Pending, $"COD-{request.OrderId}", "Cash will be collected by the shipper.");

    public PaymentResult Refund(PaymentRequest request) =>
        new(true, PaymentStatus.NotCollected, $"COD-{request.OrderId}", "No cash was collected, nothing to refund.");
}
