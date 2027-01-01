#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace MoonLordMayCry.Sim;

public sealed record TraceDiffEntry(
    int Tick,
    string Entity,
    string Column,
    string Expected,
    string Actual,
    string Delta);

public sealed record TraceComparisonResult(
    bool IsMatch,
    int? FirstDivergingTick,
    IReadOnlyList<TraceDiffEntry> Diffs,
    string FormattedReport);

public static class TraceComparer
{
    public static TraceComparisonResult Compare(
        Trace expected,
        Trace actual,
        TraceTolerance? tolerance = null)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(actual);

        TraceTolerance tol = tolerance ?? TraceTolerance.Default;

        var expectedByKey = expected.Rows.ToDictionary(r => (r.Tick, r.Entity));
        var actualByKey = actual.Rows.ToDictionary(r => (r.Tick, r.Entity));

        var actualByEntity = actual.Rows
            .GroupBy(r => r.Entity, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.ToDictionary(r => r.Tick), StringComparer.Ordinal);

        var allKeys = expectedByKey.Keys
            .Union(actualByKey.Keys)
            .OrderBy(k => k.Tick)
            .ThenBy(k => k.Entity, StringComparer.Ordinal)
            .ToList();

        var diffs = new List<TraceDiffEntry>();

        foreach (var key in allKeys)
        {
            bool hasExpected = expectedByKey.TryGetValue(key, out TraceRow? exp);
            bool hasActual = actualByKey.TryGetValue(key, out TraceRow? act);

            if (hasExpected && !hasActual)
            {
                diffs.Add(new TraceDiffEntry(key.Tick, key.Entity, "row", "present", "<missing>", "missing"));
                continue;
            }

            if (!hasExpected && hasActual)
            {
                diffs.Add(new TraceDiffEntry(key.Tick, key.Entity, "row", "<missing>", "present", "extra"));
                continue;
            }

            TraceRow e = exp!;
            TraceRow a = act!;

            CompareFloat(diffs, e.Tick, e.Entity, "x", e.X, a.X, tol.PositionTolerancePx);
            CompareFloat(diffs, e.Tick, e.Entity, "y", e.Y, a.Y, tol.PositionTolerancePx);
            CompareFloat(diffs, e.Tick, e.Entity, "vx", e.Vx, a.Vx, tol.VelocityTolerancePxPerTick);
            CompareFloat(diffs, e.Tick, e.Entity, "vy", e.Vy, a.Vy, tol.VelocityTolerancePxPerTick);

            if (e.OnGround != a.OnGround &&
                !MatchesWithinTickWindow(actualByEntity, e.Entity, e.Tick, tol.StateTickTolerance, row => row.OnGround == e.OnGround))
            {
                diffs.Add(new TraceDiffEntry(
                    e.Tick,
                    e.Entity,
                    "onGround",
                    e.OnGround ? "1" : "0",
                    a.OnGround ? "1" : "0",
                    "mismatch"));
            }

            if (!string.Equals(e.State, a.State, StringComparison.Ordinal) &&
                !MatchesWithinTickWindow(actualByEntity, e.Entity, e.Tick, tol.StateTickTolerance, row => string.Equals(row.State, e.State, StringComparison.Ordinal)))
            {
                diffs.Add(new TraceDiffEntry(e.Tick, e.Entity, "state", e.State, a.State, "mismatch"));
            }

            if (!string.Equals(e.Flags, a.Flags, StringComparison.Ordinal))
            {
                diffs.Add(new TraceDiffEntry(
                    e.Tick,
                    e.Entity,
                    "flags",
                    string.IsNullOrEmpty(e.Flags) ? "<none>" : e.Flags,
                    string.IsNullOrEmpty(a.Flags) ? "<none>" : a.Flags,
                    "mismatch"));
            }
        }

        if (diffs.Count == 0)
        {
            return new TraceComparisonResult(true, null, diffs, "Trace comparison matched within tolerance.");
        }

        int firstTick = diffs.Min(d => d.Tick);
        string report = FormatReport(diffs, firstTick, tol);
        return new TraceComparisonResult(false, firstTick, diffs, report);
    }

    private static void CompareFloat(
        List<TraceDiffEntry> diffs,
        int tick,
        string entity,
        string column,
        float expected,
        float actual,
        float tolerance)
    {
        float delta = actual - expected;
        if (!(MathF.Abs(delta) <= tolerance))
        {
            diffs.Add(new TraceDiffEntry(
                tick,
                entity,
                column,
                expected.ToString("F4", CultureInfo.InvariantCulture),
                actual.ToString("F4", CultureInfo.InvariantCulture),
                delta.ToString("+0.0000;-0.0000;0.0000", CultureInfo.InvariantCulture)));
        }
    }

    private static bool MatchesWithinTickWindow(
        Dictionary<string, Dictionary<int, TraceRow>> actualByEntity,
        string entity,
        int tick,
        int tickTolerance,
        Func<TraceRow, bool> predicate)
    {
        if (tickTolerance <= 0 || !actualByEntity.TryGetValue(entity, out var rowsByTick))
        {
            return false;
        }

        for (int t = tick - tickTolerance; t <= tick + tickTolerance; t++)
        {
            if (rowsByTick.TryGetValue(t, out TraceRow? nearby) && predicate(nearby))
            {
                return true;
            }
        }

        return false;
    }

    private static string FormatReport(List<TraceDiffEntry> diffs, int firstTick, TraceTolerance tol)
    {
        var sb = new StringBuilder();
        sb.Append("Trace mismatch detected (first diverging tick: ")
            .Append(firstTick.ToString(CultureInfo.InvariantCulture))
            .Append(", total diffs: ")
            .Append(diffs.Count.ToString(CultureInfo.InvariantCulture))
            .Append(").")
            .Append('\n');
        sb.Append("Tolerances: pos=±")
            .Append(tol.PositionTolerancePx.ToString("F4", CultureInfo.InvariantCulture))
            .Append(" px, vel=±")
            .Append(tol.VelocityTolerancePxPerTick.ToString("F4", CultureInfo.InvariantCulture))
            .Append(" px/tick, stateTick=±")
            .Append(tol.StateTickTolerance.ToString(CultureInfo.InvariantCulture))
            .Append('\n');
        sb.Append("tick | entity | column | expected | actual | delta").Append('\n');
        sb.Append("---- | ------ | ------ | -------- | ------ | -----").Append('\n');

        int shown = Math.Min(diffs.Count, Math.Max(1, tol.MaxDiffRowsToReport));
        for (int i = 0; i < shown; i++)
        {
            TraceDiffEntry d = diffs[i];
            sb.Append(d.Tick.ToString(CultureInfo.InvariantCulture)).Append(" | ")
                .Append(d.Entity).Append(" | ")
                .Append(d.Column).Append(" | ")
                .Append(d.Expected).Append(" | ")
                .Append(d.Actual).Append(" | ")
                .Append(d.Delta)
                .Append('\n');
        }

        if (diffs.Count > shown)
        {
            sb.Append("... and ")
                .Append((diffs.Count - shown).ToString(CultureInfo.InvariantCulture))
                .Append(" more diff(s).")
                .Append('\n');
        }

        return sb.ToString();
    }
}
