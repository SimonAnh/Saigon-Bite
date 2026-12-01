# Commit plan – each member commits their own files

The marking uses **more than 10 meaningful commits per student, touching their own use case** (spec section 6).
This plan splits the code by owner. Each person copies their files into the repository **in this order**,
builds, and commits with the message shown. Read every file before committing: the individual Q&A in
Presentation 3 asks about your own code.

Order between people: Long → Duyên → Trần Hoàng Anh → Long (data & seed) → everyone (web).
The solution builds fully after step L-06; earlier commits may not compile on their own, which is normal.

## Trịnh Đức Long (524K0021) – UC3, repository, data layer, R2

| # | Commit message | Files |
|---|---|---|
| L-01 | chore: create solution, projects and .gitignore | `SaigonBite.sln`, `.gitignore`, `global.json`, all 4 `*.csproj` |
| L-02 | feat(core): add enums, user generalisation and repository contracts | `Core/Domain/Enums.cs`, `Core/Domain/Users.cs`, `Core/Abstractions/*.cs` |
| L-03 | feat(uc3): add Hub, HubBrand and settings entities | `Core/Domain/Catalog.cs` (with Duyên: Brand/MenuItem part) |
| L-04 | feat(uc3): hub load calculation for BR7/BR8 | `Core/Hubs/HubLoad.cs` |
| L-05 | feat(uc3): HubService CRUD, brand assignment, soft delete and A-10 guard | `Core/Hubs/HubService.cs` |
| L-06 | feat(data): EF Core Code First DbContext with unique indexes and soft delete | `Data/SaigonBite.Data.csproj`, `Data/AppDbContext.cs` |
| L-07 | feat(data): repositories for users, hubs, menu, vouchers, orders | `Data/Repositories.cs` |
| L-08 | feat(data): InitialCreate migration | `Data/Migrations/*` (generated with `dotnet ef migrations add InitialCreate`) |
| L-09 | feat(uc3): hub admin pages (list with load, create/edit, details, brands) | `Web/Controllers/AdminControllers.cs` (HubsController part), `Web/Views/Hubs/*` |
| L-10 | feat(roles): kitchen board and shipper delivery pages | `Web/Controllers/StaffControllers.cs`, `Web/Views/Kitchen/*`, `Web/Views/Shipper/*` |
| L-11 | feat(report): R2 hub utilization report | `Core/Reports/ReportService.cs` (HubUtilization), `Web/Views/Reports/HubUtilization.cshtml` |
| L-12 | test(uc3): capacity BVA, A-10, load, A-09, soft delete and kitchen view tests | `tests/.../MenuHubAccountReportTests.cs` (HubServiceTests, R-02), `HubExtraTests.cs` |
| L-13 | chore(data): demo seed data | `Data/DbSeeder.cs` |

## Võ Thị Mỹ Duyên (523V0016) – UC2, UI, registration

| # | Commit message | Files |
|---|---|---|
| D-01 | feat(uc2): Brand and MenuItem entities | `Core/Domain/Catalog.cs` (Brand, MenuItem, Voucher) |
| D-02 | feat(uc2): brand CRUD with unique-name validation (FR16–FR20) | `Core/Menu/MenuService.cs` (brand part) |
| D-03 | feat(uc2): menu item CRUD, price validation, availability (FR21–FR26) | `Core/Menu/MenuService.cs` (item part) |
| D-04 | feat(uc2): orderable items per hub and BR12 check (FR27, FR28) | `Core/Menu/MenuService.cs` (GetOrderableItems, EnsureOrderable) |
| D-05 | feat(ui): Bootstrap layout, navigation, alerts and site style | `Web/Views/Shared/_Layout.cshtml`, `_Alerts.cshtml`, `_StatusBadge.cshtml`, `Error.cshtml`, `_ViewImports`, `_ViewStart`, `wwwroot/**` |
| D-06 | feat(ui): English/Vietnamese switch (NFR3) | `Web/Infrastructure/Infrastructure.cs` (UiText, Format) |
| D-07 | feat(uc2): brand admin pages | `Web/Controllers/AdminControllers.cs` (BrandsController), `Web/Views/Brands/*` |
| D-08 | feat(uc2): menu item admin pages with filters and availability toggle | `MenuItemsController`, `Web/Views/MenuItems/*` |
| D-09 | feat(uc2): customer home and hub menu browsing | `Web/Controllers/HomeAccountController.cs` (HomeController), `CustomerControllers.cs` (MenuController), `Web/Views/Home/*`, `Web/Views/Menu/*` |
| D-10 | feat(account): Local/Tourist registration with simulated OTP (BR18) | `Core/Accounts/AccountService.cs`, `AccountController`, `Web/Views/Account/*` |
| D-11 | feat(admin): voucher management | `Core/Vouchers/VoucherService.cs`, `VouchersController`, `Web/Views/Vouchers/*` |
| D-12 | test(uc2): duplicate brand, price BVA, soft delete, orderable items, updates, BR18 | `MenuServiceTests`, `AccountServiceTests` (in `MenuHubAccountReportTests.cs`), `MenuUpdateTests.cs` |

## Trần Hoàng Anh (524K0015) – UC1, pricing & payment module, state machine, R1

| # | Commit message | Files |
|---|---|---|
| A-01 | feat(uc1): Order aggregate with price snapshot and status history | `Core/Domain/Orders.cs` |
| A-02 | feat(pricing): pricing input/breakdown models | `Core/Pricing/PricingModels.cs` |
| A-03 | feat(pricing): 9-step PricingEngine (BR1–BR11) | `Core/Pricing/PricingEngine.cs` |
| A-04 | test(pricing): EP/BVA tests T-01…T-46 and NFR1 performance P-01 | `tests/.../PricingEngineTests.cs`, `PricingPerformanceTests.cs` |
| A-05 | feat(payment): IPaymentStrategy and 5 strategies (BR13, BR14) | `Core/Payments/IPaymentStrategy.cs`, `Strategies.cs` |
| A-06 | feat(payment): strategy registry selected by customer type | `Core/Payments/PaymentStrategyRegistry.cs` |
| A-07 | feat(uc1): order state machine with guards (BR15, BR16) | `Core/Orders/OrderStateMachine.cs`, `OrderRules.cs` |
| A-08 | test(uc1): invalid transitions S-01…S-12, BR8/BR12/BR13/BR14 BVA | `StateMachineTests.cs`, `OrderRulesAndPaymentTests.cs` |
| A-09 | feat(uc1): OrderService place/quote, edit with snapshot, cancel/refund | `Core/Orders/OrderService.cs` |
| A-10 | test(uc1): order service tests O-01…O-16 | `OrderServiceTests.cs`, `tests/.../Fakes/*` |
| A-11 | feat(uc1): cart, checkout with price breakdown and payment buttons | `CartController`, `Web/Views/Cart/*`, `Web/Views/Shared/_PriceBreakdown.cshtml`, `Web/Models/ViewModels.cs` |
| A-12 | feat(uc1): order tracking, edit and cancel pages | `OrdersController`, `Web/Views/Orders/*` |
| A-13 | feat(report): R1 revenue report | `ReportService.Revenue`, `ReportsController`, `Web/Views/Reports/Revenue.cshtml`, R-01 test |
| A-14 | feat(web): DI wiring, auth and admin order dashboard | `Web/Program.cs`, `AppController.cs`, `AdminController`, `Web/Views/Admin/*` |

## Release
After all commits: `git tag -a v1.0.0 -m "Part 3 release"` then `git push --tags`, and create the GitHub Release from the tag.
