using SaigonBite.Core.Abstractions;
using SaigonBite.Core.Domain;
using SaigonBite.Core.Hubs;
using SaigonBite.Core.Menu;
using SaigonBite.Core.Orders;
using SaigonBite.Core.Payments;
using SaigonBite.Core.Pricing;

namespace SaigonBite.Data;

/// <summary>
/// Demo data for the checkpoint, the live demo and the video: 3 hubs, 3 brands, menu, vouchers,
/// one user per role and a few historical orders so Reports R1 and R2 show figures.
/// Runs only when the database has no hubs. All orders go through the real business services.
/// </summary>
public static class DbSeeder
{
    public const string DemoPassword = "Password1!";

    private sealed class SeedClock : IClock { public DateTime Now { get; set; } }

    public static void Seed(AppDbContext db, IPasswordHasherService hasher, IEnumerable<IPaymentStrategy> strategies, IClock clock)
    {
        if (db.Hubs.Any()) return;

        var seedClock = new SeedClock { Now = clock.Now };
        IUnitOfWork uow = db;
        var hubsRepo = new HubRepository(db);
        var menuRepo = new MenuRepository(db);
        var orderRepo = new OrderRepository(db);
        var userRepo = new UserRepository(db);
        var hubs = new HubService(hubsRepo, orderRepo, menuRepo, uow, seedClock);
        var menu = new MenuService(menuRepo, hubsRepo, uow);
        var orders = new OrderService(orderRepo, hubsRepo, menuRepo, new VoucherRepository(db), new SettingsRepository(db), userRepo,
                                      uow, new PricingEngine(), new PaymentStrategyRegistry(strategies), new OrderStateMachine(), hubs, menu, seedClock);

        // ---- Hubs (UC3) ----
        var d1 = hubs.Create(new HubInput("SaigonBite District 1", "45 Le Thanh Ton, Ben Nghe", "District 1", 10, new(7, 0, 0), new(23, 0, 0)));
        var bt = hubs.Create(new HubInput("SaigonBite Binh Thanh", "210 Dien Bien Phu, Ward 17", "Binh Thanh", 5, new(8, 0, 0), new(22, 0, 0)));
        var td = hubs.Create(new HubInput("SaigonBite Thu Duc", "1 Vo Van Ngan, Linh Chieu", "Thu Duc", 8, new(9, 0, 0), new(21, 30, 0)));

        // ---- Brands & menu (UC2) ----
        var pho = menu.CreateBrand("Pho Express", "Northern-style beef and chicken pho");
        var banhMi = menu.CreateBrand("Banh Mi Corner", "Saigon banh mi and coffee");
        var green = menu.CreateBrand("Green Bowl", "Salads, rice bowls and juices");
        menu.CreateItem(pho.Id, "Pho bo tai", "noodles", 65_000);
        menu.CreateItem(pho.Id, "Pho ga", "noodles", 60_000);
        menu.CreateItem(pho.Id, "Pho dac biet", "noodles", 85_000);
        menu.CreateItem(pho.Id, "Tra da", "drinks", 5_000);
        menu.CreateItem(banhMi.Id, "Banh mi thit", "bread", 30_000);
        menu.CreateItem(banhMi.Id, "Banh mi ga", "bread", 32_000);
        menu.CreateItem(banhMi.Id, "Ca phe sua da", "drinks", 25_000);
        menu.CreateItem(green.Id, "Com ga Hoi An", "rice", 70_000);
        menu.CreateItem(green.Id, "Goi cuon (4)", "salads", 45_000);
        menu.CreateItem(green.Id, "Nuoc ep cam", "drinks", 35_000);
        var seasonal = menu.CreateItem(green.Id, "Bun cha (seasonal)", "noodles", 75_000);
        menu.SetAvailability(seasonal.Id, false);

        hubs.AssignBrand(d1.Id, pho.Id); hubs.AssignBrand(d1.Id, banhMi.Id); hubs.AssignBrand(d1.Id, green.Id);
        hubs.AssignBrand(bt.Id, pho.Id); hubs.AssignBrand(bt.Id, banhMi.Id);
        hubs.AssignBrand(td.Id, green.Id); hubs.AssignBrand(td.Id, banhMi.Id);

        // ---- Vouchers (BR9) ----
        var today = clock.Now.Date;
        db.Vouchers.Add(new Voucher { Code = "SAVE10", Type = VoucherType.Percent, Value = 10, MaxDiscount = 30_000, MinSubtotal = 100_000, ValidFrom = today.AddDays(-30), ValidTo = today.AddDays(60), IsActive = true });
        db.Vouchers.Add(new Voucher { Code = "WELCOME20K", Type = VoucherType.Fixed, Value = 20_000, MinSubtotal = 80_000, ValidFrom = today.AddDays(-30), ValidTo = today.AddDays(60), IsActive = true });
        db.Vouchers.Add(new Voucher { Code = "EXPIRED5", Type = VoucherType.Percent, Value = 5, MaxDiscount = 10_000, MinSubtotal = 50_000, ValidFrom = today.AddDays(-60), ValidTo = today.AddDays(-1), IsActive = true });

        // ---- Users: one per role (password for all demo accounts: Password1!) ----
        string hash = hasher.Hash(DemoPassword);
        User U(UserRole role, string login, string name, int? hubId = null) => new()
        { Role = role, LoginName = login, DisplayName = name, PasswordHash = hash, IsActive = true, IsVerified = true, HubId = hubId, CreatedAt = clock.Now };

        var admin = U(UserRole.Admin, "admin", "System Admin");
        var k1 = U(UserRole.KitchenStaff, "kitchen.d1", "Kitchen – District 1", d1.Id);
        var k2 = U(UserRole.KitchenStaff, "kitchen.bt", "Kitchen – Binh Thanh", bt.Id);
        var s1 = U(UserRole.Shipper, "shipper1", "Shipper Tuan");
        var s2 = U(UserRole.Shipper, "shipper2", "Shipper Lan");
        var local = U(UserRole.LocalCustomer, "0901234567", "Minh Anh");
        local.LocalProfile = new LocalCustomerProfile { Phone = "0901234567" };
        var tourist = U(UserRole.ForeignTourist, "emma.hall@example.com", "Emma Hall");
        tourist.TouristProfile = new TouristProfile { PassportNumber = "B1234567", Nationality = "United Kingdom", Email = "emma.hall@example.com" };
        foreach (var u in new[] { admin, k1, k2, s1, s2, local, tourist }) userRepo.Add(u);
        uow.SaveChanges();

        // ---- Historical orders through the real services (feeds Reports R1 and R2) ----
        var items = menuRepo.ListItems().ToDictionary(i => i.Name);
        var kitchen1 = new Actor(k1.Id, ActorRole.KitchenStaff, d1.Id);
        var kitchen2 = new Actor(k2.Id, ActorRole.KitchenStaff, bt.Id);
        var ship1 = new Actor(s1.Id, ActorRole.Shipper);

        Order Place(User c, Hub h, string pay, decimal km, DateTime at, string? voucher, params (string name, int qty)[] lines)
        {
            seedClock.Now = at;
            return orders.PlaceOrder(c.Id, new PlaceOrderRequest(h.Id, lines.Select(l => new CartLine(items[l.name].Id, l.qty)).ToList(),
                                     km, voucher, c.Role == UserRole.ForeignTourist ? "Rex Hotel, room 512" : "88 Nguyen Hue, District 1", pay));
        }
        void Deliver(Order o, Actor kitchen, int prepMinutes)
        {
            var t = seedClock.Now;
            seedClock.Now = t.AddMinutes(3); orders.ChangeStatus(o.Id, OrderStatus.Confirmed, kitchen);
            seedClock.Now = t.AddMinutes(5); orders.ChangeStatus(o.Id, OrderStatus.Preparing, kitchen);
            seedClock.Now = t.AddMinutes(3 + prepMinutes); orders.ChangeStatus(o.Id, OrderStatus.Ready, kitchen);
            orders.AssignShipper(o.Id, s1.Id);
            seedClock.Now = t.AddMinutes(6 + prepMinutes); orders.ChangeStatus(o.Id, OrderStatus.OutForDelivery, ship1);
            if (o.IsCashOnDelivery) orders.ConfirmCashCollected(o.Id, s1.Id);
            seedClock.Now = t.AddMinutes(25 + prepMinutes); orders.ChangeStatus(o.Id, OrderStatus.Delivered, ship1);
        }

        var day = today.AddDays(-2);
        var o1 = Place(local, d1, "MOMO", 3.2m, day.AddHours(15), null, ("Pho bo tai", 2), ("Tra da", 2));
        Deliver(o1, kitchen1, 15);
        var o2 = Place(tourist, d1, "PAYPAL", 1.5m, day.AddHours(12), "SAVE10", ("Pho dac biet", 2), ("Ca phe sua da", 2));
        Deliver(o2, kitchen1, 20);
        var o3 = Place(local, bt, "COD", 4.5m, day.AddHours(18).AddMinutes(10), null, ("Banh mi thit", 3), ("Ca phe sua da", 1));
        Deliver(o3, kitchen2, 12);
        var o4 = Place(local, d1, "VNPAY", 2.0m, today.AddDays(-1).AddHours(11).AddMinutes(30), "WELCOME20K", ("Com ga Hoi An", 1), ("Nuoc ep cam", 1));
        orders.Cancel(o4.Id, new Actor(local.Id, ActorRole.Customer), "Changed my mind");
        var o5 = Place(tourist, d1, "APPLEPAY", 6.3m, today.AddDays(-1).AddHours(19), null, ("Goi cuon (4)", 2), ("Pho ga", 1));
        seedClock.Now = seedClock.Now.AddMinutes(2); orders.ChangeStatus(o5.Id, OrderStatus.Confirmed, kitchen1);
        orders.ChangeStatus(o5.Id, OrderStatus.Preparing, kitchen1);
        seedClock.Now = seedClock.Now.AddMinutes(18); orders.ChangeStatus(o5.Id, OrderStatus.Ready, kitchen1);
        orders.AssignShipper(o5.Id, s1.Id);
        orders.ChangeStatus(o5.Id, OrderStatus.OutForDelivery, ship1);
        orders.ChangeStatus(o5.Id, OrderStatus.Failed, ship1, "Customer unreachable at hotel");

        // Today: one order being prepared and one waiting for the kitchen, to demo the lifecycle live.
        var o6 = Place(local, d1, "COD", 2.5m, today.AddHours(9).AddMinutes(30), null, ("Pho ga", 2));
        orders.ChangeStatus(o6.Id, OrderStatus.Confirmed, kitchen1);
        orders.ChangeStatus(o6.Id, OrderStatus.Preparing, kitchen1);
        Place(tourist, d1, "COD", 1.2m, today.AddHours(9).AddMinutes(45), null, ("Banh mi ga", 2));
    }
}
