using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaigonBite.Core.Domain;
using SaigonBite.Core.Hubs;
using SaigonBite.Core.Orders;
using SaigonBite.Web.Infrastructure;
using SaigonBite.Web.Models;

namespace SaigonBite.Web.Controllers;

/// <summary>Kitchen Staff: confirm, prepare, mark ready, or reject with a reason. Read-only hub load (FR37).</summary>
[Authorize(Roles = Roles.Kitchen)]
public class KitchenController : AppController
{
    private readonly OrderService _orders;
    private readonly HubService _hubs;
    public KitchenController(OrderService orders, HubService hubs) { _orders = orders; _hubs = hubs; }

    public IActionResult Index()
    {
        var hubId = User.HubId() ?? 0;
        var hub = _hubs.Get(hubId);
        return View(new KitchenViewModel { Hub = hub, Load = _hubs.GetLoad(hub), Orders = _orders.ListForHub(hubId) });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Advance(int id, OrderStatus to)
    {
        Try(() => _orders.ChangeStatus(id, to, User.ToActor()), $"Order #{id} is now {to.Label()}.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Reject(int id, string? reason)
    {
        Try(() => _orders.ChangeStatus(id, OrderStatus.Cancelled, User.ToActor(), reason), $"Order #{id} rejected.");
        return RedirectToAction(nameof(Index));
    }
}

/// <summary>Shipper: pick up, confirm cash (COD), deliver, or report a failed delivery.</summary>
[Authorize(Roles = Roles.Shipper)]
public class ShipperController : AppController
{
    private readonly OrderService _orders;
    private readonly HubService _hubs;
    public ShipperController(OrderService orders, HubService hubs) { _orders = orders; _hubs = hubs; }

    public IActionResult Index()
    {
        ViewBag.HubNames = _hubs.ListWithLoad(includeDeleted: true).ToDictionary(x => x.Hub.Id, x => x.Hub.Name);
        return View(_orders.ListForShipper(CurrentUserId));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult PickUp(int id) { Try(() => _orders.ChangeStatus(id, OrderStatus.OutForDelivery, User.ToActor()), $"Order #{id} is out for delivery."); return RedirectToAction(nameof(Index)); }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult ConfirmCash(int id) { Try(() => _orders.ConfirmCashCollected(id, CurrentUserId), "Cash collected."); return RedirectToAction(nameof(Index)); }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Deliver(int id) { Try(() => _orders.ChangeStatus(id, OrderStatus.Delivered, User.ToActor()), $"Order #{id} delivered."); return RedirectToAction(nameof(Index)); }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Fail(int id) { Try(() => _orders.ChangeStatus(id, OrderStatus.Failed, User.ToActor(), "Customer unreachable"), $"Order #{id} marked Failed (A-01 refund applied)."); return RedirectToAction(nameof(Index)); }
}
