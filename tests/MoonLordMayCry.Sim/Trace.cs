#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace MoonLordMayCry.Sim;

public sealed class Trace
{
    public Trace(IEnumerable<TraceRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        Rows = rows.ToList();
    }

    public IReadOnlyList<TraceRow> Rows { get; }

    public EntityTrace Of(SimBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return Of(body.Id);
    }

    public EntityTrace Of(string entityId)
    {
        if (string.IsNullOrEmpty(entityId))
        {
            throw new ArgumentException("Entity ID must be non-empty.", nameof(entityId));
        }

        var entityRows = Rows
            .Where(row => string.Equals(row.Entity, entityId, StringComparison.Ordinal))
            .OrderBy(row => row.Tick)
            .ToList();

        return new EntityTrace(entityId, entityRows);
    }

    public string ToCsv() => TraceCsvSerializer.Write(this);

    public TraceAssertions Should() => new(this);
}

public sealed class EntityTrace
{
    public EntityTrace(string entityId, IReadOnlyList<TraceRow> rows)
    {
        EntityId = entityId;
        Rows = rows;
    }

    public string EntityId { get; }

    public IReadOnlyList<TraceRow> Rows { get; }

    public TraceRow AtTick(int tick) =>
        Rows.FirstOrDefault(row => row.Tick == tick)
        ?? throw new KeyNotFoundException($"No trace row found for entity '{EntityId}' at tick {tick}.");

    public EntityTraceAssertions Should() => new(this);
}
