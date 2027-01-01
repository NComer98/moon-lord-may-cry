#nullable enable

using System;
using MoonLordMayCry.Core.Abstractions;
using Xunit;

namespace MoonLordMayCry.Core.Tests;

public sealed class TickTests
{
    [Fact]
    public void Constants_MatchTerrariaFixedTickAndTileScale()
    {
        Assert.Equal(60, Tick.TicksPerSecond);
        Assert.Equal(16, Tick.PxPerTile);
    }

    [Theory]
    [InlineData(0.0f, 0)]
    [InlineData(0.5f, 30)]
    [InlineData(1.0f, 60)]
    [InlineData(0.25f, 15)]
    public void SecondsToTicks_FiniteValues_ReturnsExpectedTickCount(float seconds, int expectedTicks)
    {
        Assert.Equal(expectedTicks, Tick.SecondsToTicks(seconds));
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void SecondsToTicks_NonFiniteValues_ThrowsArgumentOutOfRangeException(float seconds)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Tick.SecondsToTicks(seconds));
    }

    [Theory]
    [InlineData(0.0f, 0.0f)]
    [InlineData(1.0f, 16.0f)]
    [InlineData(4.5f, 72.0f)]
    public void TilesToPx_FiniteValues_ReturnsExpectedPixels(float tiles, float expectedPx)
    {
        Assert.Equal(expectedPx, Tick.TilesToPx(tiles));
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void TilesToPx_NonFiniteValues_ThrowsArgumentOutOfRangeException(float tiles)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Tick.TilesToPx(tiles));
    }
}
