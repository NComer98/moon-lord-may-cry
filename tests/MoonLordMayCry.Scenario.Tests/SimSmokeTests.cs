#nullable enable

using MoonLordMayCry.Core.Abstractions;
using MoonLordMayCry.Sim;
using Xunit;

namespace MoonLordMayCry.Scenario.Tests;

public sealed class SimSmokeTests
{
    [Fact]
    public void SimMarker_SharesTickRateWithCore()
    {
        Assert.Equal(Tick.TicksPerSecond, SimMarker.TicksPerSecond);
    }
}
