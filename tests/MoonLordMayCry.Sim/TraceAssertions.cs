#nullable enable

using System;
using System.Globalization;
using System.Linq;

namespace MoonLordMayCry.Sim;

public sealed class TraceAssertionException : Exception
{
    public TraceAssertionException(string message)
        : base(message)
    {
    }
}

public sealed class TraceAssertions
{
    private readonly Trace _actual;

    public TraceAssertions(Trace actual)
    {
        ArgumentNullException.ThrowIfNull(actual);
        _actual = actual;
    }

    public TraceAssertions MatchGoldenTrace(Trace expected, TraceTolerance? tolerance = null)
    {
        ArgumentNullException.ThrowIfNull(expected);
        TraceComparisonResult result = TraceComparer.Compare(expected, _actual, tolerance);
        if (!result.IsMatch)
        {
            throw new TraceAssertionException(result.FormattedReport);
        }

        return this;
    }
}

public sealed class EntityTraceAssertions
{
    private readonly EntityTrace _entityTrace;

    public EntityTraceAssertions(EntityTrace entityTrace)
    {
        ArgumentNullException.ThrowIfNull(entityTrace);
        _entityTrace = entityTrace;
    }

    public EntityTraceAssertions StayOnGround()
    {
        EnsureHasRows();

        TraceRow? firstOffGround = _entityTrace.Rows.FirstOrDefault(r => !r.OnGround);
        if (firstOffGround is not null)
        {
            throw new TraceAssertionException(
                $"Expected entity '{_entityTrace.EntityId}' to stay on ground for all ticks, " +
                $"but it was airborne at tick {firstOffGround.Tick} (y={firstOffGround.Y.ToString("F4", CultureInfo.InvariantCulture)}, vy={firstOffGround.Vy.ToString("F4", CultureInfo.InvariantCulture)}).");
        }

        return this;
    }

    public EntityTraceAssertions BeAirborneBetween(int startTickInclusive, int endTickInclusive)
    {
        EnsureHasRows();

        if (startTickInclusive > endTickInclusive)
        {
            throw new ArgumentOutOfRangeException(
                nameof(endTickInclusive),
                endTickInclusive,
                $"endTickInclusive ({endTickInclusive}) must be >= startTickInclusive ({startTickInclusive}).");
        }

        for (int tick = startTickInclusive; tick <= endTickInclusive; tick++)
        {
            TraceRow? row = _entityTrace.Rows.FirstOrDefault(r => r.Tick == tick);
            if (row is null)
            {
                throw new TraceAssertionException(
                    $"Expected entity '{_entityTrace.EntityId}' to be airborne at tick {tick}, but no trace row exists for that tick.");
            }

            if (row.OnGround)
            {
                throw new TraceAssertionException(
                    $"Expected entity '{_entityTrace.EntityId}' to be airborne between ticks [{startTickInclusive}, {endTickInclusive}], " +
                    $"but it was onGround=true at tick {tick} (y={row.Y.ToString("F4", CultureInfo.InvariantCulture)}, vy={row.Vy.ToString("F4", CultureInfo.InvariantCulture)}).");
            }
        }

        return this;
    }

    public EntityTraceAssertions ReachApexHeightAtLeastPx(float heightAboveStartPx)
    {
        EnsureHasRows();

        float startY = _entityTrace.Rows[0].Y;
        float minY = _entityTrace.Rows.Min(r => r.Y);
        float achievedHeightPx = startY - minY; // +Y is down

        if (achievedHeightPx < heightAboveStartPx)
        {
            throw new TraceAssertionException(
                $"Expected entity '{_entityTrace.EntityId}' to reach an apex at least {heightAboveStartPx.ToString("F4", CultureInfo.InvariantCulture)} px above start " +
                $"(startY={startY.ToString("F4", CultureInfo.InvariantCulture)}), but max height was {achievedHeightPx.ToString("F4", CultureInfo.InvariantCulture)} px " +
                $"(minY={minY.ToString("F4", CultureInfo.InvariantCulture)}).");
        }

        return this;
    }

    public EntityTraceAssertions MatchGoldenTrace(Trace expected, TraceTolerance? tolerance = null)
    {
        ArgumentNullException.ThrowIfNull(expected);

        var expectedForEntity = new Trace(expected.Of(_entityTrace.EntityId).Rows);
        var actualForEntity = new Trace(_entityTrace.Rows);

        TraceComparisonResult result = TraceComparer.Compare(expectedForEntity, actualForEntity, tolerance);
        if (!result.IsMatch)
        {
            throw new TraceAssertionException(result.FormattedReport);
        }

        return this;
    }

    private void EnsureHasRows()
    {
        if (_entityTrace.Rows.Count == 0)
        {
            throw new TraceAssertionException(
                $"Trace contains no rows for entity '{_entityTrace.EntityId}'.");
        }
    }
}
