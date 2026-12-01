using System.Diagnostics;
using SaigonBite.Core.Abstractions;
using SaigonBite.Core.Hubs;
using SaigonBite.Core.Pricing;
using SaigonBite.Tests.Fakes;

namespace SaigonBite.Tests;

/// <summary>UC3 tests FR36, FR37 (Trịnh Đức Long).</summary>
public class HubExtraTests
{
    [Fact(DisplayName = "H-07 FR36 a soft-deleted hub is hidden from customers but kept in storage")]
    public void SoftDeletedHubHidden()
    {
        var w = new TestWorld();
        var hub = w.Hubs.Create(new HubInput("Thu Duc Hub", "1 Vo Van Ngan", "Thu Duc", 8, new(8, 0, 0), new(22, 0, 0)));
        w.Hubs.SoftDelete(hub.Id);
        Assert.DoesNotContain(w.Hubs.ListForCustomers(), x => x.Hub.Id == hub.Id);
        Assert.Contains(w.Store.Hubs, h => h.Id == hub.Id && h.IsDeleted);
    }

    [Fact(DisplayName = "H-08 FR37/FR32 kitchen load view shows active orders over capacity")]
    public void KitchenLoadView()
    {
        var w = new TestWorld();
        w.SetActiveOrders(w.Hub1.Id, 4);
        var load = w.Hubs.GetLoad(w.Hub1.Id);
        Assert.Equal(4, load.ActiveOrders);
        Assert.Equal(10, load.Capacity);
        Assert.Equal(40m, load.Percent);
    }
}
