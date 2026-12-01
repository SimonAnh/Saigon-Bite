using SaigonBite.Core.Abstractions;
using SaigonBite.Core.Domain;
using SaigonBite.Core.Hubs;

namespace SaigonBite.Core.Reports;

public sealed record AmountRow(string Key, int Orders, decimal Amount);

/// <summary>R1. Item sales by brand category (line totals before discounts) and collected totals by payment method.</summary>
public sealed record RevenueReport(DateTime From, DateTime To, int OrderCount, decimal TotalRevenue,
                                   IReadOnlyList<AmountRow> ByCategory, IReadOnlyList<AmountRow> ByPaymentMethod);

public sealed record HubUtilizationRow(int HubId, string HubName, bool IsActive, int OrdersHandled,
                                       double? AvgPrepMinutes, decimal CurrentLoadPct, int Capacity, int QuietDiscounts);

/// <summary>Required reports R1 (owner UC1) and R2 (owner UC3).</summary>
public sealed class ReportService
{
    private readonly IOrderRepository _orders;
    private readonly IHubRepository _hubs;
    private readonly HubService _hubService;

    public ReportService(IOrderRepository orders, IHubRepository hubs, HubService hubService)
    {
        _orders = orders; _hubs = hubs; _hubService = hubService;
    }

    /// <summary>FR15 / R1: for a date range (inclusive). Cancelled and Failed orders are excluded.</summary>
    public RevenueReport Revenue(DateTime from, DateTime to)
    {
        var orders = _orders.ListAll()
            .Where(o => o.PlacedAt.Date >= from.Date && o.PlacedAt.Date <= to.Date)
            .Where(o => o.Status != OrderStatus.Cancelled && o.Status != OrderStatus.Failed)
            .ToList();

        var byCategory = orders
            .SelectMany(o => o.Lines.Select(l => (o.Id, l.Category, l.LineTotal)))
            .GroupBy(x => x.Category)
            .Select(g => new AmountRow(g.Key, g.Select(x => x.Id).Distinct().Count(), g.Sum(x => x.LineTotal)))
            .OrderByDescending(r => r.Amount).ToList();

        var byMethod = orders
            .GroupBy(o => o.PaymentMethod)
            .Select(g => new AmountRow(g.Key, g.Count(), g.Sum(o => o.Total)))
            .OrderByDescending(r => r.Amount).ToList();

        return new RevenueReport(from.Date, to.Date, orders.Count, orders.Sum(o => o.Total), byCategory, byMethod);
    }

    /// <summary>
    /// FR38 / R2: per hub — orders handled (all except Cancelled), average preparation time
    /// Confirmed -> Ready from the status history, current load %, Quiet Kitchen discounts granted.
    /// </summary>
    public List<HubUtilizationRow> HubUtilization()
    {
        var all = _orders.ListAll();
        return _hubs.List(includeDeleted: false).OrderBy(h => h.Name).Select(h =>
        {
            var hubOrders = all.Where(o => o.HubId == h.Id).ToList();
            var prep = hubOrders
                .Select(o => (confirmed: o.History.FirstOrDefault(x => x.ToStatus == OrderStatus.Confirmed)?.At,
                              ready: o.History.FirstOrDefault(x => x.ToStatus == OrderStatus.Ready)?.At))
                .Where(x => x.confirmed.HasValue && x.ready.HasValue)
                .Select(x => (x.ready!.Value - x.confirmed!.Value).TotalMinutes)
                .ToList();
            var load = _hubService.GetLoad(h);
            return new HubUtilizationRow(h.Id, h.Name, h.IsActive,
                hubOrders.Count(o => o.Status != OrderStatus.Cancelled),
                prep.Count == 0 ? null : Math.Round(prep.Average(), 1),
                Math.Round(load.Percent, 1), h.Capacity,
                hubOrders.Count(o => o.QuietDiscount > 0));
        }).ToList();
    }
}
