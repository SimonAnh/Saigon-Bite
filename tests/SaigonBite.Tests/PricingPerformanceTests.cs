using System.Diagnostics;
using SaigonBite.Core.Abstractions;
using SaigonBite.Core.Hubs;
using SaigonBite.Core.Pricing;
using SaigonBite.Tests.Fakes;

namespace SaigonBite.Tests;

/// <summary>NFR1 performance test (UC1, Trần Hoàng Anh).</summary>
public class PricingPerformanceTests
{
    [Fact(DisplayName = "P-01 NFR1 price for a 30-line order is calculated in under 1.5 s")]
    public void PricingPerformance()
    {
        var engine = new PricingEngine();
        var lines = Enumerable.Range(1, 30).Select(i => new PriceLine(10_000 + i * 1_000, 20)).ToList();
        var input = new PricingInput(lines, 7.9m, new DateTime(2026, 11, 17, 18, 0, 0), 10m, true);
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < 1_000; i++) engine.Calculate(input);        // 1,000 runs
        sw.Stop();
        Assert.True(sw.Elapsed.TotalMilliseconds / 1_000 < 1_500, $"Average {sw.Elapsed.TotalMilliseconds / 1_000} ms");
    }
}
