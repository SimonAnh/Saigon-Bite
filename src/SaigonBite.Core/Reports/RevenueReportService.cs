using SaigonBite.Core.Abstractions;
using SaigonBite.Core.Domain;

namespace SaigonBite.Core.Reports;

/// <summary>One row of Report R1: a category or payment method, its order count and amount.</summary>
public sealed record AmountRow(string Key, int Orders, decimal Amount)
{
    /// <summary>Share of this row in the given total, in percent (one decimal).</summary>
    public decimal SharePct(decimal total) => total == 0 ? 0 : Math.Round(Amount * 100m / total, 1);
}

/// <summary>
/// Report R1. ByCategory sums item sales (unit price x quantity, before discounts and fees);
/// ByPaymentMethod sums the rounded order totals actually charged.
/// </summary>
public sealed record RevenueReport(DateTime From, DateTime To, int OrderCount, decimal TotalRevenue, decimal ItemSales,
                                   IReadOnlyList<AmountRow> ByCategory, IReadOnlyList<AmountRow> ByPaymentMethod);

/// <summary>
/// R1 – Revenue Report (FR15). Owner: Trần Hoàng Anh (UC1).
/// Total revenue for a chosen date range, by brand category and by payment method.
/// Cancelled and Failed orders are excluded (spec section F).
/// </summary>
public sealed class RevenueReportService
{
    /// <summary>Statuses that never count as revenue.</summary>
    public static readonly IReadOnlySet<OrderStatus> ExcludedStatuses =
        new HashSet<OrderStatus> { OrderStatus.Cancelled, OrderStatus.Failed };

    private readonly IOrderRepository _orders;

    public RevenueReportService(IOrderRepository orders) => _orders = orders;

    /// <summary>True if the order counts as revenue (not Cancelled or Failed).</summary>
    public static bool CountsAsRevenue(Order order) => !ExcludedStatuses.Contains(order.Status);

    /// <summary>
    /// Builds R1 for [from, to], both dates inclusive (placement date, Vietnam time).
    /// If the dates are given in the wrong order they are swapped.
    /// </summary>
    public RevenueReport Build(DateTime from, DateTime to)
    {
        var start = from.Date;
        var end = to.Date;
        if (end < start) (start, end) = (end, start);

        var orders = _orders.ListAll()
            .Where(o => o.PlacedAt.Date >= start && o.PlacedAt.Date <= end)
            .Where(CountsAsRevenue)
            .ToList();

        var byCategory = orders
            .SelectMany(o => o.Lines.Select(l => (OrderId: o.Id, Category: string.IsNullOrWhiteSpace(l.Category) ? "other" : l.Category, l.LineTotal)))
            .GroupBy(x => x.Category)
            .Select(g => new AmountRow(g.Key, g.Select(x => x.OrderId).Distinct().Count(), g.Sum(x => x.LineTotal)))
            .OrderByDescending(r => r.Amount).ThenBy(r => r.Key)
            .ToList();

        var byMethod = orders
            .GroupBy(o => o.PaymentMethod)
            .Select(g => new AmountRow(g.Key, g.Count(), g.Sum(o => o.Total)))
            .OrderByDescending(r => r.Amount).ThenBy(r => r.Key)
            .ToList();

        return new RevenueReport(start, end, orders.Count, orders.Sum(o => o.Total),
                                 byCategory.Sum(r => r.Amount), byCategory, byMethod);
    }
}
