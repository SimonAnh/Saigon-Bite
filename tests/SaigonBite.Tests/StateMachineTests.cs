using SaigonBite.Core.Abstractions;
using SaigonBite.Core.Domain;
using SaigonBite.Core.Orders;

namespace SaigonBite.Tests;

/// <summary>
/// BR15 invalid-transition tests (report section 3.4.3). Each test calls the business layer
/// directly — no UI — and expects the transition to be rejected.
/// </summary>
public class StateMachineTests
{
    private readonly OrderStateMachine _sm = new();
    private static readonly DateTime Now = new(2026, 11, 17, 15, 0, 0);
    private const int CustomerId = 1, HubId = 10, ShipperId = 7;

    private static Order OrderIn(OrderStatus status, string payment = "MOMO", int? shipper = ShipperId) =>
        new() { Id = 1, CustomerId = CustomerId, HubId = HubId, Status = status, PaymentMethod = payment, ShipperId = shipper };

    private static Actor Customer => new(CustomerId, ActorRole.Customer);
    private static Actor Kitchen => new(50, ActorRole.KitchenStaff, HubId);
    private static Actor Shipper => new(ShipperId, ActorRole.Shipper);
    private static Actor Admin => new(60, ActorRole.Admin);

    [Fact(DisplayName = "S-01 Placed -> Delivered (skipping states) is rejected")]
    public void S01() => AssertRejected(OrderIn(OrderStatus.Placed), OrderStatus.Delivered, Shipper);

    [Fact(DisplayName = "S-02 Preparing -> Cancelled by Customer is rejected (BR16)")]
    public void S02() => AssertRejected(OrderIn(OrderStatus.Preparing), OrderStatus.Cancelled, Customer);

    [Fact(DisplayName = "S-03 Ready -> Preparing (going back) is rejected")]
    public void S03() => AssertRejected(OrderIn(OrderStatus.Ready), OrderStatus.Preparing, Kitchen);

    [Fact(DisplayName = "S-04 Delivered (terminal) -> Cancelled by Admin is rejected")]
    public void S04() => AssertRejected(OrderIn(OrderStatus.Delivered), OrderStatus.Cancelled, Admin);

    [Fact(DisplayName = "S-05 Placed -> Confirmed by a Shipper (wrong actor) is rejected")]
    public void S05() => AssertRejected(OrderIn(OrderStatus.Placed), OrderStatus.Confirmed, Shipper);

    [Fact(DisplayName = "S-06 Cancelled (terminal) -> Preparing is rejected")]
    public void S06() => AssertRejected(OrderIn(OrderStatus.Cancelled), OrderStatus.Preparing, Kitchen);

    [Fact(DisplayName = "S-07 Failed (terminal) -> Out for Delivery is rejected")]
    public void S07() => AssertRejected(OrderIn(OrderStatus.Failed), OrderStatus.OutForDelivery, Shipper);

    [Fact(DisplayName = "S-08 Placed -> Cancelled by Admin is rejected (Admin may cancel only Confirmed)")]
    public void S08() => AssertRejected(OrderIn(OrderStatus.Placed), OrderStatus.Cancelled, Admin);

    [Fact(DisplayName = "S-09 Kitchen Staff of another hub cannot confirm")]
    public void S09()
    {
        var other = new Actor(51, ActorRole.KitchenStaff, HubId + 1);
        Assert.Throws<InvalidTransitionException>(() => _sm.Apply(OrderIn(OrderStatus.Placed), OrderStatus.Confirmed, other, Now));
    }

    [Fact(DisplayName = "S-10 COD Out for Delivery -> Delivered without cash confirmed is rejected (BR14)")]
    public void S10()
    {
        var o = OrderIn(OrderStatus.OutForDelivery, "COD");
        Assert.Equal("BR14", Assert.Throws<BusinessRuleException>(() => _sm.Apply(o, OrderStatus.Delivered, Shipper, Now)).RuleId);
        Assert.Equal(OrderStatus.OutForDelivery, o.Status);
    }

    [Fact(DisplayName = "S-11 Kitchen rejection without a reason is rejected (BR16)")]
    public void S11() =>
        Assert.Equal("BR16", Assert.Throws<BusinessRuleException>(() => _sm.Apply(OrderIn(OrderStatus.Placed), OrderStatus.Cancelled, Kitchen, Now, "  ")).RuleId);

    [Fact(DisplayName = "S-12 Ready -> Out for Delivery without an assigned shipper is rejected")]
    public void S12() =>
        Assert.Throws<BusinessRuleException>(() => _sm.Apply(OrderIn(OrderStatus.Ready, shipper: null), OrderStatus.OutForDelivery, Shipper, Now));

    [Fact(DisplayName = "V-01 Full valid path Placed -> Delivered writes 5 history rows (NFR7)")]
    public void ValidPath()
    {
        var o = OrderIn(OrderStatus.Placed, "COD");
        _sm.Apply(o, OrderStatus.Confirmed, Kitchen, Now);
        _sm.Apply(o, OrderStatus.Preparing, Kitchen, Now);
        _sm.Apply(o, OrderStatus.Ready, Kitchen, Now);
        _sm.Apply(o, OrderStatus.OutForDelivery, Shipper, Now);
        o.CashCollected = true;
        _sm.Apply(o, OrderStatus.Delivered, Shipper, Now);
        Assert.Equal(OrderStatus.Delivered, o.Status);
        Assert.Equal(5, o.History.Count);
        Assert.All(o.History, h => Assert.Equal(Now, h.At));
    }

    [Fact(DisplayName = "V-02 Customer may cancel while Placed or Confirmed")]
    public void CustomerCancelAllowed()
    {
        foreach (var s in new[] { OrderStatus.Placed, OrderStatus.Confirmed })
        {
            var o = OrderIn(s);
            _sm.Apply(o, OrderStatus.Cancelled, Customer, Now);
            Assert.Equal(OrderStatus.Cancelled, o.Status);
        }
    }

    private void AssertRejected(Order order, OrderStatus to, Actor actor)
    {
        var before = order.Status;
        Assert.Throws<InvalidTransitionException>(() => _sm.Apply(order, to, actor, Now));
        Assert.Equal(before, order.Status);          // state unchanged
        Assert.Empty(order.History);                 // nothing logged
    }
}
