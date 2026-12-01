using SaigonBite.Core.Abstractions;
using SaigonBite.Core.Domain;
using SaigonBite.Core.Hubs;
using SaigonBite.Core.Menu;
using SaigonBite.Core.Payments;
using SaigonBite.Core.Pricing;

namespace SaigonBite.Core.Orders;

public sealed record QuoteRequest(int HubId, IReadOnlyList<CartLine> Lines, decimal DistanceKm, string? VoucherCode);

public sealed record PlaceOrderRequest(int HubId, IReadOnlyList<CartLine> Lines, decimal DistanceKm, string? VoucherCode,
                                       string DeliveryAddress, string PaymentCode);

public sealed record QuotedLine(int MenuItemId, string Name, string BrandName, string Category, decimal UnitPrice, int Quantity)
{
    public decimal LineTotal => UnitPrice * Quantity;
}

/// <summary>Checkout preview: price breakdown, snapshot and the payment methods allowed (BR13, BR14).</summary>
public sealed record Quote(
    Hub Hub, IReadOnlyList<QuotedLine> Lines, PriceBreakdown Price, DateTime SnapshotTime, decimal HubLoadPct,
    bool RainFlag, Voucher? Voucher, string? VoucherMessage, IReadOnlyList<IPaymentStrategy> PaymentMethods);

public sealed record EditResult(Order Order, string? Message);

/// <summary>
/// UC1 – Place and Manage Orders (FR1–FR15). Owner: Trần Hoàng Anh.
/// Coordinates the pricing engine, payment strategies and state machine; holds no UI logic.
/// </summary>
public sealed class OrderService
{
    private readonly IOrderRepository _orders;
    private readonly IHubRepository _hubs;
    private readonly IMenuRepository _menu;
    private readonly IVoucherRepository _vouchers;
    private readonly ISettingsRepository _settings;
    private readonly IUserRepository _users;
    private readonly IUnitOfWork _uow;
    private readonly IPricingEngine _pricing;
    private readonly PaymentStrategyRegistry _payments;
    private readonly OrderStateMachine _stateMachine;
    private readonly HubService _hubService;
    private readonly MenuService _menuService;
    private readonly IClock _clock;

    public OrderService(IOrderRepository orders, IHubRepository hubs, IMenuRepository menu, IVoucherRepository vouchers,
        ISettingsRepository settings, IUserRepository users, IUnitOfWork uow, IPricingEngine pricing,
        PaymentStrategyRegistry payments, OrderStateMachine stateMachine, HubService hubService, MenuService menuService, IClock clock)
    {
        _orders = orders; _hubs = hubs; _menu = menu; _vouchers = vouchers; _settings = settings; _users = users;
        _uow = uow; _pricing = pricing; _payments = payments; _stateMachine = stateMachine;
        _hubService = hubService; _menuService = menuService; _clock = clock;
    }

    // =====================================================================
    // CREATE – UC1.1 Place Order
    // =====================================================================

    /// <summary>
    /// Builds the checkout preview. Order of checks follows the sequence diagram:
    /// lines (BR12) -> hub protection (BR8) -> snapshot (BR17) -> price (BR1–BR11) -> methods (BR13, BR14).
    /// </summary>
    public Quote Quote(int customerId, QuoteRequest request)
    {
        var customer = GetCustomer(customerId);
        OrderRules.ValidateLineLimits(request.Lines);                               // BR12 limits

        var hub = _hubs.GetById(request.HubId);
        if (hub is null || hub.IsDeleted || !hub.IsActive)
            throw new BusinessRuleException("FR1", "Please choose an active hub.");

        var ids = request.Lines.Select(l => l.MenuItemId).ToList();
        var items = _menu.GetItems(ids);
        _menuService.EnsureOrderable(hub, ids, items);                             // FR1, FR27, FR28, BR12

        var load = _hubService.GetLoad(hub);                                       // FR35
        if (load.IsProtected)
            throw new BusinessRuleException("BR8", $"{hub.Name} is at {load.Percent:0.#}% load. Please choose another hub.");

        var now = _clock.Now;                                                      // BR17 snapshot
        var rain = _settings.Get().HeavyRain;

        Voucher? voucher = null;
        string? voucherMessage = null;
        if (!string.IsNullOrWhiteSpace(request.VoucherCode))
        {
            voucher = _vouchers.GetByCode(request.VoucherCode.Trim());
            if (voucher is null) voucherMessage = $"Voucher '{request.VoucherCode.Trim()}' was not found.";
        }

        var lines = request.Lines.Select(l =>
        {
            var item = items.First(i => i.Id == l.MenuItemId);
            return new QuotedLine(item.Id, item.Name, item.Brand?.Name ?? "", item.Category, item.Price, l.Quantity);
        }).ToList();

        var price = _pricing.Calculate(new PricingInput(
            lines.Select(l => new PriceLine(l.UnitPrice, l.Quantity)).ToList(),
            request.DistanceKm, now, load.Percent, rain, voucher is null ? null : VoucherInfo.From(voucher)));

        if (voucher is not null && !price.VoucherApplied) { voucherMessage = price.VoucherMessage; voucher = null; }

        var methods = _payments.Available(CustomerTypeOf(customer), price.Total);
        return new Quote(hub, lines, price, now, load.Percent, rain, voucher, voucherMessage, methods);
    }

    /// <summary>FR1–FR11: places the order, charges online methods immediately (A-03) and stores it as Placed.</summary>
    public Order PlaceOrder(int customerId, PlaceOrderRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.DeliveryAddress))
            throw new BusinessRuleException("FR1", "Delivery address is required.");

        var customer = GetCustomer(customerId);
        var type = CustomerTypeOf(customer);
        var quote = Quote(customerId, new QuoteRequest(request.HubId, request.Lines, request.DistanceKm, request.VoucherCode));
        var strategy = _payments.Resolve(request.PaymentCode, type, quote.Price.Total);   // BR13, BR14

        var order = new Order
        {
            CustomerId = customer.Id,
            CustomerType = type,
            HubId = quote.Hub.Id,
            DeliveryAddress = request.DeliveryAddress.Trim(),
            DistanceKm = request.DistanceKm,
            Status = OrderStatus.Placed,
            PlacedAt = quote.SnapshotTime,
            SnapHubLoadPct = quote.HubLoadPct,
            SnapRainFlag = quote.RainFlag,
            VoucherId = quote.Voucher?.Id,
            VoucherCode = quote.Voucher?.Code,
            PaymentMethod = strategy.Code,
            Lines = quote.Lines.Select(l => new OrderLine
            {
                MenuItemId = l.MenuItemId, ItemName = l.Name, BrandName = l.BrandName,
                Category = l.Category, UnitPrice = l.UnitPrice, Quantity = l.Quantity
            }).ToList()
        };
        ApplyPrice(order, quote.Price);

        var result = strategy.Pay(new PaymentRequest(0, order.Total));
        if (!result.Success)
            throw new BusinessRuleException("PAYMENT", $"Payment failed: {result.Message} The order was not placed (UC1.1 A7).");

        order.Payments.Add(new Payment
        {
            Method = strategy.Code, Kind = PaymentKind.Charge, Amount = order.Total,
            Status = result.Status, Reference = result.Reference, CreatedAt = quote.SnapshotTime
        });
        order.History.Add(new OrderStatusHistory
        {
            FromStatus = null, ToStatus = OrderStatus.Placed, ActorUserId = customer.Id,
            ActorRole = ActorRole.Customer, At = quote.SnapshotTime, Reason = "Order placed"
        });

        _orders.Add(order);
        _uow.SaveChanges();
        return order;
    }

    // =====================================================================
    // READ – UC1.2 Track Order
    // =====================================================================

    /// <summary>FR12: a customer can only read their own order (NFR4).</summary>
    public Order GetForCustomer(int orderId, int customerId)
    {
        var order = Get(orderId);
        if (order.CustomerId != customerId) throw new ForbiddenException("This order belongs to another customer.");
        return order;
    }

    public List<Order> ListForCustomer(int customerId) =>
        _orders.ListByCustomer(customerId).OrderByDescending(o => o.PlacedAt).ToList();

    public List<Order> ListForHub(int hubId) =>
        _orders.ListByHub(hubId).OrderBy(o => o.IsTerminal).ThenByDescending(o => o.PlacedAt).ToList();

    public List<Order> ListForShipper(int shipperId) =>
        _orders.ListByShipper(shipperId).OrderBy(o => o.IsTerminal).ThenByDescending(o => o.PlacedAt).ToList();

    public List<Order> ListAll() => _orders.ListAll().OrderByDescending(o => o.PlacedAt).ToList();

    public Order Get(int orderId) => _orders.GetById(orderId) ?? throw new NotFoundException($"Order {orderId} not found.");

    // =====================================================================
    // UPDATE – UC1.3 Edit Order (only while Placed)
    // =====================================================================

    /// <summary>
    /// FR9: edit items only while Placed; reprice with the stored snapshot (BR17), not current conditions.
    /// Voucher dropped if no longer valid (A-05); online difference charged or refunded (A-04).
    /// </summary>
    public EditResult EditItems(int orderId, int customerId, IReadOnlyList<CartLine> newLines)
    {
        var order = GetForCustomer(orderId, customerId);
        if (order.Status != OrderStatus.Placed)
            throw new BusinessRuleException("FR9", $"Items can only be edited while the order is Placed (current: {order.Status}).");

        OrderRules.ValidateLineLimits(newLines);
        var hub = _hubs.GetById(order.HubId) ?? throw new NotFoundException("Hub not found.");
        var ids = newLines.Select(l => l.MenuItemId).ToList();
        var items = _menu.GetItems(ids);

        // Items already on the order keep their copied price (BR17); new items must be orderable now.
        var existing = order.Lines.ToDictionary(l => l.MenuItemId);
        var newIds = ids.Where(id => !existing.ContainsKey(id)).ToList();
        _menuService.EnsureOrderable(hub, newIds, items);

        var lines = newLines.Select(l =>
        {
            if (existing.TryGetValue(l.MenuItemId, out var old))
                return new OrderLine { MenuItemId = old.MenuItemId, ItemName = old.ItemName, BrandName = old.BrandName, Category = old.Category, UnitPrice = old.UnitPrice, Quantity = l.Quantity };
            var item = items.First(i => i.Id == l.MenuItemId);
            return new OrderLine { MenuItemId = item.Id, ItemName = item.Name, BrandName = item.Brand?.Name ?? "", Category = item.Category, UnitPrice = item.Price, Quantity = l.Quantity };
        }).ToList();

        Voucher? voucher = order.VoucherId is int vid ? _vouchers.GetById(vid) : null;
        var price = _pricing.Calculate(new PricingInput(
            lines.Select(l => new PriceLine(l.UnitPrice, l.Quantity)).ToList(),
            order.DistanceKm, order.PlacedAt, order.SnapHubLoadPct, order.SnapRainFlag,       // snapshot, BR17
            voucher is null ? null : VoucherInfo.From(voucher)));

        string? message = null;
        if (voucher is not null && !price.VoucherApplied)
        {
            message = $"Voucher {voucher.Code} was removed: {price.VoucherMessage} (A-05)";
            order.VoucherId = null; order.VoucherCode = null;
        }

        var strategy = _payments.Get(order.PaymentMethod);
        if (!strategy.AcceptsAmount(price.Total))
            throw new BusinessRuleException("BR14", $"The new total {price.Total:N0} VND exceeds the {strategy.DisplayName} limit; please cancel and re-order with an online method.");

        if (strategy.IsOnline)
        {
            var diff = price.Total - order.NetPaid;                                   // A-04
            if (diff > 0)
            {
                var r = strategy.Pay(new PaymentRequest(order.Id, diff));
                if (!r.Success) throw new BusinessRuleException("PAYMENT", $"Extra charge failed: {r.Message}");
                order.Payments.Add(new Payment { OrderId = order.Id, Method = strategy.Code, Kind = PaymentKind.Charge, Amount = diff, Status = r.Status, Reference = r.Reference, CreatedAt = _clock.Now });
            }
            else if (diff < 0)
            {
                var r = strategy.Refund(new PaymentRequest(order.Id, -diff));
                order.Payments.Add(new Payment { OrderId = order.Id, Method = strategy.Code, Kind = PaymentKind.Refund, Amount = -diff, Status = r.Status, Reference = r.Reference, CreatedAt = _clock.Now });
            }
        }
        else
        {
            foreach (var p in order.Payments.Where(p => p.Kind == PaymentKind.Charge)) p.Amount = price.Total;
        }

        order.Lines.Clear();
        order.Lines.AddRange(lines);
        ApplyPrice(order, price);
        order.History.Add(new OrderStatusHistory
        {
            OrderId = order.Id, FromStatus = OrderStatus.Placed, ToStatus = OrderStatus.Placed,
            ActorUserId = customerId, ActorRole = ActorRole.Customer, At = _clock.Now, Reason = "Items edited"
        });
        _uow.SaveChanges();
        return new EditResult(order, message);
    }

    // =====================================================================
    // DELETE – UC1.4 Cancel Order + lifecycle transitions
    // =====================================================================

    /// <summary>FR13: customer cancels while Placed or Confirmed; online payments refunded in full (BR16).</summary>
    public Order Cancel(int orderId, Actor actor, string? reason = null) =>
        ChangeStatus(orderId, OrderStatus.Cancelled, actor, reason);

    /// <summary>
    /// FR14: every status change goes through the state machine (business layer). Follow-up money
    /// actions: Cancelled = full refund (BR16, A-02); Failed = refund food total F, keep D+R+R2 (A-01);
    /// Delivered by COD = cash recorded as paid (BR14).
    /// </summary>
    public Order ChangeStatus(int orderId, OrderStatus to, Actor actor, string? reason = null)
    {
        var order = Get(orderId);
        var now = _clock.Now;
        _stateMachine.Apply(order, to, actor, now, reason);

        var strategy = _payments.Get(order.PaymentMethod);
        switch (to)
        {
            case OrderStatus.Cancelled:
                if (strategy.IsOnline && order.NetPaid > 0) Refund(order, strategy, order.NetPaid, now);
                else MarkCash(order, PaymentStatus.NotCollected);
                break;
            case OrderStatus.Failed:
                if (strategy.IsOnline && order.NetPaid > 0) Refund(order, strategy, Math.Min(order.FoodTotal, order.NetPaid), now);
                else MarkCash(order, PaymentStatus.NotCollected);
                break;
            case OrderStatus.Delivered:
                if (!strategy.IsOnline) MarkCash(order, PaymentStatus.Paid);
                break;
        }
        _uow.SaveChanges();
        return order;
    }

    /// <summary>A-07 assumption: the Admin assigns an active shipper once the order is Ready.</summary>
    public Order AssignShipper(int orderId, int shipperId)
    {
        var order = Get(orderId);
        if (order.Status != OrderStatus.Ready)
            throw new BusinessRuleException("A-07", "A shipper can only be assigned when the order is Ready.");
        var shipper = _users.GetById(shipperId);
        if (shipper is null || shipper.Role != UserRole.Shipper || !shipper.IsActive)
            throw new BusinessRuleException("A-07", "Please choose an active shipper.");
        order.ShipperId = shipperId;
        _uow.SaveChanges();
        return order;
    }

    /// <summary>BR14: the assigned shipper confirms the cash was collected (COD only).</summary>
    public Order ConfirmCashCollected(int orderId, int shipperId)
    {
        var order = Get(orderId);
        if (!order.IsCashOnDelivery) throw new BusinessRuleException("BR14", "This order was paid online.");
        if (order.ShipperId != shipperId) throw new ForbiddenException("Only the assigned shipper can confirm cash.");
        if (order.Status != OrderStatus.OutForDelivery)
            throw new BusinessRuleException("BR14", "Cash can only be confirmed while the order is Out for Delivery.");
        order.CashCollected = true;
        _uow.SaveChanges();
        return order;
    }

    public IEnumerable<OrderStatus> NextStates(Order order, ActorRole role) => _stateMachine.NextStates(order.Status, role);

    // ---------------------------------------------------------------------

    private void Refund(Order order, IPaymentStrategy strategy, decimal amount, DateTime now)
    {
        if (amount <= 0) return;
        var r = strategy.Refund(new PaymentRequest(order.Id, amount));
        order.Payments.Add(new Payment { OrderId = order.Id, Method = strategy.Code, Kind = PaymentKind.Refund, Amount = amount, Status = r.Status, Reference = r.Reference, CreatedAt = now });
        var fullyRefunded = order.NetPaid <= 0;
        foreach (var p in order.Payments.Where(p => p.Kind == PaymentKind.Charge && p.Status == PaymentStatus.Paid))
            p.Status = fullyRefunded ? PaymentStatus.Refunded : PaymentStatus.PartiallyRefunded;
    }

    private static void MarkCash(Order order, PaymentStatus status)
    {
        foreach (var p in order.Payments.Where(p => p.Kind == PaymentKind.Charge && p.Status == PaymentStatus.Pending))
            p.Status = status;
    }

    private static void ApplyPrice(Order order, PriceBreakdown p)
    {
        order.Subtotal = p.Subtotal; order.QuietDiscount = p.QuietDiscount; order.VoucherDiscount = p.VoucherDiscount;
        order.FoodTotal = p.FoodTotal; order.DeliveryFee = p.DeliveryFee; order.RushSurcharge = p.RushSurcharge;
        order.RainSurcharge = p.RainSurcharge; order.RawTotal = p.RawTotal; order.Total = p.Total;
    }

    private User GetCustomer(int customerId)
    {
        var user = _users.GetById(customerId) ?? throw new NotFoundException("Customer not found.");
        if (!user.IsCustomer || !user.IsActive) throw new ForbiddenException("Only active customers can place orders.");
        return user;
    }

    private static CustomerType CustomerTypeOf(User user) =>
        user.CustomerTypeOrNull ?? throw new ForbiddenException("Only customers can pay for orders.");
}
