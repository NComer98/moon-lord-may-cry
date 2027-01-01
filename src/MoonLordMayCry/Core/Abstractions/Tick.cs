#nullable enable

using System;

namespace MoonLordMayCry.Core.Abstractions;

public static class Tick
{
    public const int TicksPerSecond = 60;
    public const int PxPerTile = 16;

    public static int SecondsToTicks(float seconds)
    {
        if (!float.IsFinite(seconds))
        {
            throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "Duration in seconds must be finite.");
        }

        return (int)MathF.Round(seconds * TicksPerSecond, MidpointRounding.AwayFromZero);
    }

    public static float TilesToPx(float tiles)
    {
        if (!float.IsFinite(tiles))
        {
            throw new ArgumentOutOfRangeException(nameof(tiles), tiles, "Distance in tiles must be finite.");
        }

        return tiles * PxPerTile;
    }
}
