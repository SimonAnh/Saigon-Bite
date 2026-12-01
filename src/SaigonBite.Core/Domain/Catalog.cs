namespace SaigonBite.Core.Domain;

/// <summary>UC3. Soft-deleted (IsDeleted) because orders reference it (spec 2.E, NFR8).</summary>
public class Hub
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Address { get; set; } = "";
    public string District { get; set; } = "";
    /// <summary>Kitchen capacity: whole number of concurrent orders, at least 1 (FR30).</summary>
    public int Capacity { get; set; }
    public TimeSpan OpensAt { get; set; } = new(9, 0, 0);
    public TimeSpan ClosesAt { get; set; } = new(22, 0, 0);
    public bool IsActive { get; set; } = true;
    public bool IsDeleted { get; set; }
    public List<HubBrand> HubBrands { get; set; } = new();
}

/// <summary>Which brands a hub operates (FR34, BR12).</summary>
public class HubBrand
{
    public int HubId { get; set; }
    public Hub? Hub { get; set; }
    public int BrandId { get; set; }
    public Brand? Brand { get; set; }
    public DateTime AssignedAt { get; set; }
}

/// <summary>UC2. Virtual brand, e.g. "Pho Express".</summary>
public class Brand
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public bool IsDeleted { get; set; }
    public List<MenuItem> MenuItems { get; set; } = new();
}

/// <summary>UC2. Menu item with category, price and availability.</summary>
public class MenuItem
{
    public int Id { get; set; }
    public int BrandId { get; set; }
    public Brand? Brand { get; set; }
    public string Name { get; set; } = "";
    /// <summary>Category used by Report R1, e.g. noodles, rice, drinks.</summary>
    public string Category { get; set; } = "";
    public decimal Price { get; set; }
    public bool IsAvailable { get; set; } = true;
    public bool IsDeleted { get; set; }
}

/// <summary>BR9 voucher. Deactivated, never deleted.</summary>
public class Voucher
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public VoucherType Type { get; set; }
    /// <summary>Percent (e.g. 10 = 10%) or fixed VND amount.</summary>
    public decimal Value { get; set; }
    /// <summary>Cap for PERCENT vouchers; null = no cap.</summary>
    public decimal? MaxDiscount { get; set; }
    public decimal MinSubtotal { get; set; }
    public DateTime ValidFrom { get; set; }
    public DateTime ValidTo { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>Operational flags set by the Admin. Single row (Id = 1).</summary>
public class OperationalSettings
{
    public int Id { get; set; } = 1;
    /// <summary>BR5 heavy-rain flag. Its value is snapshotted on each order.</summary>
    public bool HeavyRain { get; set; }
}
