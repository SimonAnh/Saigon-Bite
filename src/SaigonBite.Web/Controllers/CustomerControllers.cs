using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaigonBite.Core.Abstractions;
using SaigonBite.Core.Domain;
using SaigonBite.Core.Hubs;
using SaigonBite.Core.Menu;
using SaigonBite.Core.Orders;
using SaigonBite.Web.Infrastructure;
using SaigonBite.Web.Models;

namespace SaigonBite.Web.Controllers;

/// <summary>Menu browsing for one hub (FR27, FR28).</summary>
public class MenuController : AppController
{
    private readonly HubService _hubs;
    private readonly MenuService _menu;
    private readonly CartStore _cart;
    public MenuController(HubService hubs, MenuService menu, CartStore cart) { _hubs = hubs; _menu = menu; _cart = cart; }

    public IActionResult Hub(int id)
    {
        try
        {
            var hub = _hubs.Get(id);
            if (hub.IsDeleted || !hub.IsActive) return NotFound();
            return View(new HubMenuViewModel { Hub = hub, Load = _hubs.GetLoad(hub), Items = _menu.GetOrderableItems(id) });
        }
        catch (NotFoundException) { return NotFound(); }
    }

    /// <summary>Adds an item; a cart belongs to one hub (FR1), so switching hub starts a new cart.</summary>
    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = Roles.Customers)]
    public IActionResult Add(int hubId, int menuItemId, int quantity = 1)
    {
        var cart = _cart.Get();
        if (cart.HubId != hubId) { cart = new CartStore.Cart { HubId = hubId }; }
        cart.Lines[menuItemId] = Math.Clamp(cart.Lines.GetValueOrDefault(menuItemId) + quantity, 1, OrderRules.MaxQuantity);
        _cart.Save(cart);
        Success("Added to cart.");
        return RedirectToAction(nameof(Hub), new { id = hubId });
    }
}

/// <summary>UC1.1 Place Order: cart -> price review -> payment.</summary>
[Authorize(Roles = Roles.Customers)]
public class CartController : AppController
{
    private readonly CartStore _cart;
    private readonly OrderService _orders;
    private readonly HubService _hubs;
    private readonly IMenuRepository _menu;
    public CartController(CartStore cart, OrderService orders, HubService hubs, IMenuRepository menu) { _cart = cart; _orders = orders; _hubs = hubs; _menu = menu; }

    public IActionResult Index()
    {
        var cart = _cart.Get();
        var vm = new CartViewModel();
        if (cart.HubId is int hubId && cart.Lines.Count > 0)
        {
            vm.Hub = _hubs.Get(hubId);
            var items = _menu.GetItems(cart.Lines.Keys);
            vm.Lines = items.Select(i => new QuotedLine(i.Id, i.Name, i.Brand?.Name ?? "", i.Category, i.Price, cart.Lines[i.Id])).ToList();
        }
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Update(int menuItemId, int quantity)
    {
        var cart = _cart.Get();
        if (quantity <= 0) cart.Lines.Remove(menuItemId); else cart.Lines[menuItemId] = quantity;
        _cart.Save(cart);
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Step 1: review the price breakdown and the allowed payment methods.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Review(CheckoutForm form)
    {
        var cart = _cart.Get();
        if (cart.HubId is null || cart.Lines.Count == 0) { Error("Your cart is empty."); return RedirectToAction(nameof(Index)); }
        if (!ModelState.IsValid) { Error("Please enter the delivery address and distance."); return RedirectToAction(nameof(Index)); }
        try
        {
            var quote = _orders.Quote(CurrentUserId, new QuoteRequest(cart.HubId.Value, _cart.ToLines(cart), form.DistanceKm, form.VoucherCode));
            return View("Checkout", new CheckoutViewModel { Quote = quote, Form = form });
        }
        catch (BusinessRuleException ex) { Error(Describe(ex)); return RedirectToAction(nameof(Index)); }
    }

    /// <summary>Step 2: place the order with the chosen payment Strategy.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Place(CheckoutForm form)
    {
        var cart = _cart.Get();
        if (cart.HubId is null || cart.Lines.Count == 0) { Error("Your cart is empty."); return RedirectToAction(nameof(Index)); }
        try
        {
            var order = _orders.PlaceOrder(CurrentUserId, new PlaceOrderRequest(cart.HubId.Value, _cart.ToLines(cart), form.DistanceKm,
                                                                                 form.VoucherCode, form.Address, form.PaymentCode ?? ""));
            _cart.Clear();
            Success($"Order #{order.Id} placed. Total {Format.Vnd(order.Total)}.");
            return RedirectToAction("Details", "Orders", new { id = order.Id });
        }
        catch (BusinessRuleException ex) { Error(Describe(ex)); return RedirectToAction(nameof(Index)); }
    }
}

/// <summary>UC1.2–UC1.4: track, edit (Placed only) and cancel (Placed/Confirmed).</summary>
[Authorize(Roles = Roles.Customers)]
public class OrdersController : AppController
{
    private readonly OrderService _orders;
    private readonly MenuService _menu;
    private readonly HubService _hubs;
    public OrdersController(OrderService orders, MenuService menu, HubService hubs) { _orders = orders; _menu = menu; _hubs = hubs; }

    public IActionResult Index()
    {
        ViewBag.HubNames = _hubs.ListWithLoad(includeDeleted: true).ToDictionary(x => x.Hub.Id, x => x.Hub.Name);
        return View(_orders.ListForCustomer(CurrentUserId));
    }

    public IActionResult Details(int id)
    {
        try
        {
            var order = _orders.GetForCustomer(id, CurrentUserId);
            ViewBag.HubName = _hubs.Get(order.HubId).Name;
            ViewBag.CanCancel = _orders.NextStates(order, ActorRole.Customer).Contains(OrderStatus.Cancelled);
            return View(order);
        }
        catch (ForbiddenException) { return Forbid(); }
        catch (NotFoundException) { return NotFound(); }
    }

    [HttpGet]
    public IActionResult Edit(int id)
    {
        try
        {
            var order = _orders.GetForCustomer(id, CurrentUserId);
            if (order.Status != OrderStatus.Placed) { Error("[FR9] Items can only be edited while the order is Placed."); return RedirectToAction(nameof(Details), new { id }); }
            return View(new EditOrderViewModel { Order = order, Available = _menu.GetOrderableItems(order.HubId) });
        }
        catch (ForbiddenException) { return Forbid(); }
        catch (NotFoundException) { return NotFound(); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Edit(int id, Dictionary<int, int> qty)
    {
        var lines = qty.Where(kv => kv.Value > 0).Select(kv => new CartLine(kv.Key, kv.Value)).ToList();
        EditResult? result = null;
        if (Try(() => result = _orders.EditItems(id, CurrentUserId, lines), "Order updated."))
        {
            if (result?.Message is not null) TempData["Warning"] = result.Message;
            return RedirectToAction(nameof(Details), new { id });
        }
        return RedirectToAction(nameof(Edit), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Cancel(int id)
    {
        Try(() => _orders.Cancel(id, User.ToActor(), "Cancelled by customer"), "Order cancelled. Online payments are refunded in full.");
        return RedirectToAction(nameof(Details), new { id });
    }
}
