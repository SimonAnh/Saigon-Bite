using System.Text.Encodings.Web;
using System.Text.Unicode;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.WebEncoders;
using Microsoft.EntityFrameworkCore;
using SaigonBite.Core.Abstractions;
using SaigonBite.Core.Accounts;
using SaigonBite.Core.Hubs;
using SaigonBite.Core.Menu;
using SaigonBite.Core.Orders;
using SaigonBite.Core.Payments;
using SaigonBite.Core.Pricing;
using SaigonBite.Core.Reports;
using SaigonBite.Core.Vouchers;
using SaigonBite.Data;
using SaigonBite.Web.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
// Render Vietnamese text as-is instead of HTML entities (NFR3).
builder.Services.Configure<WebEncoderOptions>(o => o.TextEncoderSettings = new TextEncoderSettings(UnicodeRanges.All));
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(o => { o.IdleTimeout = TimeSpan.FromHours(2); o.Cookie.HttpOnly = true; o.Cookie.IsEssential = true; });
builder.Services.AddHttpContextAccessor();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o => { o.LoginPath = "/Account/Login"; o.AccessDeniedPath = "/Account/AccessDenied"; });

// ---------- Tier 3: Data Access (EF Core Code First) ----------
builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));
builder.Services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<AppDbContext>());
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IHubRepository, HubRepository>();
builder.Services.AddScoped<IMenuRepository, MenuRepository>();
builder.Services.AddScoped<IVoucherRepository, VoucherRepository>();
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddScoped<ISettingsRepository, SettingsRepository>();

// ---------- Tier 2: Business Logic ----------
builder.Services.AddSingleton<IClock, VietnamClock>();
builder.Services.AddSingleton<IPasswordHasherService, AspNetPasswordHasher>();
builder.Services.AddSingleton<IPricingEngine, PricingEngine>();
builder.Services.AddSingleton<OrderStateMachine>();

// Strategy pattern (BR13): one registration line per payment method.
// A new method from a Change Request = one new class + one line here; existing classes untouched (NFR2).
builder.Services.AddSingleton<IPaymentStrategy, MoMoPayment>();
builder.Services.AddSingleton<IPaymentStrategy, VNPayPayment>();
builder.Services.AddSingleton<IPaymentStrategy, ApplePayPayment>();
builder.Services.AddSingleton<IPaymentStrategy, PayPalPayment>();
builder.Services.AddSingleton<IPaymentStrategy, CashOnDeliveryPayment>();
builder.Services.AddSingleton<PaymentStrategyRegistry>();

builder.Services.AddScoped<HubService>();
builder.Services.AddScoped<MenuService>();
builder.Services.AddScoped<OrderService>();
builder.Services.AddScoped<VoucherService>();
builder.Services.AddScoped<SettingsService>();
builder.Services.AddScoped<AccountService>();
builder.Services.AddScoped<ReportService>();
builder.Services.AddScoped<RevenueReportService>();   // R1 (UC1)

// ---------- Tier 1 helpers ----------
builder.Services.AddScoped<UiText>();
builder.Services.AddScoped<CartStore>();

var app = builder.Build();

// Create / migrate the database and load demo data.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (db.Database.GetMigrations().Any()) db.Database.Migrate();
    else db.Database.EnsureCreated();
    DbSeeder.Seed(db, scope.ServiceProvider.GetRequiredService<IPasswordHasherService>(),
                  scope.ServiceProvider.GetServices<IPaymentStrategy>(), scope.ServiceProvider.GetRequiredService<IClock>());
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseSession();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
app.Run();

public partial class Program { }
