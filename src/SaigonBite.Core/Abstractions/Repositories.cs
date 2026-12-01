using SaigonBite.Core.Domain;

namespace SaigonBite.Core.Abstractions;

// Tier 3 contracts. The Data project implements them with EF Core; tests use in-memory fakes.

public interface IUnitOfWork
{
    void SaveChanges();
}

public interface IUserRepository
{
    User? GetById(int id);
    User? GetByLoginName(string loginName);
    bool PhoneExists(string phone);
    bool PassportExists(string passport);
    bool EmailExists(string email);
    bool LoginNameExists(string loginName);
    List<User> ListByRole(UserRole role);
    void Add(User user);
}

public interface IHubRepository
{
    Hub? GetById(int id);
    List<Hub> List(bool includeDeleted = false);
    bool NameExists(string name, int? excludeId = null);
    void Add(Hub hub);
}

public interface IMenuRepository
{
    Brand? GetBrand(int id);
    List<Brand> ListBrands(bool includeDeleted = false);
    bool BrandNameExists(string name, int? excludeId = null);
    void AddBrand(Brand brand);

    MenuItem? GetItem(int id);
    List<MenuItem> ListItems(bool includeDeleted = false);
    List<MenuItem> GetItems(IEnumerable<int> ids);
    void AddItem(MenuItem item);
}

public interface IVoucherRepository
{
    Voucher? GetByCode(string code);
    Voucher? GetById(int id);
    List<Voucher> List();
    void Add(Voucher voucher);
}

public interface IOrderRepository
{
    Order? GetById(int id);
    List<Order> ListByCustomer(int customerId);
    List<Order> ListByHub(int hubId);
    List<Order> ListByShipper(int shipperId);
    List<Order> ListAll();
    /// <summary>Orders currently counted in hub load: Confirmed or Preparing (BR8).</summary>
    int CountActiveForLoad(int hubId);
    /// <summary>Orders not yet in a terminal state (A-10).</summary>
    bool HasNonTerminalOrders(int hubId);
    void Add(Order order);
}

public interface ISettingsRepository
{
    OperationalSettings Get();
}
