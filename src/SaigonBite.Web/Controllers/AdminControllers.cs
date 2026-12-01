using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaigonBite.Core.Abstractions;
using SaigonBite.Core.Domain;
using SaigonBite.Core.Hubs;
using SaigonBite.Core.Menu;
using SaigonBite.Core.Orders;
using SaigonBite.Core.Reports;
using SaigonBite.Core.Vouchers;
using SaigonBite.Web.Infrastructure;
using SaigonBite.Web.Models;

namespace SaigonBite.Web.Controllers;

/// <summary>Admin dashboard: heavy-rain flag (BR5), all orders, shipper assignment (A-07), cancel Confirmed orders.</summary>
[Authorize(Roles = Roles.Admin)]
public class AdminController : AppController
{
    private readonly OrderService _orders;
    private readonly SettingsService _settings;
    private readonly IUserRepository _users;
    private readonly HubService _hubs;
    public AdminController(OrderService orders, SettingsService settings, IUserRepository users, HubService hubs)
    { _orders = orders; _settings = settings; _users = users; _hubs = hubs; }

    public IActionResult Index() => View(new AdminDashboardViewModel
    {
        HeavyRain = _settings.HeavyRain,
        Orders = _orders.ListAll(),
        Shippers = _users.ListByRole(UserRole.Shipper).Where(s => s.IsActive).ToList(),
        HubNames = _hubs.ListWithLoad(includeDeleted: true).ToDictionary(x => x.Hub.Id, x => x.Hub.Name)
    });

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult SetRain(bool on)
    {
        _settings.SetHeavyRain(on);
        Success(on ? "Heavy-rain flag ON: new orders get +10,000 VND (BR5)." : "Heavy-rain flag OFF.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult AssignShipper(int id, int shipperId)
    {
        Try(() => _orders.AssignShipper(id, shipperId), $"Shipper assigned to order #{id}.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Cancel(int id)
    {
        Try(() => _orders.Cancel(id, User.ToActor(), "Cancelled by admin"), $"Order #{id} cancelled.");
        return RedirectToAction(nameof(Index));
    }
}

/// <summary>UC3 – Manage Hubs &amp; Capacity (Trịnh Đức Long).</summary>
[Authorize(Roles = Roles.Admin)]
public class HubsController : AppController
{
    private readonly HubService _hubs;
    private readonly MenuService _menu;
    public HubsController(HubService hubs, MenuService menu) { _hubs = hubs; _menu = menu; }

    public IActionResult Index(string? search) { ViewBag.Search = search; return View(_hubs.ListWithLoad(search)); }

    public IActionResult Details(int id)
    {
        var hub = _hubs.Get(id);
        var assigned = hub.HubBrands.Select(hb => hb.BrandId).ToHashSet();
        return View(new HubDetailsViewModel { Hub = hub, Load = _hubs.GetLoad(hub), UnassignedBrands = _menu.ListBrands().Where(b => b.IsActive && !assigned.Contains(b.Id)).ToList() });
    }

    [HttpGet] public IActionResult Create() => View("Form", new HubForm());

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Create(HubForm form)
    {
        if (!ModelState.IsValid) return View("Form", form);
        try { var hub = _hubs.Create(form.ToInput()); Success($"Hub '{hub.Name}' created."); return RedirectToAction(nameof(Details), new { id = hub.Id }); }
        catch (BusinessRuleException ex) { ModelState.AddModelError("", Describe(ex)); return View("Form", form); }
    }

    [HttpGet]
    public IActionResult Edit(int id)
    {
        var h = _hubs.Get(id);
        return View("Form", new HubForm { Id = h.Id, Name = h.Name, Address = h.Address, District = h.District, Capacity = h.Capacity, OpensAt = h.OpensAt, ClosesAt = h.ClosesAt, IsActive = h.IsActive });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Edit(int id, HubForm form)
    {
        if (!ModelState.IsValid) return View("Form", form);
        try
        {
            var warning = _hubs.Update(id, form.ToInput());
            if (warning is not null) TempData["Warning"] = warning;
            Success("Hub updated.");
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (BusinessRuleException ex) { ModelState.AddModelError("", Describe(ex)); return View("Form", form); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Delete(int id)
    {
        if (Try(() => _hubs.SoftDelete(id), "Hub deleted (soft delete: history and reports are kept).")) return RedirectToAction(nameof(Index));
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult AssignBrand(int id, int brandId) { Try(() => _hubs.AssignBrand(id, brandId), "Brand assigned."); return RedirectToAction(nameof(Details), new { id }); }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult RemoveBrand(int id, int brandId) { Try(() => _hubs.RemoveBrand(id, brandId), "Brand removed."); return RedirectToAction(nameof(Details), new { id }); }
}

/// <summary>UC2 – brands (Võ Thị Mỹ Duyên).</summary>
[Authorize(Roles = Roles.Admin)]
public class BrandsController : AppController
{
    private readonly MenuService _menu;
    public BrandsController(MenuService menu) => _menu = menu;

    public IActionResult Index(string? search) { ViewBag.Search = search; return View(_menu.ListBrands(search)); }

    [HttpGet] public IActionResult Create() => View("Form", new BrandForm());

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Create(BrandForm form)
    {
        if (!ModelState.IsValid) return View("Form", form);
        try { _menu.CreateBrand(form.Name, form.Description); Success("Brand created."); return RedirectToAction(nameof(Index)); }
        catch (BusinessRuleException ex) { ModelState.AddModelError("", Describe(ex)); return View("Form", form); }
    }

    [HttpGet]
    public IActionResult Edit(int id) { var b = _menu.GetBrand(id); return View("Form", new BrandForm { Id = b.Id, Name = b.Name, Description = b.Description, IsActive = b.IsActive }); }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Edit(int id, BrandForm form)
    {
        if (!ModelState.IsValid) return View("Form", form);
        try { _menu.UpdateBrand(id, form.Name, form.Description, form.IsActive); Success("Brand updated."); return RedirectToAction(nameof(Index)); }
        catch (BusinessRuleException ex) { ModelState.AddModelError("", Describe(ex)); return View("Form", form); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Delete(int id) { Try(() => _menu.DeleteBrand(id), "Brand deleted (soft delete)."); return RedirectToAction(nameof(Index)); }
}

/// <summary>UC2 – menu items (Võ Thị Mỹ Duyên).</summary>
[Authorize(Roles = Roles.Admin)]
public class MenuItemsController : AppController
{
    private readonly MenuService _menu;
    public MenuItemsController(MenuService menu) => _menu = menu;

    public IActionResult Index(string? search, int? brandId, string? category, bool? available)
    {
        ViewBag.Brands = _menu.ListBrands();
        ViewBag.Search = search; ViewBag.BrandId = brandId; ViewBag.Category = category; ViewBag.Available = available;
        return View(_menu.ListItems(search, brandId, category, available));
    }

    [HttpGet] public IActionResult Create() { ViewBag.Brands = _menu.ListBrands(); return View("Form", new MenuItemForm()); }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Create(MenuItemForm form)
    {
        ViewBag.Brands = _menu.ListBrands();
        if (!ModelState.IsValid) return View("Form", form);
        try { _menu.CreateItem(form.BrandId, form.Name, form.Category, form.Price, form.IsAvailable); Success("Menu item created."); return RedirectToAction(nameof(Index)); }
        catch (Exception ex) when (ex is BusinessRuleException or NotFoundException) { ModelState.AddModelError("", Describe(ex)); return View("Form", form); }
    }

    [HttpGet]
    public IActionResult Edit(int id)
    {
        ViewBag.Brands = _menu.ListBrands();
        var i = _menu.GetItem(id);
        return View("Form", new MenuItemForm { Id = i.Id, BrandId = i.BrandId, Name = i.Name, Category = i.Category, Price = i.Price, IsAvailable = i.IsAvailable });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Edit(int id, MenuItemForm form)
    {
        ViewBag.Brands = _menu.ListBrands();
        if (!ModelState.IsValid) return View("Form", form);
        try
        {
            _menu.UpdateItem(id, form.Name, form.Category, form.Price);
            _menu.SetAvailability(id, form.IsAvailable);
            Success("Menu item updated.");
            return RedirectToAction(nameof(Index));
        }
        catch (BusinessRuleException ex) { ModelState.AddModelError("", Describe(ex)); return View("Form", form); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Toggle(int id, bool available) { Try(() => _menu.SetAvailability(id, available), available ? "Item is Available." : "Item is Unavailable."); return RedirectToAction(nameof(Index)); }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Delete(int id) { Try(() => _menu.DeleteItem(id), "Item deleted (soft delete)."); return RedirectToAction(nameof(Index)); }
}

[Authorize(Roles = Roles.Admin)]
public class VouchersController : AppController
{
    private readonly VoucherService _vouchers;
    public VouchersController(VoucherService vouchers) => _vouchers = vouchers;

    public IActionResult Index() => View(_vouchers.List());

    [HttpGet] public IActionResult Create() => View(new VoucherForm());

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Create(VoucherForm form)
    {
        if (!ModelState.IsValid) return View(form);
        try { _vouchers.Create(form.Code, form.Type, form.Value, form.MaxDiscount, form.MinSubtotal, form.ValidFrom, form.ValidTo); Success("Voucher created."); return RedirectToAction(nameof(Index)); }
        catch (BusinessRuleException ex) { ModelState.AddModelError("", Describe(ex)); return View(form); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Toggle(int id, bool active) { Try(() => _vouchers.SetActive(id, active), active ? "Voucher activated." : "Voucher deactivated."); return RedirectToAction(nameof(Index)); }
}

/// <summary>Required reports R1 (Revenue) and R2 (Hub Utilization).</summary>
[Authorize(Roles = Roles.Admin)]
public class ReportsController : AppController
{
    private readonly RevenueReportService _revenue;
    private readonly ReportService _reports;
    private readonly IClock _clock;
    public ReportsController(RevenueReportService revenue, ReportService reports, IClock clock) { _revenue = revenue; _reports = reports; _clock = clock; }

    public IActionResult Revenue(DateTime? from, DateTime? to)
    {
        var f = (from ?? _clock.Now.AddDays(-7)).Date;
        var t = (to ?? _clock.Now).Date;
        var report = _revenue.Build(f, t);
        return View(new RevenueViewModel { From = report.From, To = report.To, Report = report });
    }

    public IActionResult HubUtilization() => View(new HubUtilizationViewModel { Rows = _reports.HubUtilization() });
}
