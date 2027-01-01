#nullable enable

using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using MoonLordMayCry.Core.Abstractions;
using MoonLordMayCry.Sim;
using Xunit;

namespace MoonLordMayCry.Scenario.Tests;

public sealed class SimHarnessV0Tests
{
    [Fact]
    [Trait("AC", "#4-AC1")]
    public void GroundedFighter_IdleOnFlatArena_StaysRestingFor600Ticks()
    {
        SimWorld sim = SimWorld.FlatArena(widthTiles: 60, heightTiles: 30, wallThicknessTiles: 3, seed: 12345);
        SimBody fighter = sim.SpawnNpc(
            NpcArchetype.GroundedFighter,
            tileX: 14,
            id: "npc:zombie",
            widthPx: 18,
            heightPx: 40,
            knockbackResist: 0.5f,
            walkDirection: 0);

        float startY = fighter.Position.Y;

        Trace trace = sim.Run(ticks: 600);
        EntityTrace entityTrace = trace.Of(fighter);

        Assert.Equal(600, entityTrace.Rows.Count);
        entityTrace.Should().StayOnGround();
        Assert.All(entityTrace.Rows, row =>
        {
            Assert.Equal(0f, row.Vy);
            Assert.Equal(startY, row.Y);
            Assert.Equal("Walk", row.State);
        });
    }

    [Fact]
    [Trait("AC", "#4-AC2")]
    public void FallingBody_DroppedFrom10Tiles_LandsOnExactDiscreteClosedFormTick()
    {
        GroundedFighterTuning tuning = GroundedFighterTuning.Default;
        SimWorld sim = SimWorld.FlatArena(widthTiles: 60, heightTiles: 30, wallThicknessTiles: 3, seed: 12345, fighterTuning: tuning);

        const int bodyHeightPx = 40;
        float dropHeightPx = Tick.TilesToPx(10); // 160 px above floor
        float startY = sim.FloorTopPx - bodyHeightPx - dropHeightPx;
        float expectedRestY = sim.FloorTopPx - bodyHeightPx;

        SimBody body = sim.SpawnBody(
            SimEntityRole.Npc,
            id: "npc:drop",
            xPx: 14 * Tick.PxPerTile,
            yPx: startY,
            widthPx: 18,
            heightPx: bodyHeightPx,
            onGround: false);

        // Compute exact discrete step-by-step closed-form landing tick.
        int expectedLandingTick = ComputeExpectedDiscreteLandingTick(
            dropHeightPx,
            tuning.GravityPxPerTick2,
            tuning.MaxFallSpeedPxPerTick);

        Trace trace = sim.Run(ticks: expectedLandingTick + 10);
        EntityTrace entityTrace = trace.Of(body);

        int actualLandingTick = entityTrace.Rows.First(r => r.OnGround).Tick;

        Assert.Equal(expectedLandingTick, actualLandingTick);

        TraceRow landedRow = entityTrace.AtTick(actualLandingTick);
        Assert.True(landedRow.OnGround);
        Assert.Equal(0f, landedRow.Vy);
        Assert.Equal(expectedRestY, landedRow.Y);

        // Verify no tunneling occurred on any tick.
        Assert.All(entityTrace.Rows, row => Assert.True(row.Y <= expectedRestY));
        Assert.All(entityTrace.Rows.Where(r => r.Tick >= actualLandingTick), row =>
        {
            Assert.True(row.OnGround);
            Assert.Equal(0f, row.Vy);
            Assert.Equal(expectedRestY, row.Y);
        });
    }

    [Fact]
    [Trait("AC", "#4-AC3")]
    public void ProjectileStepHit_OnTickT_FirstDisplacesNpcPositionOnTickTPlusOne()
    {
        const int hitTick = 10;

        SimWorld sim = SimWorld.FlatArena(widthTiles: 60, heightTiles: 30, wallThicknessTiles: 3, seed: 12345);
        SimBody zombie = sim.SpawnNpc(
            NpcArchetype.GroundedFighter,
            tileX: 14,
            id: "npc:zombie",
            widthPx: 18,
            heightPx: 40,
            knockbackResist: 0.5f,
            walkDirection: 0);

        float startX = zombie.Position.X;
        float startY = zombie.Position.Y;

        sim.ScheduleStrike(zombie, atTick: hitTick, damage: 15, knockback: 6.0f, hitDirection: 1, crit: false);

        Trace trace = sim.Run(ticks: hitTick + 5);
        EntityTrace zTrace = trace.Of(zombie);

        TraceRow rowOnHitTick = zTrace.AtTick(hitTick);
        TraceRow rowOnNextTick = zTrace.AtTick(hitTick + 1);

        // End of tick t: hit happens in step 3 (StepProjectiles), AFTER step 2 (StepNpcs) recorded tick t.
        Assert.Equal(startX, rowOnHitTick.X);
        Assert.Equal(startY, rowOnHitTick.Y);
        Assert.Equal(0f, rowOnHitTick.Vx);
        Assert.Equal(0f, rowOnHitTick.Vy);
        Assert.True(rowOnHitTick.OnGround);
        Assert.Equal(string.Empty, rowOnHitTick.Flags);

        // Tick t + 1: first tick integrating the new hit velocity and recording HIT flag.
        Assert.True(rowOnNextTick.X > startX);
        Assert.True(rowOnNextTick.Y < startY);
        Assert.True(rowOnNextTick.Vx > 0f);
        Assert.True(rowOnNextTick.Vy < 0f);
        Assert.False(rowOnNextTick.OnGround);
        Assert.Equal("HIT", rowOnNextTick.Flags);
    }

    [Fact]
    [Trait("AC", "#4-AC4")]
    public void SimWorld_SameSeedAndScenario_ProducesByteIdenticalCsv()
    {
        string csvA = RunSampleKnockbackScenario(seed: 98765).ToCsv();
        string csvB = RunSampleKnockbackScenario(seed: 98765).ToCsv();

        Assert.Equal(csvA, csvB);
        Assert.True(csvA.Contains("HIT", StringComparison.Ordinal));
        Assert.StartsWith(TraceCsvSerializer.Header + "\n", csvA, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "#4-AC5")]
    public void TraceComparer_PerturbedTrace_ReportsFirstDivergingTickInDiffTable()
    {
        Trace expected = RunSampleKnockbackScenario(seed: 12345);
        const int perturbedTick = 14;

        var perturbedRows = expected.Rows
            .Select(r => r.Tick == perturbedTick
                ? r with { X = r.X + 2.5f }
                : r)
            .ToList();
        var actual = new Trace(perturbedRows);

        TraceComparisonResult result = TraceComparer.Compare(expected, actual, TraceTolerance.Default);

        Assert.False(result.IsMatch);
        Assert.Equal(perturbedTick, result.FirstDivergingTick);
        Assert.Contains(perturbedTick.ToString(), result.FormattedReport, StringComparison.Ordinal);
        Assert.Contains("npc:zombie", result.FormattedReport, StringComparison.Ordinal);
        Assert.Contains("x", result.FormattedReport, StringComparison.Ordinal);
        Assert.Contains("expected", result.FormattedReport, StringComparison.Ordinal);
        Assert.Contains("actual", result.FormattedReport, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "#4-AC6")]
    public void GroundedFighter_KnockbackRightScenario_MatchesGoldenTrace()
    {
        string repoRoot = LocateRepoRoot();
        string scenarioPath = Path.Combine(repoRoot, "tests", "fixtures", "scenarios", "zombie_knockback_right.json");
        string goldenCsvPath = Path.Combine(repoRoot, "tests", "fixtures", "traces", "zombie_knockback_right.csv");
        string metaPath = Path.Combine(repoRoot, "tests", "fixtures", "traces", "zombie_knockback_right.meta.json");

        using JsonDocument scenarioDoc = JsonDocument.Parse(File.ReadAllText(scenarioPath));
        JsonElement sRoot = scenarioDoc.RootElement;
        JsonElement arenaEl = sRoot.GetProperty("arena");
        JsonElement npcEl = sRoot.GetProperty("npc");

        using JsonDocument metaDoc = JsonDocument.Parse(File.ReadAllText(metaPath));
        JsonElement mRoot = metaDoc.RootElement;

        SimWorld sim = SimWorld.FlatArena(
            widthTiles: arenaEl.GetProperty("widthTiles").GetInt32(),
            heightTiles: arenaEl.GetProperty("heightTiles").GetInt32(),
            wallThicknessTiles: arenaEl.GetProperty("wallThicknessTiles").GetInt32(),
            seed: sRoot.GetProperty("seed").GetUInt64());

        SimBody zombie = sim.SpawnNpc(
            NpcArchetype.GroundedFighter,
            tileX: npcEl.GetProperty("spawnTileX").GetInt32(),
            id: $"npc:{npcEl.GetProperty("entityLabel").GetString()}",
            widthPx: mRoot.GetProperty("npcWidth").GetInt32(),
            heightPx: mRoot.GetProperty("npcHeight").GetInt32(),
            knockbackResist: mRoot.GetProperty("knockBackResist").GetSingle(),
            walkDirection: -1,
            spawnOffsetYPx: npcEl.GetProperty("spawnOffsetYPx").GetSingle(),
            lifeMax: mRoot.GetProperty("npcLifeMax").GetInt32(),
            suppressVanillaAi: npcEl.GetProperty("suppressVanillaAi").GetBoolean());

        foreach (JsonElement strikeEl in sRoot.GetProperty("strikes").EnumerateArray())
        {
            sim.ScheduleStrike(
                zombie,
                atTick: strikeEl.GetProperty("tick").GetInt32(),
                damage: strikeEl.GetProperty("damage").GetInt32(),
                knockback: strikeEl.GetProperty("knockback").GetSingle(),
                hitDirection: strikeEl.GetProperty("hitDirection").GetInt32(),
                crit: strikeEl.GetProperty("crit").GetBoolean());
        }

        Trace actual = sim.Run(ticks: sRoot.GetProperty("ticks").GetInt32());
        Trace expected = TraceCsvSerializer.ReadFromFile(goldenCsvPath);
        TraceTolerance tolerance = TraceTolerance.FromMetaJsonFile(metaPath);

        TraceComparisonResult comparison = TraceComparer.Compare(expected, actual, tolerance);
        Assert.True(comparison.IsMatch, comparison.FormattedReport);

        // Also validate fluent assertion entry point passes.
        actual.Of(zombie).Should()
            .BeAirborneBetween(11, 24)
            .MatchGoldenTrace(expected, tolerance);
    }

    private static Trace RunSampleKnockbackScenario(ulong seed)
    {
        SimWorld sim = SimWorld.FlatArena(widthTiles: 60, heightTiles: 30, wallThicknessTiles: 3, seed: seed);
        SimBody zombie = sim.SpawnNpc(
            NpcArchetype.GroundedFighter,
            tileX: 14,
            id: "npc:zombie",
            widthPx: 18,
            heightPx: 40,
            knockbackResist: 0.5f,
            walkDirection: -1);

        sim.ScheduleStrike(zombie, atTick: 10, damage: 15, knockback: 6.0f, hitDirection: 1, crit: false);
        return sim.Run(ticks: 120);
    }

    private static int ComputeExpectedDiscreteLandingTick(float dropHeightPx, float gravity, float maxFallSpeed)
    {
        float y = 0f;
        float vy = 0f;

        for (int tick = 0; tick < 1000; tick++)
        {
            vy = MathF.Min(maxFallSpeed, vy + gravity);
            float nextY = y + vy;
            if (nextY > dropHeightPx)
            {
                return tick;
            }

            y = nextY;
        }

        throw new InvalidOperationException("Body did not land within 1000 ticks.");
    }

    private static string LocateRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "MoonLordMayCry.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException(
            $"Could not locate 'MoonLordMayCry.sln' walking up from '{AppContext.BaseDirectory}'.");
    }
}
