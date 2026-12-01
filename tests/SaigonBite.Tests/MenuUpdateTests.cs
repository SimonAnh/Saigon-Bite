using System.Diagnostics;
using SaigonBite.Core.Abstractions;
using SaigonBite.Core.Hubs;
using SaigonBite.Core.Pricing;
using SaigonBite.Tests.Fakes;

namespace SaigonBite.Tests;

/// <summary>UC2 update tests FR19, FR24 (Võ Thị Mỹ Duyên).</summary>
public class MenuUpdateTests
{
    [Fact(DisplayName = "M-07 FR19 updating a brand keeps the name unique")]
    public void UpdateBrandUnique()
    {
        var w = new TestWorld();
        w.Menu.UpdateBrand(w.GreenBowl.Id, "Green Bowl Saigon", "Salads", true);
        Assert.Equal("Green Bowl Saigon", w.Menu.GetBrand(w.GreenBowl.Id).Name);
        Assert.Equal("FR17", Assert.Throws<BusinessRuleException>(() => w.Menu.UpdateBrand(w.GreenBowl.Id, "PHO EXPRESS", "", true)).RuleId);
    }

    [Fact(DisplayName = "M-08 FR24 a price change does not alter existing orders (BR17)")]
    public void UpdateItemPrice()
    {
        var w = new TestWorld();
        var o = w.Place(w.Local, "COD");
        w.Menu.UpdateItem(w.PhoBo.Id, "Pho bo", "noodles", 70_000m);
        Assert.Equal(70_000m, w.Menu.GetItem(w.PhoBo.Id).Price);
        Assert.Equal(50_000m, w.Orders.Get(o.Id).Lines.Single().UnitPrice);
    }
}
