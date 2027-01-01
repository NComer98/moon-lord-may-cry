#nullable enable

using System;
using System.Numerics;
using MoonLordMayCry.Core.Abstractions;
using MoonLordMayCry.Sim;
using Xunit;

namespace MoonLordMayCry.Scenario.Tests;

public sealed class SimCollisionAndSerializerTests
{
    [Fact]
    public void Platform_FallingFromAbove_StopsOnTopAndAllowsPassThroughFromBelowAndDropThrough()
    {
        SimWorld sim = SimWorld.FlatArena(widthTiles: 20, heightTiles: 20, wallThicknessTiles: 2, seed: 42);
        const int platformTileY = 12; // top = 192 px
        for (int x = 5; x <= 10; x++)
        {
            sim.SetTile(x, platformTileY, SimTileType.Platform);
        }

        // Falling body spawned above the platform lands flush on platform top.
        SimBody dropper = sim.SpawnBody(
            SimEntityRole.Npc,
            id: "npc:dropper",
            xPx: 7 * Tick.PxPerTile,
            yPx: (platformTileY - 4) * Tick.PxPerTile,
            widthPx: 18,
            heightPx: 40);

        // Rising body spawned below the platform passes upward through it.
        SimBody riser = sim.SpawnBody(
            SimEntityRole.Npc,
            id: "npc:riser",
            xPx: 8 * Tick.PxPerTile,
            yPx: (platformTileY + 1) * Tick.PxPerTile,
            widthPx: 18,
            heightPx: 40);
        riser.NoGravity = true;
        riser.Velocity = new Vector2(0f, -6f);

        // Fall-through body drops right through the platform to the arena floor.
        SimBody fallThrough = sim.SpawnBody(
            SimEntityRole.Npc,
            id: "npc:fallthrough",
            xPx: 6 * Tick.PxPerTile,
            yPx: (platformTileY - 4) * Tick.PxPerTile,
            widthPx: 18,
            heightPx: 40);
        fallThrough.FallThroughPlatforms = true;

        Trace trace = sim.Run(ticks: 35);
        float platformTopRestY = platformTileY * Tick.PxPerTile - 40;
        float floorRestY = sim.FloorTopPx - 40;

        Assert.Equal(platformTopRestY, dropper.Position.Y);
        Assert.True(dropper.OnGround);

        Assert.True(riser.Position.Y < platformTopRestY);
        Assert.False(riser.CollideY);

        Assert.Equal(floorRestY, fallThrough.Position.Y);
        Assert.True(fallThrough.OnGround);
        Assert.True(trace.Of(dropper).Rows.Count == 35);
    }

    [Fact]
    public void SolidArenaBorders_ClampHorizontalWallsAndCeiling()
    {
        SimWorld sim = SimWorld.FlatArena(widthTiles: 20, heightTiles: 16, wallThicknessTiles: 2, seed: 42);
        const int widthPx = 18;
        const int heightPx = 40;

        float leftWallX = 2 * Tick.PxPerTile;
        float rightWallX = (20 - 2) * Tick.PxPerTile - widthPx;
        float ceilingY = 2 * Tick.PxPerTile;

        SimBody runnerLeft = sim.SpawnBody(SimEntityRole.Npc, "npc:left", xPx: leftWallX + 8, yPx: 120, widthPx, heightPx);
        runnerLeft.NoGravity = true;
        runnerLeft.Velocity = new Vector2(-10f, 0f);

        SimBody runnerRight = sim.SpawnBody(SimEntityRole.Npc, "npc:right", xPx: rightWallX - 8, yPx: 120, widthPx, heightPx);
        runnerRight.NoGravity = true;
        runnerRight.Velocity = new Vector2(10f, 0f);

        SimBody launcherUp = sim.SpawnBody(SimEntityRole.Npc, "npc:up", xPx: 160, yPx: ceilingY + 12, widthPx, heightPx);
        launcherUp.NoGravity = true;
        launcherUp.Velocity = new Vector2(0f, -20f);

        sim.Step();

        Assert.Equal(leftWallX, runnerLeft.Position.X);
        Assert.Equal(0f, runnerLeft.Velocity.X);
        Assert.True(runnerLeft.CollideX);

        Assert.Equal(rightWallX, runnerRight.Position.X);
        Assert.Equal(0f, runnerRight.Velocity.X);
        Assert.True(runnerRight.CollideX);

        Assert.Equal(ceilingY, launcherUp.Position.Y);
        Assert.Equal(0f, launcherUp.Velocity.Y);
        Assert.True(launcherUp.CollideY);
        Assert.False(launcherUp.OnGround);
    }

    [Fact]
    public void TraceCsvSerializer_RoundTrip_PreservesRowsAndHandlesCrLf()
    {
        var original = new Trace(new[]
        {
            new TraceRow(0, "npc:zombie", 224.0f, 392.0f, -0.07f, 0.0f, true, "Walk", string.Empty),
            new TraceRow(11, "npc:zombie", 222.3789f, 390.05f, 3.0f, -1.95f, false, "Airborne", "HIT")
        });

        string csv = TraceCsvSerializer.Write(original);
        string crlfCsv = csv.Replace("\n", "\r\n", StringComparison.Ordinal);

        Trace parsedLf = TraceCsvSerializer.Parse(csv);
        Trace parsedCrLf = TraceCsvSerializer.Parse(crlfCsv);

        Assert.Equal(original.Rows.Count, parsedLf.Rows.Count);
        Assert.Equal(original.Rows.Count, parsedCrLf.Rows.Count);
        Assert.True(TraceComparer.Compare(original, parsedLf, new TraceTolerance(0.0001f, 0.0001f, 0)).IsMatch);
        Assert.True(TraceComparer.Compare(original, parsedCrLf, new TraceTolerance(0.0001f, 0.0001f, 0)).IsMatch);

        Assert.Throws<FormatException>(() => TraceCsvSerializer.Parse("wrong,header\n0,1"));
        Assert.Throws<FormatException>(() => TraceCsvSerializer.Parse(TraceCsvSerializer.Header + "\n0,npc:z,1,2"));
    }

    [Fact]
    public void TraceComparer_StateTickTolerance_AllowsOneTickShiftAndRejectsTwoTickShift()
    {
        var expected = new Trace(new[]
        {
            new TraceRow(0, "npc:z", 0f, 0f, 0f, 0f, false, "Airborne", string.Empty),
            new TraceRow(1, "npc:z", 0f, 0f, 0f, 0f, true, "Walk", string.Empty),
            new TraceRow(2, "npc:z", 0f, 0f, 0f, 0f, true, "Walk", string.Empty),
            new TraceRow(3, "npc:z", 0f, 0f, 0f, 0f, true, "Walk", string.Empty)
        });

        var shiftedByOne = new Trace(new[]
        {
            new TraceRow(0, "npc:z", 0f, 0f, 0f, 0f, false, "Airborne", string.Empty),
            new TraceRow(1, "npc:z", 0f, 0f, 0f, 0f, false, "Airborne", string.Empty),
            new TraceRow(2, "npc:z", 0f, 0f, 0f, 0f, true, "Walk", string.Empty),
            new TraceRow(3, "npc:z", 0f, 0f, 0f, 0f, true, "Walk", string.Empty)
        });

        var shiftedByTwo = new Trace(new[]
        {
            new TraceRow(0, "npc:z", 0f, 0f, 0f, 0f, false, "Airborne", string.Empty),
            new TraceRow(1, "npc:z", 0f, 0f, 0f, 0f, false, "Airborne", string.Empty),
            new TraceRow(2, "npc:z", 0f, 0f, 0f, 0f, false, "Airborne", string.Empty),
            new TraceRow(3, "npc:z", 0f, 0f, 0f, 0f, true, "Walk", string.Empty)
        });

        Assert.True(TraceComparer.Compare(expected, shiftedByOne, TraceTolerance.Default).IsMatch);
        TraceComparisonResult failResult = TraceComparer.Compare(expected, shiftedByTwo, TraceTolerance.Default);
        Assert.False(failResult.IsMatch);
        Assert.Equal(1, failResult.FirstDivergingTick);
    }

    [Fact]
    public void TraceAssertions_ApexAndAirborneHelpers_VerifyExpectedMotionAndFailWithClearMessage()
    {
        var trace = new Trace(new[]
        {
            new TraceRow(0, "npc:z", 100f, 392f, 0f, 0f, true, "Walk", string.Empty),
            new TraceRow(1, "npc:z", 100f, 360f, 0f, -10f, false, "Airborne", "HIT"),
            new TraceRow(2, "npc:z", 100f, 320f, 0f, -5f, false, "Airborne", string.Empty),
            new TraceRow(3, "npc:z", 100f, 392f, 0f, 0f, true, "Walk", string.Empty)
        });

        trace.Of("npc:z").Should()
            .BeAirborneBetween(1, 2)
            .ReachApexHeightAtLeastPx(72f);

        Assert.Throws<TraceAssertionException>(() => trace.Of("npc:z").Should().StayOnGround());
        Assert.Throws<TraceAssertionException>(() => trace.Of("npc:z").Should().ReachApexHeightAtLeastPx(80f));
        Assert.Throws<TraceAssertionException>(() => trace.Of("npc:z").Should().BeAirborneBetween(1, 3));
    }

    [Fact]
    public void GroundedFighter_KnockbackImmuneOrAirborneCrit_BehavesAsExpected()
    {
        SimWorld sim = SimWorld.FlatArena(widthTiles: 40, heightTiles: 30, wallThicknessTiles: 3, seed: 7);

        SimBody immune = sim.SpawnNpc(NpcArchetype.GroundedFighter, tileX: 15, id: "npc:immune", knockbackResist: 0f, walkDirection: 0);
        SimBody airborne = sim.SpawnNpc(NpcArchetype.GroundedFighter, tileX: 20, tileY: 15, id: "npc:air", knockbackResist: 1.0f, walkDirection: 0);
        airborne.Velocity = new Vector2(0f, -1.0f);

        sim.ScheduleStrike(immune, atTick: 0, damage: 10, knockback: 8f, hitDirection: 1, crit: true);
        sim.ScheduleStrike(airborne, atTick: 0, damage: 10, knockback: 4f, hitDirection: 1, crit: true);

        Trace trace = sim.Run(ticks: 3);

        // Immune target takes damage and HIT flag but stays on ground with zero horizontal push.
        Assert.Equal(35, immune.Life);
        Assert.Equal("HIT", trace.Of(immune).AtTick(1).Flags);
        Assert.Equal(0f, trace.Of(immune).AtTick(1).Vx);
        Assert.True(trace.Of(immune).AtTick(1).OnGround);

        // Airborne crit adds vertical launch on top of current velocity (-0.7 + -0.75 * 4 * 1.4 + 0.3 = -4.6).
        TraceRow airTick1 = trace.Of(airborne).AtTick(1);
        Assert.Equal("HIT", airTick1.Flags);
        Assert.Equal(5.6f, airTick1.Vx, precision: 3);
        Assert.Equal(-4.6f, airTick1.Vy, precision: 3);
    }

    [Fact]
    public void HighVelocityBody_FasterThanOneTilePerTick_DoesNotTunnelThroughSingleTileWallOrPlatform()
    {
        var grid = new SimTileGrid(widthTiles: 20, heightTiles: 20);
        const int wallTileX = 10;     // [160, 176)
        const int platformTileY = 10; // [160, 176)
        const int ceilingTileY = 4;   // [64, 80)

        for (int y = 0; y < 20; y++)
        {
            grid.SetTile(wallTileX, y, SimTileType.Solid);
        }

        for (int x = 0; x < 20; x++)
        {
            if (x != wallTileX)
            {
                grid.SetTile(x, platformTileY, SimTileType.Platform);
                grid.SetTile(x, ceilingTileY, SimTileType.Solid);
            }
        }

        var sim = new SimWorld(grid, floorTopPx: 19 * Tick.PxPerTile, seed: 99);
        const int widthPx = 18;
        const int heightPx = 40;

        SimBody dashRight = sim.SpawnBody(SimEntityRole.Npc, "npc:dashRight", xPx: 120f, yPx: 112f, widthPx, heightPx);
        dashRight.NoGravity = true;
        dashRight.Velocity = new Vector2(40f, 0f);

        SimBody dashLeft = sim.SpawnBody(SimEntityRole.Npc, "npc:dashLeft", xPx: 190f, yPx: 112f, widthPx, heightPx);
        dashLeft.NoGravity = true;
        dashLeft.Velocity = new Vector2(-40f, 0f);

        SimBody slamDown = sim.SpawnBody(SimEntityRole.Npc, "npc:slamDown", xPx: 32f, yPx: 100f, widthPx, heightPx);
        slamDown.NoGravity = true;
        slamDown.Velocity = new Vector2(0f, 40f);

        SimBody launchUp = sim.SpawnBody(SimEntityRole.Npc, "npc:launchUp", xPx: 64f, yPx: 100f, widthPx, heightPx);
        launchUp.NoGravity = true;
        launchUp.Velocity = new Vector2(0f, -40f);

        sim.Step();

        // Right/left dashes clamp flush to the 1-tile solid wall without tunneling past it.
        Assert.Equal(wallTileX * Tick.PxPerTile - widthPx, dashRight.Position.X);
        Assert.Equal(0f, dashRight.Velocity.X);
        Assert.True(dashRight.CollideX);

        Assert.Equal((wallTileX + 1) * Tick.PxPerTile, dashLeft.Position.X);
        Assert.Equal(0f, dashLeft.Velocity.X);
        Assert.True(dashLeft.CollideX);

        // Downward slam stops flush on top of the 1-tile one-way platform without tunneling.
        Assert.Equal(platformTileY * Tick.PxPerTile - heightPx, slamDown.Position.Y);
        Assert.Equal(0f, slamDown.Velocity.Y);
        Assert.True(slamDown.CollideY);
        Assert.True(slamDown.OnGround);

        // Upward launch stops flush against the underside of the 1-tile ceiling without tunneling.
        Assert.Equal((ceilingTileY + 1) * Tick.PxPerTile, launchUp.Position.Y);
        Assert.Equal(0f, launchUp.Velocity.Y);
        Assert.True(launchUp.CollideY);
        Assert.False(launchUp.OnGround);
    }

    [Fact]
    public void SubEpsilonVelocity_FlushAgainstFloorOrWall_ClampsWithoutSinking()
    {
        SimWorld sim = SimWorld.FlatArena(widthTiles: 20, heightTiles: 16, wallThicknessTiles: 2, seed: 5);
        const int widthPx = 18;
        const int heightPx = 40;

        float restY = sim.FloorTopPx - heightPx;
        float rightWallRestX = (20 - 2) * Tick.PxPerTile - widthPx;

        SimBody floorBody = sim.SpawnBody(SimEntityRole.Npc, "npc:floor", xPx: 100f, yPx: restY, widthPx, heightPx, onGround: true);
        floorBody.NoGravity = true;
        floorBody.Velocity = new Vector2(0f, 0.0005f);

        SimBody wallBody = sim.SpawnBody(SimEntityRole.Npc, "npc:wall", xPx: rightWallRestX, yPx: restY, widthPx, heightPx, onGround: true);
        wallBody.NoGravity = true;
        wallBody.Velocity = new Vector2(0.0005f, 0f);

        sim.Step();

        Assert.Equal(restY, floorBody.Position.Y);
        Assert.Equal(0f, floorBody.Velocity.Y);
        Assert.True(floorBody.CollideY);
        Assert.True(floorBody.OnGround);

        Assert.Equal(rightWallRestX, wallBody.Position.X);
        Assert.Equal(0f, wallBody.Velocity.X);
        Assert.True(wallBody.CollideX);
    }

    [Fact]
    public void GroundedFighter_BackedFlushAgainstWall_StruckIntoWall_ClampsXWhileLaunchingUpward()
    {
        SimWorld sim = SimWorld.FlatArena(widthTiles: 20, heightTiles: 16, wallThicknessTiles: 2, seed: 11);
        const int widthPx = 18;
        const int heightPx = 40;
        float rightWallRestX = (20 - 2) * Tick.PxPerTile - widthPx;
        float startY = sim.FloorTopPx - heightPx;

        SimBody npc = sim.SpawnBody(
            SimEntityRole.Npc,
            id: "npc:cornered",
            xPx: rightWallRestX,
            yPx: startY,
            widthPx: widthPx,
            heightPx: heightPx,
            onGround: true,
            aiModel: new GroundedFighterModel());
        npc.KnockbackResist = 1.0f;

        sim.ScheduleStrike(npc, atTick: 2, damage: 10, knockback: 6.0f, hitDirection: 1, crit: false);

        Trace trace = sim.Run(ticks: 4);
        TraceRow tick2 = trace.Of(npc).AtTick(2);
        TraceRow tick3 = trace.Of(npc).AtTick(3);

        // Tick 2: strike happens in StepProjectiles after StepNpcs recorded tick 2.
        Assert.Equal(rightWallRestX, tick2.X);
        Assert.Equal(startY, tick2.Y);
        Assert.True(tick2.OnGround);
        Assert.Equal(string.Empty, tick2.Flags);

        // Tick 3: horizontal push into wall clamps to 0 and zeroes Vx, while upward knockback launches cleanly.
        Assert.Equal(rightWallRestX, tick3.X);
        Assert.Equal(0f, tick3.Vx);
        Assert.True(npc.CollideX);
        Assert.True(tick3.Y < startY);
        Assert.True(tick3.Vy < 0f);
        Assert.False(tick3.OnGround);
        Assert.Equal("HIT", tick3.Flags);
    }

    [Fact]
    public void TraceComparer_RowCountEntityNameAndNaN_ReportExactDivergence()
    {
        var expected = new Trace(new[]
        {
            new TraceRow(0, "npc:zombie", 100f, 392f, 0f, 0f, true, "Walk", string.Empty),
            new TraceRow(1, "npc:zombie", 100f, 392f, 0f, 0f, true, "Walk", string.Empty)
        });

        // Missing row mismatch.
        var missingRow = new Trace(new[]
        {
            new TraceRow(0, "npc:zombie", 100f, 392f, 0f, 0f, true, "Walk", string.Empty)
        });
        TraceComparisonResult missingResult = TraceComparer.Compare(expected, missingRow, TraceTolerance.Default);
        Assert.False(missingResult.IsMatch);
        Assert.Equal(1, missingResult.FirstDivergingTick);
        Assert.Contains("row", missingResult.FormattedReport, StringComparison.Ordinal);
        Assert.Contains("<missing>", missingResult.FormattedReport, StringComparison.Ordinal);

        // Extra row mismatch.
        var extraRow = new Trace(new[]
        {
            new TraceRow(0, "npc:zombie", 100f, 392f, 0f, 0f, true, "Walk", string.Empty),
            new TraceRow(1, "npc:zombie", 100f, 392f, 0f, 0f, true, "Walk", string.Empty),
            new TraceRow(2, "npc:zombie", 100f, 392f, 0f, 0f, true, "Walk", string.Empty)
        });
        TraceComparisonResult extraResult = TraceComparer.Compare(expected, extraRow, TraceTolerance.Default);
        Assert.False(extraResult.IsMatch);
        Assert.Equal(2, extraResult.FirstDivergingTick);
        Assert.Contains("extra", extraResult.FormattedReport, StringComparison.Ordinal);

        // Entity name mismatch.
        var wrongEntity = new Trace(new[]
        {
            new TraceRow(0, "npc:slime", 100f, 392f, 0f, 0f, true, "Walk", string.Empty),
            new TraceRow(1, "npc:slime", 100f, 392f, 0f, 0f, true, "Walk", string.Empty)
        });
        TraceComparisonResult entityResult = TraceComparer.Compare(expected, wrongEntity, TraceTolerance.Default);
        Assert.False(entityResult.IsMatch);
        Assert.Equal(0, entityResult.FirstDivergingTick);
        Assert.Contains("npc:zombie", entityResult.FormattedReport, StringComparison.Ordinal);
        Assert.Contains("npc:slime", entityResult.FormattedReport, StringComparison.Ordinal);

        // NaN value must fail comparison instead of passing via NaN > tolerance == false.
        var nanActual = new Trace(new[]
        {
            new TraceRow(0, "npc:zombie", 100f, 392f, 0f, 0f, true, "Walk", string.Empty),
            new TraceRow(1, "npc:zombie", float.NaN, 392f, 0f, 0f, true, "Walk", string.Empty)
        });
        TraceComparisonResult nanResult = TraceComparer.Compare(expected, nanActual, TraceTolerance.Default);
        Assert.False(nanResult.IsMatch);
        Assert.Equal(1, nanResult.FirstDivergingTick);
        Assert.Contains("x", nanResult.FormattedReport, StringComparison.Ordinal);
    }
}
