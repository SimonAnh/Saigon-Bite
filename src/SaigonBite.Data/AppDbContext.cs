using Microsoft.EntityFrameworkCore;
using SaigonBite.Core.Abstractions;
using SaigonBite.Core.Domain;

namespace SaigonBite.Data;

/// <summary>
/// EF Core Code First model. The schema is generated from the domain classes by migrations
/// (dotnet ef migrations add InitialCreate). Local Customers and Foreign Tourists share one Users
/// table (Role = discriminator) with one profile table per customer type (spec 2.A).
/// </summary>
public class AppDbContext : DbContext, IUnitOfWork
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<LocalCustomerProfile> LocalCustomerProfiles => Set<LocalCustomerProfile>();
    public DbSet<TouristProfile> TouristProfiles => Set<TouristProfile>();
    public DbSet<Hub> Hubs => Set<Hub>();
    public DbSet<HubBrand> HubBrands => Set<HubBrand>();
    public DbSet<Brand> Brands => Set<Brand>();
    public DbSet<MenuItem> MenuItems => Set<MenuItem>();
    public DbSet<Voucher> Vouchers => Set<Voucher>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderLine> OrderLines => Set<OrderLine>();
    public DbSet<OrderStatusHistory> OrderStatusHistory => Set<OrderStatusHistory>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<OperationalSettings> OperationalSettings => Set<OperationalSettings>();

    void IUnitOfWork.SaveChanges() => base.SaveChanges();

    protected override void OnModelCreating(ModelBuilder b)
    {
        // ---------- Users + profiles (generalisation) ----------
        b.Entity<User>(e =>
        {
            e.HasKey(u => u.Id);
            e.Property(u => u.Role).HasConversion<string>().HasMaxLength(20);
            e.Property(u => u.LoginName).HasMaxLength(100).IsRequired();
            e.HasIndex(u => u.LoginName).IsUnique();
            e.Property(u => u.DisplayName).HasMaxLength(100);
            e.Property(u => u.PasswordHash).HasMaxLength(200).IsRequired();
            e.Property(u => u.PendingVerificationCode).HasMaxLength(10);
            e.HasOne(u => u.LocalProfile).WithOne().HasForeignKey<LocalCustomerProfile>(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(u => u.TouristProfile).WithOne().HasForeignKey<TouristProfile>(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Hub>().WithMany().HasForeignKey(u => u.HubId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<LocalCustomerProfile>(e =>
        {
            e.HasKey(p => p.UserId);
            e.Property(p => p.Phone).HasMaxLength(10).IsRequired();
            e.HasIndex(p => p.Phone).IsUnique();
        });
        b.Entity<TouristProfile>(e =>
        {
            e.HasKey(p => p.UserId);
            e.Property(p => p.PassportNumber).HasMaxLength(9).IsRequired();
            e.Property(p => p.Nationality).HasMaxLength(60).IsRequired();
            e.Property(p => p.Email).HasMaxLength(100).IsRequired();
            e.HasIndex(p => p.PassportNumber).IsUnique();
            e.HasIndex(p => p.Email).IsUnique();
        });

        // ---------- Hubs, brands, menu (soft delete via IsDeleted) ----------
        b.Entity<Hub>(e =>
        {
            e.HasKey(h => h.Id);
            e.Property(h => h.Name).HasMaxLength(100).IsRequired();
            e.HasIndex(h => h.Name).IsUnique().HasFilter("[IsDeleted] = 0");
            e.Property(h => h.Address).HasMaxLength(200);
            e.Property(h => h.District).HasMaxLength(60);
        });
        b.Entity<HubBrand>(e =>
        {
            e.HasKey(x => new { x.HubId, x.BrandId });
            e.HasOne(x => x.Hub).WithMany(h => h.HubBrands).HasForeignKey(x => x.HubId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Brand).WithMany().HasForeignKey(x => x.BrandId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<Brand>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.HasIndex(x => x.Name).IsUnique().HasFilter("[IsDeleted] = 0");
            e.Property(x => x.Description).HasMaxLength(300);
        });
        b.Entity<MenuItem>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.Category).HasMaxLength(40).IsRequired();
            e.Property(x => x.Price).HasPrecision(18, 2);
            e.HasOne(x => x.Brand).WithMany(br => br.MenuItems).HasForeignKey(x => x.BrandId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<Voucher>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(20).IsRequired();
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.Value).HasPrecision(18, 2);
            e.Property(x => x.MaxDiscount).HasPrecision(18, 2);
            e.Property(x => x.MinSubtotal).HasPrecision(18, 2);
        });
        b.Entity<OperationalSettings>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasData(new OperationalSettings { Id = 1, HeavyRain = false });
        });

        // ---------- Orders (snapshot + breakdown stored on the order, BR17) ----------
        b.Entity<Order>(e =>
        {
            e.HasKey(o => o.Id);
            e.Property(o => o.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(o => o.CustomerType).HasConversion<string>().HasMaxLength(10);
            e.Property(o => o.DeliveryAddress).HasMaxLength(300).IsRequired();
            e.Property(o => o.DistanceKm).HasPrecision(5, 2);
            e.Property(o => o.SnapHubLoadPct).HasPrecision(7, 2);
            e.Property(o => o.VoucherCode).HasMaxLength(20);
            e.Property(o => o.PaymentMethod).HasMaxLength(20);
            e.Property(o => o.CancelReason).HasMaxLength(300);
            foreach (var p in new[] { nameof(Order.Subtotal), nameof(Order.QuietDiscount), nameof(Order.VoucherDiscount), nameof(Order.FoodTotal),
                                      nameof(Order.DeliveryFee), nameof(Order.RushSurcharge), nameof(Order.RainSurcharge), nameof(Order.RawTotal), nameof(Order.Total) })
                e.Property<decimal>(p).HasPrecision(18, 2);
            e.HasIndex(o => new { o.HubId, o.Status });
            e.HasOne<User>().WithMany().HasForeignKey(o => o.CustomerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<User>().WithMany().HasForeignKey(o => o.ShipperId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Hub>().WithMany().HasForeignKey(o => o.HubId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Voucher>().WithMany().HasForeignKey(o => o.VoucherId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(o => o.Lines).WithOne().HasForeignKey(l => l.OrderId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(o => o.History).WithOne().HasForeignKey(h => h.OrderId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(o => o.Payments).WithOne().HasForeignKey(p => p.OrderId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<OrderLine>(e =>
        {
            e.HasKey(l => l.Id);
            e.Property(l => l.ItemName).HasMaxLength(100);
            e.Property(l => l.BrandName).HasMaxLength(100);
            e.Property(l => l.Category).HasMaxLength(40);
            e.Property(l => l.UnitPrice).HasPrecision(18, 2);
        });
        b.Entity<OrderStatusHistory>(e =>
        {
            e.HasKey(h => h.Id);
            e.Property(h => h.FromStatus).HasConversion<string>().HasMaxLength(20);
            e.Property(h => h.ToStatus).HasConversion<string>().HasMaxLength(20);
            e.Property(h => h.ActorRole).HasConversion<string>().HasMaxLength(20);
            e.Property(h => h.Reason).HasMaxLength(300);
        });
        b.Entity<Payment>(e =>
        {
            e.HasKey(p => p.Id);
            e.Property(p => p.Method).HasMaxLength(20);
            e.Property(p => p.Kind).HasConversion<string>().HasMaxLength(10);
            e.Property(p => p.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(p => p.Amount).HasPrecision(18, 2);
            e.Property(p => p.Reference).HasMaxLength(60);
        });
    }
}
