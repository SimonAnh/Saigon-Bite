using SaigonBite.Core.Abstractions;
using SaigonBite.Core.Domain;

namespace SaigonBite.Core.Hubs;

public sealed record HubInput(string Name, string Address, string District, int Capacity, TimeSpan OpensAt, TimeSpan ClosesAt, bool IsActive = true);

/// <summary>UC3 – Manage Hubs &amp; Capacity (FR29–FR38). Owner: Trịnh Đức Long.</summary>
public sealed class HubService
{
    private readonly IHubRepository _hubs;
    private readonly IOrderRepository _orders;
    private readonly IMenuRepository _menu;
    private readonly IUnitOfWork _uow;
    private readonly IClock _clock;

    public HubService(IHubRepository hubs, IOrderRepository orders, IMenuRepository menu, IUnitOfWork uow, IClock clock)
    {
        _hubs = hubs; _orders = orders; _menu = menu; _uow = uow; _clock = clock;
    }

    /// <summary>FR29, FR30: create a hub.</summary>
    public Hub Create(HubInput input)
    {
        var hub = new Hub();
        Apply(hub, input, null);
        _hubs.Add(hub);
        _uow.SaveChanges();
        return hub;
    }

    /// <summary>FR31: list hubs with search, each with its current load (FR32).</summary>
    public List<(Hub Hub, HubLoad Load)> ListWithLoad(string? search = null, bool includeDeleted = false) =>
        _hubs.List(includeDeleted)
             .Where(h => string.IsNullOrWhiteSpace(search)
                         || h.Name.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase)
                         || h.District.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase))
             .OrderBy(h => h.Name)
             .Select(h => (h, GetLoad(h)))
             .ToList();

    /// <summary>Hubs a customer can order from (active, not deleted).</summary>
    public List<(Hub Hub, HubLoad Load)> ListForCustomers() =>
        ListWithLoad().Where(x => x.Hub.IsActive && !x.Hub.IsDeleted).ToList();

    public Hub Get(int id) => _hubs.GetById(id) ?? throw new NotFoundException($"Hub {id} not found.");

    /// <summary>
    /// FR33: update hub details and capacity. Lowering capacity below the active orders is allowed
    /// with a warning; the hub then rejects new orders until load drops (A-09).
    /// </summary>
    public string? Update(int id, HubInput input)
    {
        var hub = Get(id);
        if (hub.IsDeleted) throw new BusinessRuleException("FR36", "A deleted hub cannot be edited.");
        if (!input.IsActive && hub.IsActive) EnsureNoOpenOrders(hub);
        Apply(hub, input, id);
        _uow.SaveChanges();
        var load = GetLoad(hub);
        return load.ActiveOrders > hub.Capacity
            ? $"Warning (A-09): capacity {hub.Capacity} is below the {load.ActiveOrders} active orders; the hub will reject new orders until load drops."
            : null;
    }

    /// <summary>FR36: soft delete, blocked while the hub still has open orders (A-10).</summary>
    public void SoftDelete(int id)
    {
        var hub = Get(id);
        EnsureNoOpenOrders(hub);
        hub.IsDeleted = true;
        hub.IsActive = false;
        _uow.SaveChanges();
    }

    /// <summary>FR34: assign a verified (existing, active, not deleted) brand to the hub (BR12).</summary>
    public void AssignBrand(int hubId, int brandId)
    {
        var hub = Get(hubId);
        var brand = _menu.GetBrand(brandId) ?? throw new NotFoundException($"Brand {brandId} not found.");
        if (brand.IsDeleted || !brand.IsActive)
            throw new BusinessRuleException("BR12", $"Brand '{brand.Name}' is not active and cannot be assigned.");
        if (hub.HubBrands.Any(hb => hb.BrandId == brandId))
            throw new BusinessRuleException("FR34", $"'{brand.Name}' is already operated by {hub.Name}.");
        hub.HubBrands.Add(new HubBrand { HubId = hub.Id, Hub = hub, BrandId = brand.Id, Brand = brand, AssignedAt = _clock.Now });
        _uow.SaveChanges();
    }

    /// <summary>FR34: remove a brand from the hub.</summary>
    public void RemoveBrand(int hubId, int brandId)
    {
        var hub = Get(hubId);
        var link = hub.HubBrands.FirstOrDefault(hb => hb.BrandId == brandId)
                   ?? throw new NotFoundException("This brand is not assigned to the hub.");
        hub.HubBrands.Remove(link);
        _uow.SaveChanges();
    }

    /// <summary>FR32, FR35: current load used by the pricing module (BR7) and hub protection (BR8).</summary>
    public HubLoad GetLoad(int hubId) => GetLoad(Get(hubId));

    public HubLoad GetLoad(Hub hub) => new(hub.Id, _orders.CountActiveForLoad(hub.Id), hub.Capacity);

    private void EnsureNoOpenOrders(Hub hub)
    {
        if (_orders.HasNonTerminalOrders(hub.Id))
            throw new BusinessRuleException("A-10", $"{hub.Name} still has orders that are not Delivered, Cancelled or Failed.");
    }

    private void Apply(Hub hub, HubInput input, int? excludeId)
    {
        var name = (input.Name ?? "").Trim();
        if (name.Length == 0) throw new BusinessRuleException("FR30", "Hub name is required.");
        if (_hubs.NameExists(name, excludeId)) throw new BusinessRuleException("FR30", $"A hub named '{name}' already exists.");
        if (input.Capacity < 1) throw new BusinessRuleException("FR30", "Capacity must be a whole number of at least 1.");
        if (input.ClosesAt <= input.OpensAt) throw new BusinessRuleException("FR30", "Closing time must be after opening time.");
        if (string.IsNullOrWhiteSpace(input.Address)) throw new BusinessRuleException("FR30", "Address is required.");
        hub.Name = name;
        hub.Address = input.Address.Trim();
        hub.District = (input.District ?? "").Trim();
        hub.Capacity = input.Capacity;
        hub.OpensAt = input.OpensAt;
        hub.ClosesAt = input.ClosesAt;
        hub.IsActive = input.IsActive;
    }
}
