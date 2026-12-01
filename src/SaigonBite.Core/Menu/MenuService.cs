using SaigonBite.Core.Abstractions;
using SaigonBite.Core.Domain;

namespace SaigonBite.Core.Menu;

/// <summary>UC2 – Manage Menu &amp; Brands (FR16–FR28). Owner: Võ Thị Mỹ Duyên.</summary>
public sealed class MenuService
{
    public const decimal MaxItemPrice = 10_000_000m;

    private readonly IMenuRepository _menu;
    private readonly IHubRepository _hubs;
    private readonly IUnitOfWork _uow;

    public MenuService(IMenuRepository menu, IHubRepository hubs, IUnitOfWork uow)
    {
        _menu = menu; _hubs = hubs; _uow = uow;
    }

    // ---------------- Brands ----------------

    /// <summary>FR16, FR17: create a brand with a unique, non-empty name.</summary>
    public Brand CreateBrand(string name, string? description)
    {
        name = ValidateBrandName(name, null);
        var brand = new Brand { Name = name, Description = description?.Trim() ?? "", IsActive = true };
        _menu.AddBrand(brand);
        _uow.SaveChanges();
        return brand;
    }

    /// <summary>FR18: view, search and filter brands.</summary>
    public List<Brand> ListBrands(string? search = null, bool includeDeleted = false) =>
        _menu.ListBrands(includeDeleted)
             .Where(b => string.IsNullOrWhiteSpace(search) || b.Name.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase))
             .OrderBy(b => b.Name).ToList();

    public Brand GetBrand(int id) => _menu.GetBrand(id) ?? throw new NotFoundException($"Brand {id} not found.");

    /// <summary>FR19: update brand details (name stays unique).</summary>
    public Brand UpdateBrand(int id, string name, string? description, bool isActive)
    {
        var brand = GetBrand(id);
        if (brand.IsDeleted) throw new BusinessRuleException("FR20", "A deleted brand cannot be edited.");
        brand.Name = ValidateBrandName(name, id);
        brand.Description = description?.Trim() ?? "";
        brand.IsActive = isActive;
        _uow.SaveChanges();
        return brand;
    }

    /// <summary>FR20: soft delete (IsDeleted = true) so order history stays correct (spec 2.E, NFR8).</summary>
    public void DeleteBrand(int id)
    {
        var brand = GetBrand(id);
        brand.IsDeleted = true;
        brand.IsActive = false;
        _uow.SaveChanges();
    }

    private string ValidateBrandName(string name, int? excludeId)
    {
        name = (name ?? "").Trim();
        if (name.Length == 0) throw new BusinessRuleException("FR17", "Brand name is required.");
        if (name.Length > 100) throw new BusinessRuleException("FR17", "Brand name must be 100 characters or fewer.");
        if (_menu.BrandNameExists(name, excludeId)) throw new BusinessRuleException("FR17", $"A brand named '{name}' already exists (A-11).");
        return name;
    }

    // ---------------- Menu items ----------------

    /// <summary>FR21, FR22: create a menu item under an existing, non-deleted brand.</summary>
    public MenuItem CreateItem(int brandId, string name, string category, decimal price, bool isAvailable = true)
    {
        var brand = GetBrand(brandId);
        if (brand.IsDeleted) throw new BusinessRuleException("FR21", "Cannot add items to a deleted brand.");
        var item = new MenuItem { BrandId = brandId, Brand = brand, IsAvailable = isAvailable };
        ApplyItemFields(item, name, category, price);
        _menu.AddItem(item);
        _uow.SaveChanges();
        return item;
    }

    /// <summary>FR23: view, search and filter menu items.</summary>
    public List<MenuItem> ListItems(string? search = null, int? brandId = null, string? category = null, bool? available = null, bool includeDeleted = false) =>
        _menu.ListItems(includeDeleted)
             .Where(i => string.IsNullOrWhiteSpace(search) || i.Name.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase))
             .Where(i => brandId is null || i.BrandId == brandId)
             .Where(i => string.IsNullOrWhiteSpace(category) || string.Equals(i.Category, category, StringComparison.OrdinalIgnoreCase))
             .Where(i => available is null || i.IsAvailable == available)
             .OrderBy(i => i.Brand?.Name).ThenBy(i => i.Name).ToList();

    public MenuItem GetItem(int id) => _menu.GetItem(id) ?? throw new NotFoundException($"Menu item {id} not found.");

    /// <summary>FR24: update name, category and price. Existing orders keep their copied unit price (BR17).</summary>
    public MenuItem UpdateItem(int id, string name, string category, decimal price)
    {
        var item = GetItem(id);
        if (item.IsDeleted) throw new BusinessRuleException("FR25", "A deleted item cannot be edited.");
        ApplyItemFields(item, name, category, price);
        _uow.SaveChanges();
        return item;
    }

    /// <summary>FR25: deactivate (soft delete) instead of deleting (A-12).</summary>
    public void DeleteItem(int id)
    {
        var item = GetItem(id);
        item.IsDeleted = true;
        item.IsAvailable = false;
        _uow.SaveChanges();
    }

    /// <summary>FR26: set Available / Unavailable.</summary>
    public void SetAvailability(int id, bool isAvailable)
    {
        var item = GetItem(id);
        if (item.IsDeleted) throw new BusinessRuleException("FR25", "A deleted item cannot be made available.");
        item.IsAvailable = isAvailable;
        _uow.SaveChanges();
    }

    private static void ApplyItemFields(MenuItem item, string name, string category, decimal price)
    {
        name = (name ?? "").Trim();
        category = (category ?? "").Trim().ToLowerInvariant();
        if (name.Length == 0) throw new BusinessRuleException("FR22", "Item name is required.");
        if (category.Length == 0) throw new BusinessRuleException("FR22", "Category is required (e.g. noodles, rice, drinks).");
        if (price <= 0) throw new BusinessRuleException("FR22", "Price must be greater than 0.");
        if (price > MaxItemPrice) throw new BusinessRuleException("FR22", $"Price must not exceed {MaxItemPrice:N0} VND.");
        item.Name = name; item.Category = category; item.Price = price;
    }

    // ---------------- Customer view ----------------

    /// <summary>
    /// FR27, FR28: items a customer can order at a hub — Available, not deleted, and from an
    /// active brand that the hub operates (A-13: admins still see unavailable items in ListItems).
    /// </summary>
    public List<MenuItem> GetOrderableItems(int hubId)
    {
        var hub = _hubs.GetById(hubId);
        if (hub is null || hub.IsDeleted || !hub.IsActive) return new List<MenuItem>();
        var brandIds = hub.HubBrands.Select(hb => hb.BrandId).ToHashSet();
        return _menu.ListItems(false)
            .Where(i => brandIds.Contains(i.BrandId) && i.IsAvailable && !i.IsDeleted
                        && i.Brand is { IsActive: true, IsDeleted: false })
            .OrderBy(i => i.Brand!.Name).ThenBy(i => i.Name).ToList();
    }

    /// <summary>BR12 / FR27 / FR28 check used by UC1 when an order is placed or edited.</summary>
    public void EnsureOrderable(Hub hub, IReadOnlyCollection<int> itemIds, IReadOnlyList<MenuItem> items)
    {
        var brandIds = hub.HubBrands.Select(hb => hb.BrandId).ToHashSet();
        foreach (var id in itemIds)
        {
            var item = items.FirstOrDefault(i => i.Id == id)
                       ?? throw new BusinessRuleException("BR12", $"Menu item {id} does not exist.");
            if (item.IsDeleted || !item.IsAvailable)
                throw new BusinessRuleException("BR12", $"'{item.Name}' is not available.");
            if (!brandIds.Contains(item.BrandId) || item.Brand is null || item.Brand.IsDeleted || !item.Brand.IsActive)
                throw new BusinessRuleException("BR12", $"'{item.Name}' does not belong to a brand operated by {hub.Name} (A-14).");
        }
    }
}
