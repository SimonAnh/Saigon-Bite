using SaigonBite.Core.Abstractions;
using SaigonBite.Core.Domain;

namespace SaigonBite.Core.Orders;

/// <summary>Who is acting. HubId is set for Kitchen Staff (they belong to one hub).</summary>
public sealed record Actor(int? UserId, ActorRole Role, int? HubId = null)
{
    public static Actor System => new(null, ActorRole.System);
}

/// <summary>
/// Order lifecycle of section C, enforced in the business layer (BR15). The transition table is the
/// single source of truth: anything not listed is rejected, whatever the UI shows.
/// </summary>
public sealed class OrderStateMachine
{
    private sealed record Rule(OrderStatus From, OrderStatus To, ActorRole[] Actors);

    private static readonly Rule[] Rules =
    {
        new(OrderStatus.Placed,         OrderStatus.Confirmed,      new[] { ActorRole.KitchenStaff }),
        new(OrderStatus.Placed,         OrderStatus.Cancelled,      new[] { ActorRole.Customer, ActorRole.KitchenStaff }),
        new(OrderStatus.Confirmed,      OrderStatus.Preparing,      new[] { ActorRole.KitchenStaff }),
        new(OrderStatus.Confirmed,      OrderStatus.Cancelled,      new[] { ActorRole.Customer, ActorRole.Admin }),
        new(OrderStatus.Preparing,      OrderStatus.Ready,          new[] { ActorRole.KitchenStaff }),
        new(OrderStatus.Ready,          OrderStatus.OutForDelivery, new[] { ActorRole.Shipper }),
        new(OrderStatus.OutForDelivery, OrderStatus.Delivered,      new[] { ActorRole.Shipper }),
        new(OrderStatus.OutForDelivery, OrderStatus.Failed,         new[] { ActorRole.Shipper }),
    };

    /// <summary>True if section C lists this transition for this actor (guards not checked).</summary>
    public bool IsListed(OrderStatus from, OrderStatus to, ActorRole actor) =>
        Rules.Any(r => r.From == from && r.To == to && r.Actors.Contains(actor));

    /// <summary>States the actor may move the order to from its current state (used by the UI only).</summary>
    public IEnumerable<OrderStatus> NextStates(OrderStatus from, ActorRole actor) =>
        Rules.Where(r => r.From == from && r.Actors.Contains(actor)).Select(r => r.To);

    /// <summary>
    /// Checks the transition and its guard, changes the status and writes the audit row (NFR7).
    /// Throws InvalidTransitionException (BR15) or BusinessRuleException for a failed guard.
    /// </summary>
    public void Apply(Order order, OrderStatus to, Actor actor, DateTime now, string? reason = null)
    {
        var from = order.Status;
        if (!IsListed(from, to, actor.Role))
            throw new InvalidTransitionException($"Transition {from} -> {to} by {actor.Role} is not allowed.");

        // ---- Guards from section C ----
        if (actor.Role == ActorRole.KitchenStaff && actor.HubId != order.HubId)
            throw new InvalidTransitionException("Kitchen Staff can only act on orders of their own hub.");
        if (actor.Role == ActorRole.Customer && actor.UserId != order.CustomerId)
            throw new ForbiddenException("Customers can only act on their own orders.");
        if (from == OrderStatus.Placed && to == OrderStatus.Cancelled && actor.Role == ActorRole.KitchenStaff && string.IsNullOrWhiteSpace(reason))
            throw new BusinessRuleException("BR16", "Kitchen Staff must give a reason when rejecting an order.");
        if (to == OrderStatus.OutForDelivery && order.ShipperId is null)
            throw new BusinessRuleException("BR15", "A shipper must be assigned before pick-up.");
        if (actor.Role == ActorRole.Shipper && order.ShipperId != actor.UserId)
            throw new ForbiddenException("Only the assigned shipper can update this delivery.");
        if (to == OrderStatus.Delivered && order.IsCashOnDelivery && !order.CashCollected)
            throw new BusinessRuleException("BR14", "Cash on Delivery: the shipper must confirm cash collected first.");

        order.Status = to;
        if (to == OrderStatus.Cancelled && reason is not null) order.CancelReason = reason;
        order.History.Add(new OrderStatusHistory
        {
            OrderId = order.Id, FromStatus = from, ToStatus = to,
            ActorUserId = actor.UserId, ActorRole = actor.Role, At = now, Reason = reason
        });
    }
}
