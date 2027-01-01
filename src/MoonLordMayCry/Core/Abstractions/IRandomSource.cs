#nullable enable

namespace MoonLordMayCry.Core.Abstractions;

public interface IRandomSource
{
    ulong NextUInt64();

    int NextInt(int minInclusive, int maxExclusive);

    float NextFloat();
}
