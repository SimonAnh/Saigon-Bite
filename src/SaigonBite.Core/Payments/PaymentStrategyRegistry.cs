using SaigonBite.Core.Abstractions;
using SaigonBite.Core.Domain;

namespace SaigonBite.Core.Payments;

/// <summary>
/// Selection mechanism of the Strategy pattern: depends on the actor (customer) type (spec G).
/// Receives every registered IPaymentStrategy from dependency injection, so it never changes
/// when a method is added.
/// </summary>
public sealed class PaymentStrategyRegistry
{
    private readonly IReadOnlyList<IPaymentStrategy> _strategies;

    public PaymentStrategyRegistry(IEnumerable<IPaymentStrategy> strategies) => _strategies = strategies.ToList();

    /// <summary>Methods the customer type may use (BR13), regardless of amount.</summary>
    public IReadOnlyList<IPaymentStrategy> ForCustomer(CustomerType type) =>
        _strategies.Where(s => s.IsAllowedFor(type)).ToList();

    /// <summary>Methods offered at checkout for this customer and rounded total (BR13, BR14).</summary>
    public IReadOnlyList<IPaymentStrategy> Available(CustomerType type, decimal roundedTotal) =>
        _strategies.Where(s => s.IsAllowedFor(type) && s.AcceptsAmount(roundedTotal)).ToList();

    public IPaymentStrategy Get(string code) =>
        _strategies.FirstOrDefault(s => string.Equals(s.Code, code, StringComparison.OrdinalIgnoreCase))
        ?? throw new BusinessRuleException("BR13", $"Unknown payment method '{code}'.");

    /// <summary>Resolves a method and enforces BR13 and BR14 in the business layer.</summary>
    public IPaymentStrategy Resolve(string code, CustomerType type, decimal roundedTotal)
    {
        var strategy = Get(code);
        if (!strategy.IsAllowedFor(type))
            throw new BusinessRuleException("BR13", $"{strategy.DisplayName} is not available for {type} customers.");
        if (!strategy.AcceptsAmount(roundedTotal))
            throw new BusinessRuleException("BR14", $"{strategy.DisplayName} is not allowed for a total of {roundedTotal:N0} VND (limit {CashOnDeliveryPayment.Limit:N0}).");
        return strategy;
    }
}
