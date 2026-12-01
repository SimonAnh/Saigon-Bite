using SaigonBite.Core.Abstractions;
using SaigonBite.Core.Domain;

namespace SaigonBite.Tests.Fakes;

/// <summary>In-memory implementation of the Tier 3 contracts, so business rules are tested without a database.</summary>
public sealed class InMemoryStore : IUnitOfWork, IUserRepository, IHubRepository, IMenuRepository, IVoucherRepository, IOrderRepository, ISettingsRepository
{
    public List<User> Users { get; } = new();
    public List<Hub> Hubs { get; } = new();
    public List<Brand> Brands { get; } = new();
    public List<MenuItem> Items { get; } = new();
    public List<Voucher> Vouchers { get; } = new();
    public List<Order> Orders { get; } = new();
    public OperationalSettings Settings { get; } = new();
    public int SaveCount { get; private set; }
    private int _id = 1000;

    public void SaveChanges()
    {
        SaveCount++;
        foreach (var o in Orders)
        {
            if (o.Id == 0) o.Id = ++_id;
            foreach (var l in o.Lines) { if (l.Id == 0) l.Id = ++_id; l.OrderId = o.Id; }
            foreach (var h in o.History) { if (h.Id == 0) h.Id = ++_id; h.OrderId = o.Id; }
            foreach (var p in o.Payments) { if (p.Id == 0) p.Id = ++_id; p.OrderId = o.Id; }
        }
    }

    private int NextId() => ++_id;

    // Users
    public User? GetById(int id) => Users.FirstOrDefault(u => u.Id == id);
    public User? GetByLoginName(string loginName) => Users.FirstOrDefault(u => u.LoginName == loginName);
    public bool PhoneExists(string phone) => Users.Any(u => u.LocalProfile?.Phone == phone);
    public bool PassportExists(string passport) => Users.Any(u => u.TouristProfile?.PassportNumber == passport);
    public bool EmailExists(string email) => Users.Any(u => u.TouristProfile?.Email == email);
    public bool LoginNameExists(string loginName) => Users.Any(u => u.LoginName == loginName);
    public List<User> ListByRole(UserRole role) => Users.Where(u => u.Role == role).ToList();
    public void Add(User user) { if (user.Id == 0) user.Id = NextId(); Users.Add(user); }

    // Hubs
    Hub? IHubRepository.GetById(int id) => Hubs.FirstOrDefault(h => h.Id == id);
    public List<Hub> List(bool includeDeleted = false) => Hubs.Where(h => includeDeleted || !h.IsDeleted).ToList();
    public bool NameExists(string name, int? excludeId = null) =>
        Hubs.Any(h => !h.IsDeleted && h.Id != excludeId && string.Equals(h.Name, name, StringComparison.OrdinalIgnoreCase));
    public void Add(Hub hub) { if (hub.Id == 0) hub.Id = NextId(); Hubs.Add(hub); }

    // Menu
    public Brand? GetBrand(int id) => Brands.FirstOrDefault(b => b.Id == id);
    public List<Brand> ListBrands(bool includeDeleted = false) => Brands.Where(b => includeDeleted || !b.IsDeleted).ToList();
    public bool BrandNameExists(string name, int? excludeId = null) =>
        Brands.Any(b => !b.IsDeleted && b.Id != excludeId && string.Equals(b.Name, name, StringComparison.OrdinalIgnoreCase));
    public void AddBrand(Brand brand) { if (brand.Id == 0) brand.Id = NextId(); Brands.Add(brand); }
    public MenuItem? GetItem(int id) => Items.FirstOrDefault(i => i.Id == id);
    public List<MenuItem> ListItems(bool includeDeleted = false) => Items.Where(i => includeDeleted || !i.IsDeleted).ToList();
    public List<MenuItem> GetItems(IEnumerable<int> ids) { var set = ids.ToHashSet(); return Items.Where(i => set.Contains(i.Id)).ToList(); }
    public void AddItem(MenuItem item)
    {
        if (item.Id == 0) item.Id = NextId();
        item.Brand ??= GetBrand(item.BrandId);
        Items.Add(item);
        item.Brand?.MenuItems.Add(item);
    }

    // Vouchers
    public Voucher? GetByCode(string code) => Vouchers.FirstOrDefault(v => string.Equals(v.Code, code, StringComparison.OrdinalIgnoreCase));
    Voucher? IVoucherRepository.GetById(int id) => Vouchers.FirstOrDefault(v => v.Id == id);
    List<Voucher> IVoucherRepository.List() => Vouchers.ToList();
    public void Add(Voucher voucher) { if (voucher.Id == 0) voucher.Id = NextId(); Vouchers.Add(voucher); }

    // Orders
    Order? IOrderRepository.GetById(int id) => Orders.FirstOrDefault(o => o.Id == id);
    public List<Order> ListByCustomer(int customerId) => Orders.Where(o => o.CustomerId == customerId).ToList();
    public List<Order> ListByHub(int hubId) => Orders.Where(o => o.HubId == hubId).ToList();
    public List<Order> ListByShipper(int shipperId) => Orders.Where(o => o.ShipperId == shipperId).ToList();
    public List<Order> ListAll() => Orders.ToList();
    public int CountActiveForLoad(int hubId) => Orders.Count(o => o.HubId == hubId && (o.Status == OrderStatus.Confirmed || o.Status == OrderStatus.Preparing));
    public bool HasNonTerminalOrders(int hubId) => Orders.Any(o => o.HubId == hubId && !o.IsTerminal);
    public void Add(Order order) { Orders.Add(order); }

    // Settings
    public OperationalSettings Get() => Settings;
}

public sealed class FixedClock : IClock
{
    public DateTime Now { get; set; }
    public FixedClock(DateTime now) => Now = now;
}

/// <summary>Fake hasher for tests (the web app uses ASP.NET Core's PBKDF2 PasswordHasher).</summary>
public sealed class FakeHasher : IPasswordHasherService
{
    public string Hash(string password) => "HASH:" + new string(password.Reverse().ToArray());
    public bool Verify(string hash, string password) => hash == Hash(password);
}
