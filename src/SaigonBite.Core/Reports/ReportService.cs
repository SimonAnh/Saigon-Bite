using SaigonBite.Core.Abstractions;
using SaigonBite.Core.Domain;
using SaigonBite.Core.Hubs;

namespace SaigonBite.Core.Reports;

public sealed record HubUtilizationRow(int HubId, string HubName, bool IsActive, int OrdersHandled,
                                       double? AvgPrepMinutes, decimal CurrentLoadPct, int Capacity, int QuietDiscounts);

/// <summary>Report R2 – Hub Utilization (owner UC3). Report R1 is in RevenueReportService (owner UC1).</summary>
public sealed class ReportService
{
    private readonly IOrderRepository _orders;
    private readonly IHubRepository _hubs;
    private readonly HubService _hubService;

    public ReportService(IOrderRepository orders, IHubRepository hubs, HubService hubService)
    {
        _orders = orders; _hubs = hubs; _hubService = hubService;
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
