using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using SaigonBite.Core.Abstractions;
using SaigonBite.Core.Domain;
using SaigonBite.Core.Orders;

namespace SaigonBite.Web.Infrastructure;

/// <summary>NFR4: PBKDF2 password hashing from ASP.NET Core Identity.</summary>
public sealed class AspNetPasswordHasher : IPasswordHasherService
{
    private static readonly PasswordHasher<object> Hasher = new();
    private static readonly object Subject = new();
    public string Hash(string password) => Hasher.HashPassword(Subject, password);
    public bool Verify(string hash, string password)
    {
        try { return Hasher.VerifyHashedPassword(Subject, hash, password) != PasswordVerificationResult.Failed; }
        catch (FormatException) { return false; }
    }
}

public static class Roles
{
    public const string Local = nameof(UserRole.LocalCustomer);
    public const string Tourist = nameof(UserRole.ForeignTourist);
    public const string Customers = Local + "," + Tourist;
    public const string Kitchen = nameof(UserRole.KitchenStaff);
    public const string Shipper = nameof(UserRole.Shipper);
    public const string Admin = nameof(UserRole.Admin);
}

public static class ClaimsExtensions
{
    public const string HubClaim = "hub_id";
    public static int UserId(this ClaimsPrincipal p) => int.Parse(p.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");
    public static int? HubId(this ClaimsPrincipal p) => int.TryParse(p.FindFirstValue(HubClaim), out var h) ? h : null;
    public static bool IsCustomer(this ClaimsPrincipal p) => p.IsInRole(Roles.Local) || p.IsInRole(Roles.Tourist);

    public static Actor ToActor(this ClaimsPrincipal p)
    {
        var role = p.IsInRole(Roles.Kitchen) ? ActorRole.KitchenStaff
                 : p.IsInRole(Roles.Shipper) ? ActorRole.Shipper
                 : p.IsInRole(Roles.Admin) ? ActorRole.Admin
                 : ActorRole.Customer;
        return new Actor(p.UserId(), role, p.HubId());
    }
}

/// <summary>Cart kept in the session (one hub per cart, FR1).</summary>
public sealed class CartStore
{
    private const string Key = "cart";
    private readonly IHttpContextAccessor _http;
    public CartStore(IHttpContextAccessor http) => _http = http;

    public sealed class Cart
    {
        public int? HubId { get; set; }
        public Dictionary<int, int> Lines { get; set; } = new();
        public int Count => Lines.Values.Sum();
    }

    public Cart Get()
    {
        var json = _http.HttpContext!.Session.GetString(Key);
        return json is null ? new Cart() : JsonSerializer.Deserialize<Cart>(json) ?? new Cart();
    }

    public void Save(Cart cart) => _http.HttpContext!.Session.SetString(Key, JsonSerializer.Serialize(cart));
    public void Clear() => _http.HttpContext!.Session.Remove(Key);

    public List<CartLine> ToLines(Cart cart) => cart.Lines.Select(kv => new CartLine(kv.Key, kv.Value)).ToList();
}

/// <summary>NFR3: English / Vietnamese labels, chosen with the language switch (cookie "lang").</summary>
public sealed class UiText
{
    private readonly bool _vi;
    public UiText(IHttpContextAccessor http) => _vi = http.HttpContext?.Request.Cookies["lang"] == "vi";
    public bool IsVietnamese => _vi;

    private static readonly Dictionary<string, string> Vi = new()
    {
        ["Hubs"] = "Bếp trung tâm", ["Cart"] = "Giỏ hàng", ["MyOrders"] = "Đơn của tôi", ["Login"] = "Đăng nhập",
        ["Logout"] = "Đăng xuất", ["Register"] = "Đăng ký", ["Kitchen"] = "Bếp", ["Deliveries"] = "Giao hàng",
        ["Admin"] = "Quản trị", ["Brands"] = "Thương hiệu", ["MenuItems"] = "Món ăn", ["Vouchers"] = "Voucher",
        ["Reports"] = "Báo cáo", ["Revenue"] = "Doanh thu", ["HubUtilization"] = "Hiệu suất bếp",
        ["ChooseHub"] = "Chọn bếp gần bạn", ["Load"] = "Tải", ["ViewMenu"] = "Xem thực đơn", ["AddToCart"] = "Thêm vào giỏ",
        ["Checkout"] = "Thanh toán", ["Subtotal"] = "Tiền món (S)", ["QuietDiscount"] = "Giảm giá bếp vắng (Q)",
        ["VoucherDiscount"] = "Voucher (V)", ["FoodTotal"] = "Tiền món sau giảm (F)", ["DeliveryFee"] = "Phí giao hàng (D)",
        ["RushSurcharge"] = "Phụ thu giờ cao điểm (R)", ["RainSurcharge"] = "Phụ thu mưa lớn (R2)", ["Total"] = "Tổng cộng",
        ["PlaceOrder"] = "Đặt hàng", ["Status"] = "Trạng thái", ["Cancel"] = "Hủy đơn", ["Edit"] = "Sửa đơn",
        ["Details"] = "Chi tiết", ["Save"] = "Lưu", ["Create"] = "Tạo mới", ["Delete"] = "Xóa", ["Back"] = "Quay lại",
        ["Address"] = "Địa chỉ giao hàng", ["Distance"] = "Khoảng cách (km)", ["PaymentMethod"] = "Phương thức thanh toán",
        ["Review"] = "Xem giá", ["Quantity"] = "Số lượng", ["Price"] = "Giá", ["Free"] = "Miễn phí",
        ["Timeline"] = "Lịch sử trạng thái", ["EmptyCart"] = "Giỏ hàng trống", ["Home"] = "Trang chủ",
    };

    public string this[string key] => _vi && Vi.TryGetValue(key, out var v) ? v : English(key);

    private static string English(string key) => key switch
    {
        "MyOrders" => "My orders", "MenuItems" => "Menu items", "HubUtilization" => "Hub utilization",
        "ChooseHub" => "Choose a kitchen near you", "ViewMenu" => "View menu", "AddToCart" => "Add to cart",
        "Subtotal" => "Item subtotal (S)", "QuietDiscount" => "Quiet Kitchen discount (Q)", "VoucherDiscount" => "Voucher (V)",
        "FoodTotal" => "Food total (F)", "DeliveryFee" => "Delivery fee (D)", "RushSurcharge" => "Rush-hour surcharge (R)",
        "RainSurcharge" => "Heavy-rain surcharge (R2)", "PlaceOrder" => "Place order", "Address" => "Delivery address",
        "Distance" => "Distance (km)", "PaymentMethod" => "Payment method", "Review" => "Review price",
        "Timeline" => "Status history", "EmptyCart" => "Your cart is empty", "Deliveries" => "Deliveries",
        _ => key
    };
}

public static class Format
{
    public static string Vnd(decimal amount) => $"{amount:N0} ₫";
    public static string Label(this OrderStatus s) => s == OrderStatus.OutForDelivery ? "Out for Delivery" : s.ToString();
    public static string Badge(this OrderStatus s) => s switch
    {
        OrderStatus.Placed => "bg-secondary", OrderStatus.Confirmed => "bg-info text-dark", OrderStatus.Preparing => "bg-warning text-dark",
        OrderStatus.Ready => "bg-primary", OrderStatus.OutForDelivery => "bg-primary", OrderStatus.Delivered => "bg-success",
        OrderStatus.Cancelled => "bg-dark", _ => "bg-danger"
    };
    public static string LoadBadge(decimal pct) => pct >= 90 ? "bg-danger" : pct < 30 ? "bg-success" : "bg-warning text-dark";
}
