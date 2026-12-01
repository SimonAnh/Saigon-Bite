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

// CartController and OrdersController (UC1) are in OrderControllers.cs.
