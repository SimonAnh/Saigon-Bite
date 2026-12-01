using SaigonBite.Core.Abstractions;
using SaigonBite.Core.Domain;
using SaigonBite.Core.Orders;
using SaigonBite.Tests.Fakes;

namespace SaigonBite.Tests;

/// <summary>UC1 integration tests through OrderService (business layer + in-memory data layer).</summary>
public class OrderServiceTests
{
    [Fact(DisplayName = "O-01 FR5 place the spec example: Total 205,000, stored as Placed with snapshot")]
    public void PlaceWorkedExample()
    {
        var w = new TestWorld();
        w.SetActiveOrders(w.Hub1.Id, 2);                          // 2 / 10 = 20% load
        var o = w.Place(w.Local, "COD");
        Assert.Equal(205_000m, o.Total);
        Assert.Equal(OrderStatus.Placed, o.Status);
        Assert.Equal(20m, o.SnapHubLoadPct);
        Assert.Equal(TestWorld.QuietAfternoon, o.PlacedAt);
        Assert.Single(o.History);
        Assert.Equal(PaymentStatus.Pending, o.Payments.Single().Status);
    }

    [Fact(DisplayName = "O-02 BR8 hub at 90% load rejects a new order")]
    public void HubProtection()
    {
        var w = new TestWorld();
        w.SetActiveOrders(w.Hub1.Id, 9);
        Assert.Equal("BR8", Assert.Throws<BusinessRuleException>(() => w.Place(w.Local, "MOMO")).RuleId);
    }

    [Fact(DisplayName = "O-03 BR17 edit is repriced with the snapshot, not current rain/time/load")]
    public void EditUsesSnapshot()
    {
        var w = new TestWorld();
        var o = w.Place(w.Local, "COD");                          // 0% load -> Q applies, no rain
        w.Store.Settings.HeavyRain = true;                        // conditions change after placement
        w.SetActiveOrders(w.Hub1.Id, 5);
        w.Clock.Now = new DateTime(2026, 11, 17, 12, 0, 0);       // rush hour now
        var r = w.Orders.EditItems(o.Id, w.Local.Id, new[] { new CartLine(w.PhoBo.Id, 6) });
        Assert.Equal(0m, r.Order.RainSurcharge);
        Assert.Equal(0m, r.Order.RushSurcharge);
        Assert.Equal(30_000m, r.Order.QuietDiscount);             // 10% of 300,000 from the 0% snapshot
    }

    [Fact(DisplayName = "O-04 FR9 editing a Confirmed order is rejected")]
    public void EditAfterConfirmRejected()
    {
        var w = new TestWorld();
        var o = w.Place(w.Local, "COD");
        w.Orders.ChangeStatus(o.Id, OrderStatus.Confirmed, w.Kitchen);
        Assert.Equal("FR9", Assert.Throws<BusinessRuleException>(() =>
            w.Orders.EditItems(o.Id, w.Local.Id, new[] { new CartLine(w.PhoBo.Id, 2) })).RuleId);
    }

    [Fact(DisplayName = "O-05 FR13/BR16 cancelling an online-paid order refunds it in full")]
    public void CancelRefundsFull()
    {
        var w = new TestWorld();
        var o = w.Place(w.Local, "MOMO");
        w.Orders.Cancel(o.Id, w.CustomerActor(w.Local));
        Assert.Equal(OrderStatus.Cancelled, o.Status);
        Assert.Equal(0m, o.NetPaid);
        Assert.Contains(o.Payments, p => p.Kind == PaymentKind.Refund && p.Amount == o.Total);
    }

    [Fact(DisplayName = "O-06 FR14 cancelling while Preparing is rejected by the business layer")]
    public void CancelPreparingRejected()
    {
        var w = new TestWorld();
        var o = w.Place(w.Local, "MOMO");
        w.Orders.ChangeStatus(o.Id, OrderStatus.Confirmed, w.Kitchen);
        w.Orders.ChangeStatus(o.Id, OrderStatus.Preparing, w.Kitchen);
        Assert.Throws<InvalidTransitionException>(() => w.Orders.Cancel(o.Id, w.CustomerActor(w.Local)));
        Assert.Equal(o.Total, o.NetPaid);                         // no refund
    }

    [Fact(DisplayName = "O-07 A-01 failed delivery refunds the food total and keeps the delivery fees")]
    public void FailedDeliveryRefundsFood()
    {
        var w = new TestWorld();
        var o = w.Place(w.Tourist, "PAYPAL");
        w.ToOutForDelivery(o);
        w.Orders.ChangeStatus(o.Id, OrderStatus.Failed, w.ShipperActor, "Customer unreachable");
        Assert.Equal(OrderStatus.Failed, o.Status);
        Assert.Equal(o.Total - o.FoodTotal, o.NetPaid);
    }

    [Fact(DisplayName = "O-08 A-05 voucher removed when an edit drops S below its minimum")]
    public void VoucherRemovedOnEdit()
    {
        var w = new TestWorld();
        w.Store.Add(new Voucher { Code = "SAVE10", Type = VoucherType.Percent, Value = 10, MaxDiscount = 30_000, MinSubtotal = 100_000,
                                  ValidFrom = new DateTime(2026, 11, 1), ValidTo = new DateTime(2026, 11, 30), IsActive = true });
        var o = w.Place(w.Local, "COD", voucher: "SAVE10");
        Assert.Equal("SAVE10", o.VoucherCode);
        var r = w.Orders.EditItems(o.Id, w.Local.Id, new[] { new CartLine(w.PhoBo.Id, 1) });   // S = 50,000
        Assert.Null(r.Order.VoucherCode);
        Assert.Equal(0m, r.Order.VoucherDiscount);
        Assert.NotNull(r.Message);
    }

    [Fact(DisplayName = "O-09 BR14 COD rejected when the total is above 1,000,000")]
    public void CodAboveLimit()
    {
        var w = new TestWorld();
        w.SetActiveOrders(w.Hub1.Id, 5);                           // no quiet discount
        // 11 x Pho ga = 1,100,000 -> free delivery -> total 1,100,000
        Assert.Equal("BR14", Assert.Throws<BusinessRuleException>(() =>
            w.Place(w.Local, "COD", lines: new CartLine(w.PhoGa.Id, 11))).RuleId);
    }

    [Fact(DisplayName = "O-10 FR27 an Unavailable item cannot be ordered")]
    public void UnavailableItem()
    {
        var w = new TestWorld();
        w.Menu.SetAvailability(w.PhoGa.Id, false);
        Assert.Equal("BR12", Assert.Throws<BusinessRuleException>(() =>
            w.Place(w.Local, "COD", lines: new CartLine(w.PhoGa.Id, 1))).RuleId);
    }

    [Fact(DisplayName = "O-11 FR28 an item from a brand the hub does not operate is rejected (A-14)")]
    public void WrongBrand()
    {
        var w = new TestWorld();
        Assert.Equal("BR12", Assert.Throws<BusinessRuleException>(() =>
            w.Place(w.Local, "COD", lines: new CartLine(w.Salad.Id, 1))).RuleId);
    }

    [Fact(DisplayName = "O-12 BR13 a Tourist cannot pay with MoMo")]
    public void TouristMoMoRejected()
    {
        var w = new TestWorld();
        Assert.Equal("BR13", Assert.Throws<BusinessRuleException>(() => w.Place(w.Tourist, "MOMO")).RuleId);
    }

    [Fact(DisplayName = "O-13 NFR4 a customer cannot read another customer's order")]
    public void OtherCustomersOrder()
    {
        var w = new TestWorld();
        var o = w.Place(w.Local, "COD");
        Assert.Throws<ForbiddenException>(() => w.Orders.GetForCustomer(o.Id, w.Tourist.Id));
    }

    [Fact(DisplayName = "O-14 BR14 COD order becomes Delivered only after cash is confirmed")]
    public void CodDelivery()
    {
        var w = new TestWorld();
        var o = w.Place(w.Local, "COD");
        w.ToOutForDelivery(o);
        Assert.Throws<BusinessRuleException>(() => w.Orders.ChangeStatus(o.Id, OrderStatus.Delivered, w.ShipperActor));
        w.Orders.ConfirmCashCollected(o.Id, w.Shipper.Id);
        w.Orders.ChangeStatus(o.Id, OrderStatus.Delivered, w.ShipperActor);
        Assert.Equal(PaymentStatus.Paid, o.Payments.Single().Status);
    }

    [Fact(DisplayName = "O-15 A-04 editing an online order charges the difference")]
    public void OnlineEditChargesDifference()
    {
        var w = new TestWorld();
        var o = w.Place(w.Local, "VNPAY");
        var before = o.Total;
        w.Orders.EditItems(o.Id, w.Local.Id, new[] { new CartLine(w.PhoBo.Id, 4), new CartLine(w.PhoGa.Id, 1) });
        Assert.True(o.Total > before);
        Assert.Equal(o.Total, o.NetPaid);
        Assert.Equal(2, o.Payments.Count(p => p.Kind == PaymentKind.Charge));
    }

    [Fact(DisplayName = "O-16 A-07 a shipper can only be assigned to a Ready order")]
    public void AssignShipperOnlyWhenReady()
    {
        var w = new TestWorld();
        var o = w.Place(w.Local, "COD");
        Assert.Equal("A-07", Assert.Throws<BusinessRuleException>(() => w.Orders.AssignShipper(o.Id, w.Shipper.Id)).RuleId);
    }
}
