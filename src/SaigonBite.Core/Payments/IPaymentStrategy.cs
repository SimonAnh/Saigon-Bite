using SaigonBite.Core.Domain;

namespace SaigonBite.Core.Payments;

public sealed record PaymentRequest(int OrderId, decimal Amount);

public sealed record PaymentResult(bool Success, PaymentStatus Status, string Reference, string Message);

/// <summary>
/// Strategy pattern for payments (spec section G, BR13). One class per method.
/// A new payment method = one new class implementing this interface + one registration line;
/// no existing payment class is edited (NFR2, Open/Closed principle).
/// </summary>
public interface IPaymentStrategy
{
    /// <summary>Stable code stored on the order, e.g. "MOMO".</summary>
    string Code { get; }
    string DisplayName { get; }
    /// <summary>True for online methods that are charged at placement (A-03).</summary>
    bool IsOnline { get; }
    /// <summary>Which customer group may use this method (BR13).</summary>
    bool IsAllowedFor(CustomerType customerType);
    /// <summary>Method-specific amount rules (e.g. COD limit, BR14). Default: any amount.</summary>
    bool AcceptsAmount(decimal roundedTotal);
    PaymentResult Pay(PaymentRequest request);
    PaymentResult Refund(PaymentRequest request);
}

/// <summary>Shared behaviour of the simulated online gateways (standard tiers may mock payments).</summary>
public abstract class OnlineGatewayPayment : IPaymentStrategy
{
    public abstract string Code { get; }
    public abstract string DisplayName { get; }
    public bool IsOnline => true;
    public abstract bool IsAllowedFor(CustomerType customerType);
    public virtual bool AcceptsAmount(decimal roundedTotal) => roundedTotal > 0;

    public virtual PaymentResult Pay(PaymentRequest request) =>
        new(true, PaymentStatus.Paid, $"{Code}-{request.OrderId}-{Guid.NewGuid():N}"[..24], $"{DisplayName} payment approved (simulated).");

    public virtual PaymentResult Refund(PaymentRequest request) =>
        new(true, PaymentStatus.Refunded, $"{Code}-RF-{Guid.NewGuid():N}"[..20], $"{DisplayName} refund of {request.Amount:N0} VND issued (simulated).");
}
