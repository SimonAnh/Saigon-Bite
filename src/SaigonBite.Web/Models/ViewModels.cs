using System.ComponentModel.DataAnnotations;
using SaigonBite.Core.Domain;
using SaigonBite.Core.Hubs;
using SaigonBite.Core.Orders;
using SaigonBite.Core.Reports;

namespace SaigonBite.Web.Models;

public class LoginForm
{
    [Required, Display(Name = "Phone / email / username")] public string LoginName { get; set; } = "";
    [Required, DataType(DataType.Password)] public string Password { get; set; } = "";
    public string? ReturnUrl { get; set; }
}

public class RegisterLocalForm
{
    [Required, Display(Name = "Vietnamese mobile number")] public string Phone { get; set; } = "";
    [Required, Display(Name = "Full name")] public string DisplayName { get; set; } = "";
    [Required, DataType(DataType.Password), MinLength(8)] public string Password { get; set; } = "";
}

public class RegisterTouristForm
{
    [Required, Display(Name = "Passport number")] public string Passport { get; set; } = "";
    [Required] public string Nationality { get; set; } = "";
    [Required, EmailAddress] public string Email { get; set; } = "";
    [Required, Display(Name = "Full name")] public string DisplayName { get; set; } = "";
    [Required, DataType(DataType.Password), MinLength(8)] public string Password { get; set; } = "";
}

public class VerifyForm
{
    public int UserId { get; set; }
    [Required] public string Code { get; set; } = "";
    public string? SimulatedCode { get; set; }
    public string Channel { get; set; } = "SMS";
}

public class HubMenuViewModel
{
    public Hub Hub { get; set; } = null!;
    public HubLoad Load { get; set; } = null!;
    public List<MenuItem> Items { get; set; } = new();
}

public class CartViewModel
{
    public Hub? Hub { get; set; }
    public List<QuotedLine> Lines { get; set; } = new();
    public decimal Subtotal => Lines.Sum(l => l.LineTotal);
    public CheckoutForm Form { get; set; } = new();
}

public class CheckoutForm
{
    [Required, Display(Name = "Delivery address")] public string Address { get; set; } = "";
    [Range(0, 50), Display(Name = "Distance (km, simulated)")] public decimal DistanceKm { get; set; } = 3.2m;
    public string? VoucherCode { get; set; }
    public string? PaymentCode { get; set; }
}

public class CheckoutViewModel
{
    public Quote Quote { get; set; } = null!;
    public CheckoutForm Form { get; set; } = new();
}

public class EditOrderViewModel
{
    public Order Order { get; set; } = null!;
    public List<MenuItem> Available { get; set; } = new();
}

public class HubForm
{
    public int? Id { get; set; }
    [Required, StringLength(100)] public string Name { get; set; } = "";
    [Required, StringLength(200)] public string Address { get; set; } = "";
    [Required, StringLength(60)] public string District { get; set; } = "";
    [Range(1, 1000), Display(Name = "Kitchen capacity (concurrent orders)")] public int Capacity { get; set; } = 10;
    [DataType(DataType.Time), Display(Name = "Opens at")] public TimeSpan OpensAt { get; set; } = new(8, 0, 0);
    [DataType(DataType.Time), Display(Name = "Closes at")] public TimeSpan ClosesAt { get; set; } = new(22, 0, 0);
    [Display(Name = "Active")] public bool IsActive { get; set; } = true;
    public HubInput ToInput() => new(Name, Address, District, Capacity, OpensAt, ClosesAt, IsActive);
}

public class HubDetailsViewModel
{
    public Hub Hub { get; set; } = null!;
    public HubLoad Load { get; set; } = null!;
    public List<Brand> UnassignedBrands { get; set; } = new();
}

public class BrandForm
{
    public int? Id { get; set; }
    [Required, StringLength(100)] public string Name { get; set; } = "";
    [StringLength(300)] public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}

public class MenuItemForm
{
    public int? Id { get; set; }
    [Required, Display(Name = "Brand")] public int BrandId { get; set; }
    [Required, StringLength(100)] public string Name { get; set; } = "";
    [Required, StringLength(40)] public string Category { get; set; } = "";
    [Display(Name = "Price (VND)")] public decimal Price { get; set; }
    [Display(Name = "Available")] public bool IsAvailable { get; set; } = true;
}

public class VoucherForm
{
    [Required] public string Code { get; set; } = "";
    public VoucherType Type { get; set; } = VoucherType.Percent;
    [Display(Name = "Value (% or VND)")] public decimal Value { get; set; } = 10;
    [Display(Name = "Max discount (PERCENT only)")] public decimal? MaxDiscount { get; set; }
    [Display(Name = "Min subtotal")] public decimal MinSubtotal { get; set; }
    [DataType(DataType.Date)] public DateTime ValidFrom { get; set; } = DateTime.Today;
    [DataType(DataType.Date)] public DateTime ValidTo { get; set; } = DateTime.Today.AddDays(30);
}

public class AdminDashboardViewModel
{
    public bool HeavyRain { get; set; }
    public List<Order> Orders { get; set; } = new();
    public List<User> Shippers { get; set; } = new();
    public Dictionary<int, string> HubNames { get; set; } = new();
}

public class RevenueViewModel
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public RevenueReport Report { get; set; } = null!;
}

public class HubUtilizationViewModel
{
    public List<HubUtilizationRow> Rows { get; set; } = new();
}

public class KitchenViewModel
{
    public Hub Hub { get; set; } = null!;
    public HubLoad Load { get; set; } = null!;
    public List<Order> Orders { get; set; } = new();
}
