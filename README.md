# SaigonBite – Cloud-Kitchen Food Delivery Hub

Software Engineering final project (Sem01_2627) – **Tier 3: ASP.NET Core MVC + Entity Framework Core Code First + SQL Server + Bootstrap 5**.

| Student | ID | Use case |
|---|---|---|
| Trần Hoàng Anh | 524K0015 | UC1 – Place and Manage Orders (+ pricing & payment module, Report R1) |
| Võ Thị Mỹ Duyên | 523V0016 | UC2 – Manage Menu & Brands |
| Trịnh Đức Long | 524K0021 | UC3 – Manage Hubs & Capacity (+ Report R2) |

## 1. Architecture (3-Tier / MVC)

```
SaigonBite.sln
├── src/SaigonBite.Web    Tier 1 Presentation – MVC controllers + Razor views (Bootstrap 5). No business rules.
├── src/SaigonBite.Core   Tier 2 Business Logic – domain, PricingEngine, payment strategies, state machine, services.
│                         No reference to EF Core or ASP.NET, so every rule is unit-tested.
├── src/SaigonBite.Data   Tier 3 Data Access – EF Core Code First DbContext, repositories, demo seed data.
└── tests/SaigonBite.Tests  xUnit tests (EP/BVA, invalid transitions, services) on in-memory fakes.
```

Where the important rules live:

| Rule | Class |
|---|---|
| BR1–BR11 pricing, fixed BR10 order, rounding once | `Core/Pricing/PricingEngine.cs` (pure function) |
| BR12 line limits | `Core/Orders/OrderRules.cs`, `Core/Menu/MenuService.EnsureOrderable` |
| BR13 payment by customer type (Strategy pattern) | `Core/Payments/IPaymentStrategy.cs`, `Strategies.cs`, `PaymentStrategyRegistry.cs` |
| BR14 COD limit / cash confirmation | `CashOnDeliveryPayment`, `OrderStateMachine` guard |
| BR15–BR16 lifecycle, cancellation, refunds | `Core/Orders/OrderStateMachine.cs`, `OrderService.ChangeStatus` |
| BR17 price snapshot | `Order.PlacedAt / SnapHubLoadPct / SnapRainFlag`, `OrderService.EditItems` |
| BR7–BR8 hub load | `Core/Hubs/HubLoad.cs`, `HubService.GetLoad` |
| BR18 registration | `Core/Accounts/AccountService.cs` |
| R1 / R2 reports | `Core/Reports/ReportService.cs` |

## 2. Run it in Visual Studio

Requirements: Visual Studio 2022 (17.8+) or 2026 with the **ASP.NET and web development** workload (.NET 8 SDK or newer, SQL Server LocalDB).

1. Open `SaigonBite.sln`, right-click **SaigonBite.Web** → *Set as Startup Project*.
2. Create the Code First migration (Tier 3 evidence) – in a terminal at the solution folder:
   ```
   dotnet tool install --global dotnet-ef
   dotnet ef migrations add InitialCreate --project src/SaigonBite.Data --startup-project src/SaigonBite.Web
   ```
   (Or in Package Manager Console with Default project = SaigonBite.Data: `Add-Migration InitialCreate`.)
3. Press **F5**. On start the app applies the migrations to `(localdb)\MSSQLLocalDB`, database `SaigonBite`,
   and loads demo data (3 hubs, 3 brands, 12 menu items, 3 vouchers, 7 orders).
   To use another SQL Server, change `ConnectionStrings:DefaultConnection` in `src/SaigonBite.Web/appsettings.json`.

Demo accounts (password for all: `Password1!`):

| Role | Login |
|---|---|
| Local Customer | `0901234567` |
| Foreign Tourist | `emma.hall@example.com` |
| Kitchen Staff (District 1 hub) | `kitchen.d1` (also `kitchen.bt` for Binh Thanh) |
| Shipper | `shipper1`, `shipper2` |
| System Admin | `admin` |

Vouchers: `SAVE10` (10%, cap 30,000, min 100,000), `WELCOME20K` (fixed 20,000, min 80,000), `EXPIRED5` (expired – shows the BR9 message).

To reset the demo data: delete the `SaigonBite` database in SQL Server Object Explorer and run again.

## 3. Run the tests

```
dotnet test
```
or **Test → Run All Tests** in Visual Studio. Test names start with the Test ID used in the report:
`T-01…T-67` EP/BVA, `S-01…S-12` invalid transitions, `O-xx` orders, `M-xx` menu, `H-xx` hubs, `U-xx` registration, `R-xx` reports, `C-01` change-request readiness.

## 4. Demo script (video / live demo)

1. Local Customer → District 1 hub → add items → cart → review (breakdown) → pay with **MoMo**.
2. Foreign Tourist → add items → hotel address → pay with **Cash on Delivery**.
3. Kitchen `kitchen.d1` → Confirm → Start preparing → Mark ready (try *Reject* without a reason → BR16).
4. Admin → assign `Shipper Tuan` to the Ready order; turn the heavy-rain flag on/off (BR5).
5. Shipper `shipper1` → Pick up → (COD) Confirm cash → Delivered.
6. Admin → Reports → **R1 Revenue** and **R2 Hub utilization**.
7. Customer → edit an order while Placed (snapshot kept) → cancel (refund) / try to cancel while Preparing (rejected).

## 5. Change Request: adding a payment method

1. Add one class, e.g. `Core/Payments/ZaloPayPayment.cs`, deriving from `OnlineGatewayPayment` (or implementing `IPaymentStrategy`).
2. Add one line in `Web/Program.cs`: `builder.Services.AddSingleton<IPaymentStrategy, ZaloPayPayment>();`
3. No existing payment class, controller or view changes: checkout lists methods from `PaymentStrategyRegistry`.
Test `C-01` shows this with a fake ZaloPay strategy.

## 6. Assumptions (Ambiguity Log)

A-01 failed delivery: online → refund food total F, keep D + R + R2; COD → nothing collected ·
A-02 kitchen rejection refunded in full · A-03 online payment charged at placement ·
A-04 edit of an online order charges/refunds the difference · A-05 voucher removed when an edit breaks its minimum ·
A-06 voucher validity checked at placement, end date inclusive · **A-07 the Admin assigns a shipper when the order is Ready** ·
A-09 capacity may drop below active orders (warning, hub then rejects orders) · A-10 a hub with open orders cannot be deleted.

## 7. Known limitations

Payments are simulated (allowed for Tier 3). Delivery distance is entered/simulated. The EN/VI switch covers navigation, headings and the price breakdown, not every sentence. Gen AI (Claude) was used to help write code, tests and documents – see the AI usage log in the report appendix.
