#nullable enable

using System;
using System.IO;
using System.Text.Json;

namespace MoonLordMayCry.Sim;

/// <summary>
/// Per-column comparison tolerances for golden/snapshot trace verification (docs/TESTING.md §3).
/// </summary>
public sealed record TraceTolerance(
    float PositionTolerancePx = 0.5f,
    float VelocityTolerancePxPerTick = 0.05f,
    int StateTickTolerance = 1,
    int MaxDiffRowsToReport = 10)
{
    public static TraceTolerance Default { get; } = new();

    public static TraceTolerance FromMetaJsonFile(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        return FromMetaJson(File.ReadAllText(path));
    }

    public static TraceTolerance FromMetaJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        using JsonDocument doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("tolerances", out JsonElement tolerances))
        {
            return Default;
        }

        float positionPx = tolerances.TryGetProperty("positionPx", out JsonElement posEl)
            ? posEl.GetSingle()
            : Default.PositionTolerancePx;

        float velocityPxPerTick = tolerances.TryGetProperty("velocityPxPerTick", out JsonElement velEl)
            ? velEl.GetSingle()
            : Default.VelocityTolerancePxPerTick;

        int stateTick = tolerances.TryGetProperty("stateTick", out JsonElement stateEl)
            ? stateEl.GetInt32()
            : Default.StateTickTolerance;

        return new TraceTolerance(positionPx, velocityPxPerTick, stateTick, Default.MaxDiffRowsToReport);
    }
}
