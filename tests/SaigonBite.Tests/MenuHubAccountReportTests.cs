using SaigonBite.Core.Abstractions;
using SaigonBite.Core.Accounts;
using SaigonBite.Core.Domain;
using SaigonBite.Core.Hubs;
using SaigonBite.Tests.Fakes;

namespace SaigonBite.Tests;

/// <summary>UC2 menu tests (M-xx).</summary>
public class MenuServiceTests
{
    [Fact(DisplayName = "M-01 FR17 duplicate brand name is rejected (case-insensitive)")]
    public void DuplicateBrand()
    {
        var w = new TestWorld();
        Assert.Equal("FR17", Assert.Throws<BusinessRuleException>(() => w.Menu.CreateBrand("pho express", "")).RuleId);
    }

    [Theory]
    [InlineData("M-02", 0, false)]        // boundary: price must be > 0
    [InlineData("M-03", 1, true)]
    [InlineData("M-04", -5_000, false)]
    public void ItemPrice(string id, int price, bool valid)
    {
        _ = id;
        var w = new TestWorld();
        if (valid) Assert.Equal(price, w.Menu.CreateItem(w.Pho.Id, "Tra da", "drinks", price).Price);
        else Assert.Equal("FR22", Assert.Throws<BusinessRuleException>(() => w.Menu.CreateItem(w.Pho.Id, "Tra da", "drinks", price)).RuleId);
    }

    [Fact(DisplayName = "M-05 FR25/NFR8 soft-deleted item keeps old orders intact")]
    public void SoftDeleteKeepsHistory()
    {
        var w = new TestWorld();
        var o = w.Place(w.Local, "COD");
        w.Menu.DeleteItem(w.PhoBo.Id);
        Assert.True(w.Store.Items.Single(i => i.Id == w.PhoBo.Id).IsDeleted);       // row still there
        Assert.Equal("Pho bo", w.Orders.Get(o.Id).Lines.Single().ItemName);
        Assert.DoesNotContain(w.Menu.GetOrderableItems(w.Hub1.Id), i => i.Id == w.PhoBo.Id);
    }

    [Fact(DisplayName = "M-06 FR27/FR28 orderable items: available, active brand operated by the hub")]
    public void OrderableItems()
    {
        var w = new TestWorld();
        w.Menu.SetAvailability(w.PhoGa.Id, false);
        var items = w.Menu.GetOrderableItems(w.Hub1.Id).Select(i => i.Id).ToList();
        Assert.Equal(new[] { w.PhoBo.Id }, items);                 // PhoGa unavailable, Salad wrong brand
    }
}

/// <summary>UC3 hub tests (H-xx).</summary>
public class HubServiceTests
{
    [Theory]
    [InlineData("H-01", 0, false)]        // capacity boundary 0 / 1
    [InlineData("H-02", 1, true)]
    public void Capacity(string id, int capacity, bool valid)
    {
        _ = id;
        var w = new TestWorld();
        var input = new HubInput("Thu Duc Hub", "1 Vo Van Ngan", "Thu Duc", capacity, new(8, 0, 0), new(22, 0, 0));
        if (valid) Assert.Equal(capacity, w.Hubs.Create(input).Capacity);
        else Assert.Equal("FR30", Assert.Throws<BusinessRuleException>(() => w.Hubs.Create(input)).RuleId);
    }

    [Fact(DisplayName = "H-03 A-10 a hub with open orders cannot be deleted")]
    public void DeleteBlocked()
    {
        var w = new TestWorld();
        w.Place(w.Local, "COD");
        Assert.Equal("A-10", Assert.Throws<BusinessRuleException>(() => w.Hubs.SoftDelete(w.Hub1.Id)).RuleId);
    }

    [Fact(DisplayName = "H-04 FR32 load counts only Confirmed and Preparing orders")]
    public void LoadCountsActiveOnly()
    {
        var w = new TestWorld();
        w.Place(w.Local, "COD");                                   // Placed: not counted (BR8)
        w.SetActiveOrders(w.Hub1.Id, 3);
        Assert.Equal(30m, w.Hubs.GetLoad(w.Hub1.Id).Percent);
    }

    [Fact(DisplayName = "H-05 A-09 lowering capacity below active orders returns a warning")]
    public void CapacityWarning()
    {
        var w = new TestWorld();
        w.SetActiveOrders(w.Hub1.Id, 4);
        var warning = w.Hubs.Update(w.Hub1.Id, new HubInput("District 1 Hub", "12 Le Loi", "District 1", 3, new(8, 0, 0), new(23, 0, 0)));
        Assert.NotNull(warning);
        Assert.True(w.Hubs.GetLoad(w.Hub1.Id).IsProtected);
    }

    [Fact(DisplayName = "H-06 BR12 a deleted brand cannot be assigned to a hub")]
    public void AssignDeletedBrand()
    {
        var w = new TestWorld();
        w.Menu.DeleteBrand(w.GreenBowl.Id);
        Assert.Equal("BR12", Assert.Throws<BusinessRuleException>(() => w.Hubs.AssignBrand(w.Hub1.Id, w.GreenBowl.Id)).RuleId);
    }
}

/// <summary>BR18 registration tests (U-xx).</summary>
public class AccountServiceTests
{
    [Theory]
    [InlineData("U-01", "0901234567", true)]
    [InlineData("U-02", "0312345678", true)]
    [InlineData("U-03", "0112345678", false)]   // prefix 01 not allowed
    [InlineData("U-04", "090123456", false)]    // 9 digits
    [InlineData("U-05", "09012345678", false)]  // 11 digits
    public void Phone(string id, string phone, bool valid)
    {
        _ = id;
        Assert.Equal(valid, AccountService.IsValidVietnamesePhone(phone));
    }

    [Theory]
    [InlineData("U-06", "AB1234", true)]        // 6 characters
    [InlineData("U-07", "AB123", false)]        // 5
    [InlineData("U-08", "AB1234567", true)]     // 9
    [InlineData("U-09", "AB12345678", false)]   // 10
    [InlineData("U-10", "AB-1234", false)]      // symbol
    public void Passport(string id, string passport, bool valid)
    {
        _ = id;
        Assert.Equal(valid, AccountService.IsValidPassport(passport));
    }

    [Theory]
    [InlineData("U-11", 7, false)]
    [InlineData("U-12", 8, true)]
    public void PasswordLength(string id, int length, bool valid)
    {
        _ = id;
        var pw = new string('a', length);
        if (valid) AccountService.ValidatePassword(pw);
        else Assert.Throws<BusinessRuleException>(() => AccountService.ValidatePassword(pw));
    }

    [Fact(DisplayName = "U-13 BR18 register, verify code, then log in; password stored hashed")]
    public void RegisterAndLogin()
    {
        var w = new TestWorld();
        var r = w.Accounts.RegisterLocal("0987654321", "Minh Anh", "secret123");
        Assert.Null(w.Accounts.Login("0987654321", "secret123"));            // not verified yet
        w.Accounts.Verify(r.User.Id, r.VerificationCode);
        Assert.NotNull(w.Accounts.Login("0987654321", "secret123"));
        Assert.NotEqual("secret123", r.User.PasswordHash);
    }

    [Fact(DisplayName = "U-14 BR18 duplicate passport is rejected")]
    public void DuplicatePassport()
    {
        var w = new TestWorld();
        w.Accounts.RegisterTourist("B1234567", "UK", "emma.hall@example.com", "Emma", "password1");
        Assert.Throws<BusinessRuleException>(() =>
            w.Accounts.RegisterTourist("b1234567", "UK", "other@example.com", "Other", "password1"));
    }
}

/// <summary>Report tests (R-xx).</summary>
public class ReportServiceTests
{
    [Fact(DisplayName = "R-01 FR15 Revenue report excludes Cancelled and Failed orders")]
    public void RevenueExcludesCancelledAndFailed()
    {
        var w = new TestWorld();
        var kept = w.Place(w.Local, "MOMO");
        var cancelled = w.Place(w.Local, "MOMO");
        w.Orders.Cancel(cancelled.Id, w.CustomerActor(w.Local));
        var failed = w.Place(w.Tourist, "PAYPAL");
        w.ToOutForDelivery(failed);
        w.Orders.ChangeStatus(failed.Id, OrderStatus.Failed, w.ShipperActor);

        var r = w.Reports.Revenue(TestWorld.QuietAfternoon.Date, TestWorld.QuietAfternoon.Date);
        Assert.Equal(1, r.OrderCount);
        Assert.Equal(kept.Total, r.TotalRevenue);
        Assert.Equal("MOMO", r.ByPaymentMethod.Single().Key);
        Assert.Equal(200_000m, r.ByCategory.Single(c => c.Key == "noodles").Amount);
    }

    [Fact(DisplayName = "R-02 FR38 Hub Utilization: prep time Confirmed->Ready and Quiet Kitchen count")]
    public void HubUtilization()
    {
        var w = new TestWorld();
        var o = w.Place(w.Local, "COD");                           // 0% load -> quiet discount granted
        w.Orders.ChangeStatus(o.Id, OrderStatus.Confirmed, w.Kitchen);
        w.Clock.Now = w.Clock.Now.AddMinutes(18);
        w.Orders.ChangeStatus(o.Id, OrderStatus.Preparing, w.Kitchen);
        w.Orders.ChangeStatus(o.Id, OrderStatus.Ready, w.Kitchen);
        var row = w.Reports.HubUtilization().Single();
        Assert.Equal(18.0, row.AvgPrepMinutes);
        Assert.Equal(1, row.QuietDiscounts);
        Assert.Equal(1, row.OrdersHandled);
    }
}
