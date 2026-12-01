using SaigonBite.Core.Abstractions;

namespace SaigonBite.Core.Orders;

public sealed record CartLine(int MenuItemId, int Quantity);

/// <summary>BR12 numeric limits on order lines.</summary>
public static class OrderRules
{
    public const int MinQuantity = 1, MaxQuantity = 20, MinLines = 1, MaxLines = 30;

    public static void ValidateLineLimits(IReadOnlyCollection<CartLine> lines)
    {
        if (lines.Count < MinLines)
            throw new BusinessRuleException("BR12", "An order must have at least 1 line.");
        if (lines.Count > MaxLines)
            throw new BusinessRuleException("BR12", $"An order can have at most {MaxLines} lines (has {lines.Count}).");
        if (lines.GroupBy(l => l.MenuItemId).Any(g => g.Count() > 1))
            throw new BusinessRuleException("BR12", "Each menu item may appear on only one line.");
        foreach (var l in lines)
            if (l.Quantity < MinQuantity || l.Quantity > MaxQuantity)
                throw new BusinessRuleException("BR12", $"Quantity must be between {MinQuantity} and {MaxQuantity} (got {l.Quantity}).");
    }
}
