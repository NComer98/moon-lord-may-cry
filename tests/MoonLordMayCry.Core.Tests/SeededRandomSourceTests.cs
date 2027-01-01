#nullable enable

using System;
using MoonLordMayCry.Core.Abstractions;
using Xunit;

namespace MoonLordMayCry.Core.Tests;

public sealed class SeededRandomSourceTests
{
    [Fact]
    public void SameSeed_ProducesIdenticalSequences()
    {
        var rngA = new SeededRandomSource(0x1234_5678_9ABC_DEF0UL);
        var rngB = new SeededRandomSource(0x1234_5678_9ABC_DEF0UL);

        for (int i = 0; i < 64; i++)
        {
            Assert.Equal(rngA.NextUInt64(), rngB.NextUInt64());
            Assert.Equal(rngA.NextInt(-20, 50), rngB.NextInt(-20, 50));
            Assert.Equal(rngA.NextFloat(), rngB.NextFloat());
        }
    }

    [Fact]
    public void DistinctSeeds_ProduceDistinctSequences()
    {
        var rngA = new SeededRandomSource(1UL);
        var rngB = new SeededRandomSource(2UL);

        bool anyDifferent = false;
        for (int i = 0; i < 8; i++)
        {
            if (rngA.NextUInt64() != rngB.NextUInt64())
            {
                anyDifferent = true;
                break;
            }
        }

        Assert.True(anyDifferent, "Expected distinct seeds to produce different sequences.");
    }

    [Fact]
    public void NextInt_RespectsMinInclusiveMaxExclusiveBounds()
    {
        var rng = new SeededRandomSource(42UL);

        for (int i = 0; i < 500; i++)
        {
            int value = rng.NextInt(-5, 7);
            Assert.InRange(value, -5, 6);
        }

        Assert.Equal(9, rng.NextInt(9, 10));
    }

    [Theory]
    [InlineData(5, 5)]
    [InlineData(10, 3)]
    public void NextInt_InvalidBounds_ThrowsArgumentOutOfRangeException(int minInclusive, int maxExclusive)
    {
        var rng = new SeededRandomSource(42UL);
        Assert.Throws<ArgumentOutOfRangeException>(() => rng.NextInt(minInclusive, maxExclusive));
    }

    [Fact]
    public void NextFloat_ReturnsValuesInUnitHalfOpenInterval()
    {
        var rng = new SeededRandomSource(999UL);

        for (int i = 0; i < 1000; i++)
        {
            float value = rng.NextFloat();
            Assert.True(value >= 0.0f && value < 1.0f, $"NextFloat() returned out-of-range value {value}.");
        }
    }
}
