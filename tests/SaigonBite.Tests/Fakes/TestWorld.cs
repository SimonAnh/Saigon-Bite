using SaigonBite.Core.Abstractions;
using SaigonBite.Core.Accounts;
using SaigonBite.Core.Domain;
using SaigonBite.Core.Hubs;
using SaigonBite.Core.Menu;
using SaigonBite.Core.Orders;
using SaigonBite.Core.Payments;
using SaigonBite.Core.Pricing;
using SaigonBite.Core.Reports;

namespace SaigonBite.Tests.Fakes;

/// <summary>Builds the services on top of the in-memory store with a small known data set.</summary>
public sealed class TestWorld
{
    public InMemoryStore Store { get; } = new();
    public FixedClock Clock { get; }
    public PaymentStrategyRegistry Payments { get; }
    public HubService Hubs { get; }
    public MenuService Menu { get; }
    public OrderService Orders { get; }
    public ReportService Reports { get; }
    public RevenueReportService Revenue { get; }
    public AccountService Accounts { get; }

    public Hub Hub1 { get; }
    public Brand Pho { get; }
    public Brand GreenBowl { get; }
    public MenuItem PhoBo { get; }        // 50,000
    public MenuItem PhoGa { get; }        // 100,000
    public MenuItem Salad { get; }        // GreenBowl, not operated by Hub1
    public User Local { get; }
    public User Tourist { get; }
    public User Shipper { get; }

    /// <summary>15:00 on a Tuesday: outside both rush windows.</summary>
    public static readonly DateTime QuietAfternoon = new(2026, 11, 17, 15, 0, 0);

    public TestWorld(DateTime? now = null, params IPaymentStrategy[] extraStrategies)
    {
        Clock = new FixedClock(now ?? QuietAfternoon);
        var strategies = new List<IPaymentStrategy>
        {
            new MoMoPayment(), new VNPayPayment(), new ApplePayPayment(), new PayPalPayment(), new CashOnDeliveryPayment()
        };
        strategies.AddRange(extraStrategies);
        Payments = new PaymentStrategyRegistry(strategies);

        Hubs = new HubService(Store, Store, Store, Store, Clock);
        Menu = new MenuService(Store, Store, Store);
        Orders = new OrderService(Store, Store, Store, Store, Store, Store, Store, new PricingEngine(),
                                  Payments, new OrderStateMachine(), Hubs, Menu, Clock);
        Reports = new ReportService(Store, Store, Hubs);
        Revenue = new RevenueReportService(Store);
        Accounts = new AccountService(Store, new FakeHasher(), Store, Clock);

        Hub1 = Hubs.Create(new HubInput("District 1 Hub", "12 Le Loi", "District 1", 10, new(8, 0, 0), new(23, 0, 0)));
        Pho = Menu.CreateBrand("Pho Express", "Noodles");
        GreenBowl = Menu.CreateBrand("Green Bowl", "Salads");
        PhoBo = Menu.CreateItem(Pho.Id, "Pho bo", "noodles", 50_000m);
        PhoGa = Menu.CreateItem(Pho.Id, "Pho ga", "noodles", 100_000m);
        Salad = Menu.CreateItem(GreenBowl.Id, "Garden salad", "salads", 60_000m);
        Hubs.AssignBrand(Hub1.Id, Pho.Id);

        Local = AddUser(UserRole.LocalCustomer, "0901234567");
        Tourist = AddUser(UserRole.ForeignTourist, "emma@example.com");
        Shipper = AddUser(UserRole.Shipper, "shipper1");
    }

    public User AddUser(UserRole role, string login, int? hubId = null)
    {
        var u = new User { Role = role, LoginName = login, DisplayName = login, IsActive = true, IsVerified = true, HubId = hubId };
        Store.Add(u);
        return u;
    }

    /// <summary>Puts n orders of the hub into Confirmed so the hub load is n / capacity.</summary>
    public void SetActiveOrders(int hubId, int n)
    {
        for (int i = 0; i < n; i++)
            Store.Orders.Add(new Order { HubId = hubId, Status = OrderStatus.Confirmed, PaymentMethod = "COD", PlacedAt = Clock.Now });
        Store.SaveChanges();
    }

    public Order Place(User customer, string payment, decimal km = 3.2m, string? voucher = null, params CartLine[] lines)
    {
        if (lines.Length == 0) lines = new[] { new CartLine(PhoBo.Id, 4) };   // 200,000
        return Orders.PlaceOrder(customer.Id, new PlaceOrderRequest(Hub1.Id, lines, km, voucher, "123 Nguyen Hue", payment));
    }

    public Actor Kitchen => new(999, ActorRole.KitchenStaff, Hub1.Id);
    public Actor Admin => new(998, ActorRole.Admin);
    public Actor ShipperActor => new(Shipper.Id, ActorRole.Shipper);
    public Actor CustomerActor(User u) => new(u.Id, ActorRole.Customer);

    /// <summary>Drives an order to Out for Delivery with the test shipper.</summary>
    public void ToOutForDelivery(Order o)
    {
        Orders.ChangeStatus(o.Id, OrderStatus.Confirmed, Kitchen);
        Orders.ChangeStatus(o.Id, OrderStatus.Preparing, Kitchen);
        Orders.ChangeStatus(o.Id, OrderStatus.Ready, Kitchen);
        Orders.AssignShipper(o.Id, Shipper.Id);
        Orders.ChangeStatus(o.Id, OrderStatus.OutForDelivery, ShipperActor);
    }
}
