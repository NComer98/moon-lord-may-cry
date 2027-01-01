#nullable enable

using System;

namespace MoonLordMayCry.Core.Abstractions;

/// <summary>
/// Pure deterministic 64-bit PRNG (SplitMix64) independent of System.Random implementation details.
/// </summary>
public sealed class SeededRandomSource : IRandomSource
{
    private ulong _state;

    public SeededRandomSource(ulong seed)
    {
        _state = seed;
    }

    public ulong NextUInt64()
    {
        unchecked
        {
            ulong z = (_state += 0x9E3779B97F4A7C15UL);
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }

    public int NextInt(int minInclusive, int maxExclusive)
    {
        if (minInclusive >= maxExclusive)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maxExclusive),
                maxExclusive,
                $"maxExclusive ({maxExclusive}) must be greater than minInclusive ({minInclusive}).");
        }

        unchecked
        {
            ulong range = (ulong)((long)maxExclusive - (long)minInclusive);
            ulong threshold = (0UL - range) % range;
            ulong value;
            do
            {
                value = NextUInt64();
            } while (value < threshold);

            return (int)((long)minInclusive + (long)(value % range));
        }
    }

    public float NextFloat()
    {
        uint top24 = (uint)(NextUInt64() >> 40);
        return top24 * (1.0f / 16777216.0f);
    }
}
