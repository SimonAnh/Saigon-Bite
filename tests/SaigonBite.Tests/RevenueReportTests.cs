using SaigonBite.Core.Domain;
using SaigonBite.Core.Orders;
using SaigonBite.Core.Reports;
using SaigonBite.Tests.Fakes;

namespace SaigonBite.Tests;

/// <summary>Report R1 – Revenue (FR15). Owner: Trần Hoàng Anh (UC1).</summary>
public class RevenueReportTests
{
    private static readonly DateTime Day17 = new(2026, 11, 17), Day18 = new(2026, 11, 18);

    private static Order PlaceAt(TestWorld w, DateTime at, User customer, string payment, params CartLine[] lines)
    {
        w.Clock.Now = at;
        return w.Place(customer, payment, lines: lines);
    }

    [Fact(DisplayName = "R-01 FR15 Revenue report excludes Cancelled and Failed orders")]
    public void ExcludesCancelledAndFailed()
    {
        var w = new TestWorld();
        var kept = w.Place(w.Local, "MOMO");
        var cancelled = w.Place(w.Local, "MOMO");
        w.Orders.Cancel(cancelled.Id, w.CustomerActor(w.Local));
        var failed = w.Place(w.Tourist, "PAYPAL");
        w.ToOutForDelivery(failed);
        w.Orders.ChangeStatus(failed.Id, OrderStatus.Failed, w.ShipperActor);

        var r = w.Revenue.Build(Day17, Day17);
        Assert.Equal(1, r.OrderCount);
        Assert.Equal(kept.Total, r.TotalRevenue);
        Assert.Equal("MOMO", r.ByPaymentMethod.Single().Key);
        Assert.Equal(200_000m, r.ByCategory.Single(c => c.Key == "noodles").Amount);
    }

    [Fact(DisplayName = "R-03 FR15 date range is inclusive on both ends (BVA 23:59 / 00:00)")]
    public void DateRangeInclusive()
    {
        var w = new TestWorld();
        PlaceAt(w, new DateTime(2026, 11, 16, 23, 59, 0), w.Local, "COD");    // day before From – excluded
        var a = PlaceAt(w, new DateTime(2026, 11, 17, 0, 0, 0), w.Local, "COD");   // first minute of From
        var b = PlaceAt(w, new DateTime(2026, 11, 18, 23, 59, 0), w.Local, "COD"); // last minute of To
        PlaceAt(w, new DateTime(2026, 11, 19, 0, 0, 0), w.Local, "COD");       // day after To – excluded

        var r = w.Revenue.Build(Day17, Day18);
        Assert.Equal(2, r.OrderCount);
        Assert.Equal(a.Total + b.Total, r.TotalRevenue);
    }

    [Fact(DisplayName = "R-04 FR15 revenue by brand category sums item sales and counts orders")]
    public void ByCategory()
    {
        var w = new TestWorld();
        var tea = w.Menu.CreateItem(w.Pho.Id, "Tra da", "drinks", 10_000m);
        w.Place(w.Local, "COD");                                                                  // 4 x Pho bo = 200,000 noodles
        w.Place(w.Local, "COD", lines: new[] { new CartLine(w.PhoGa.Id, 1), new CartLine(tea.Id, 2) });  // 100,000 noodles + 20,000 drinks

        var r = w.Revenue.Build(Day17, Day17);
        var noodles = r.ByCategory.Single(c => c.Key == "noodles");
        var drinks = r.ByCategory.Single(c => c.Key == "drinks");
        Assert.Equal(300_000m, noodles.Amount);
        Assert.Equal(2, noodles.Orders);
        Assert.Equal(20_000m, drinks.Amount);
        Assert.Equal(1, drinks.Orders);
        Assert.Equal(320_000m, r.ItemSales);
        Assert.Equal("noodles", r.ByCategory.First().Key);                                        // sorted by amount
    }

    [Fact(DisplayName = "R-05 FR15 revenue by payment method sums rounded order totals")]
    public void ByPaymentMethod()
    {
        var w = new TestWorld();
        var momo = w.Place(w.Local, "MOMO");
        var cod1 = w.Place(w.Local, "COD");
        var cod2 = w.Place(w.Tourist, "COD");
        var paypal = w.Place(w.Tourist, "PAYPAL");

        var r = w.Revenue.Build(Day17, Day17);
        Assert.Equal(momo.Total, r.ByPaymentMethod.Single(m => m.Key == "MOMO").Amount);
        Assert.Equal(cod1.Total + cod2.Total, r.ByPaymentMethod.Single(m => m.Key == "COD").Amount);
        Assert.Equal(2, r.ByPaymentMethod.Single(m => m.Key == "COD").Orders);
        Assert.Equal(paypal.Total, r.ByPaymentMethod.Single(m => m.Key == "PAYPAL").Amount);
        Assert.Equal(r.TotalRevenue, r.ByPaymentMethod.Sum(m => m.Amount));                    // rows add up to the total
        Assert.Equal(4, r.ByPaymentMethod.Sum(m => m.Orders));
    }

    [Fact(DisplayName = "R-06 FR15 Delivered orders count, Cancelled and Failed never count (EP on status)")]
    public void StatusPartitions()
    {
        var w = new TestWorld();
        var delivered = w.Place(w.Tourist, "APPLEPAY");
        w.ToOutForDelivery(delivered);
        w.Orders.ChangeStatus(delivered.Id, OrderStatus.Delivered, w.ShipperActor);
        var preparing = w.Place(w.Local, "VNPAY");
        w.Orders.ChangeStatus(preparing.Id, OrderStatus.Confirmed, w.Kitchen);
        w.Orders.ChangeStatus(preparing.Id, OrderStatus.Preparing, w.Kitchen);
        var rejected = w.Place(w.Local, "MOMO");
        w.Orders.ChangeStatus(rejected.Id, OrderStatus.Cancelled, w.Kitchen, "Out of ingredients");

        var r = w.Revenue.Build(Day17, Day17);
        Assert.Equal(2, r.OrderCount);
        Assert.Equal(delivered.Total + preparing.Total, r.TotalRevenue);
        Assert.DoesNotContain(r.ByPaymentMethod, m => m.Key == "MOMO");
        Assert.True(RevenueReportService.CountsAsRevenue(delivered));
        Assert.False(RevenueReportService.CountsAsRevenue(rejected));
    }

    [Fact(DisplayName = "R-07 FR15 a range with no orders returns zero and empty tables")]
    public void EmptyRange()
    {
        var w = new TestWorld();
        w.Place(w.Local, "COD");
        var r = w.Revenue.Build(new DateTime(2026, 10, 1), new DateTime(2026, 10, 31));
        Assert.Equal(0, r.OrderCount);
        Assert.Equal(0m, r.TotalRevenue);
        Assert.Empty(r.ByCategory);
        Assert.Empty(r.ByPaymentMethod);
    }

    [Fact(DisplayName = "R-08 FR15 dates given in the wrong order are swapped")]
    public void ReversedRange()
    {
        var w = new TestWorld();
        var o = w.Place(w.Local, "COD");
        var r = w.Revenue.Build(Day18, Day17);
        Assert.Equal(Day17, r.From);
        Assert.Equal(Day18, r.To);
        Assert.Equal(o.Total, r.TotalRevenue);
    }

    [Fact(DisplayName = "R-09 FR15 revenue share per row adds up to 100%")]
    public void SharePercent()
    {
        var w = new TestWorld();
        w.Place(w.Local, "MOMO");
        w.Place(w.Local, "COD");
        var r = w.Revenue.Build(Day17, Day17);
        Assert.Equal(100m, r.ByPaymentMethod.Sum(m => m.SharePct(r.TotalRevenue)));
        Assert.Equal(0m, new AmountRow("x", 0, 0).SharePct(0));
    }
}
