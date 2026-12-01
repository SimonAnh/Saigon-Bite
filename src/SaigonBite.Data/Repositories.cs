using Microsoft.EntityFrameworkCore;
using SaigonBite.Core.Abstractions;
using SaigonBite.Core.Domain;

namespace SaigonBite.Data;

// Repository Pattern: EF Core implementations of the Core contracts. No business rules here.

public sealed class UserRepository : IUserRepository
{
    private readonly AppDbContext _db;
    public UserRepository(AppDbContext db) => _db = db;
    private IQueryable<User> Q => _db.Users.Include(u => u.LocalProfile).Include(u => u.TouristProfile);

    public User? GetById(int id) => Q.FirstOrDefault(u => u.Id == id);
    public User? GetByLoginName(string loginName) => Q.FirstOrDefault(u => u.LoginName == loginName);
    public bool PhoneExists(string phone) => _db.LocalCustomerProfiles.Any(p => p.Phone == phone);
    public bool PassportExists(string passport) => _db.TouristProfiles.Any(p => p.PassportNumber == passport);
    public bool EmailExists(string email) => _db.TouristProfiles.Any(p => p.Email == email);
    public bool LoginNameExists(string loginName) => _db.Users.Any(u => u.LoginName == loginName);
    public List<User> ListByRole(UserRole role) => Q.Where(u => u.Role == role).OrderBy(u => u.DisplayName).ToList();
    public void Add(User user) => _db.Users.Add(user);
}

public sealed class HubRepository : IHubRepository
{
    private readonly AppDbContext _db;
    public HubRepository(AppDbContext db) => _db = db;
    private IQueryable<Hub> Q => _db.Hubs.Include(h => h.HubBrands).ThenInclude(hb => hb.Brand);

    public Hub? GetById(int id) => Q.FirstOrDefault(h => h.Id == id);
    public List<Hub> List(bool includeDeleted = false) => Q.Where(h => includeDeleted || !h.IsDeleted).OrderBy(h => h.Name).ToList();
    public bool NameExists(string name, int? excludeId = null) =>
        _db.Hubs.Any(h => !h.IsDeleted && h.Name.ToLower() == name.ToLower() && (excludeId == null || h.Id != excludeId));
    public void Add(Hub hub) => _db.Hubs.Add(hub);
}

public sealed class MenuRepository : IMenuRepository
{
    private readonly AppDbContext _db;
    public MenuRepository(AppDbContext db) => _db = db;

    public Brand? GetBrand(int id) => _db.Brands.FirstOrDefault(b => b.Id == id);
    public List<Brand> ListBrands(bool includeDeleted = false) => _db.Brands.Where(b => includeDeleted || !b.IsDeleted).OrderBy(b => b.Name).ToList();
    public bool BrandNameExists(string name, int? excludeId = null) =>
        _db.Brands.Any(b => !b.IsDeleted && b.Name.ToLower() == name.ToLower() && (excludeId == null || b.Id != excludeId));
    public void AddBrand(Brand brand) => _db.Brands.Add(brand);

    public MenuItem? GetItem(int id) => _db.MenuItems.Include(i => i.Brand).FirstOrDefault(i => i.Id == id);
    public List<MenuItem> ListItems(bool includeDeleted = false) =>
        _db.MenuItems.Include(i => i.Brand).Where(i => includeDeleted || !i.IsDeleted).ToList();
    public List<MenuItem> GetItems(IEnumerable<int> ids)
    {
        var list = ids.ToList();
        return _db.MenuItems.Include(i => i.Brand).Where(i => list.Contains(i.Id)).ToList();
    }
    public void AddItem(MenuItem item) => _db.MenuItems.Add(item);
}

public sealed class VoucherRepository : IVoucherRepository
{
    private readonly AppDbContext _db;
    public VoucherRepository(AppDbContext db) => _db = db;
    public Voucher? GetByCode(string code) { var c = code.Trim().ToUpper(); return _db.Vouchers.FirstOrDefault(v => v.Code == c); }
    public Voucher? GetById(int id) => _db.Vouchers.FirstOrDefault(v => v.Id == id);
    public List<Voucher> List() => _db.Vouchers.OrderBy(v => v.Code).ToList();
    public void Add(Voucher voucher) => _db.Vouchers.Add(voucher);
}

public sealed class OrderRepository : IOrderRepository
{
    private readonly AppDbContext _db;
    public OrderRepository(AppDbContext db) => _db = db;
    private IQueryable<Order> Q => _db.Orders.Include(o => o.Lines).Include(o => o.History).Include(o => o.Payments).AsSplitQuery();

    public Order? GetById(int id) => Q.FirstOrDefault(o => o.Id == id);
    public List<Order> ListByCustomer(int customerId) => Q.Where(o => o.CustomerId == customerId).ToList();
    public List<Order> ListByHub(int hubId) => Q.Where(o => o.HubId == hubId).ToList();
    public List<Order> ListByShipper(int shipperId) => Q.Where(o => o.ShipperId == shipperId).ToList();
    public List<Order> ListAll() => Q.ToList();
    public int CountActiveForLoad(int hubId) =>
        _db.Orders.Count(o => o.HubId == hubId && (o.Status == OrderStatus.Confirmed || o.Status == OrderStatus.Preparing));
    public bool HasNonTerminalOrders(int hubId) =>
        _db.Orders.Any(o => o.HubId == hubId && o.Status != OrderStatus.Delivered && o.Status != OrderStatus.Cancelled && o.Status != OrderStatus.Failed);
    public void Add(Order order) => _db.Orders.Add(order);
}

public sealed class SettingsRepository : ISettingsRepository
{
    private readonly AppDbContext _db;
    public SettingsRepository(AppDbContext db) => _db = db;
    public OperationalSettings Get()
    {
        var s = _db.OperationalSettings.FirstOrDefault(x => x.Id == 1);
        if (s is null) { s = new OperationalSettings { Id = 1 }; _db.OperationalSettings.Add(s); _db.SaveChanges(); }
        return s;
    }
}
