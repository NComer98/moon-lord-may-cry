#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using MoonLordMayCry.Core.Abstractions;

namespace MoonLordMayCry.Sim;

/// <summary>
/// Deterministic 60 Hz simulation world mirroring the hook-order contract in docs/ARCHITECTURE.md §6:
/// 1. StepPlayers -> 2. StepNpcs -> 3. StepProjectiles.
/// </summary>
public sealed class SimWorld
{
    private readonly List<SimBody> _bodies = new();
    private readonly List<ScheduledStrike> _scheduledStrikes = new();
    private readonly List<TraceRow> _traceRows = new();
    private int _nextNpcIndex;

    public SimWorld(
        SimTileGrid tiles,
        int floorTopPx,
        ulong seed = 12345,
        GroundedFighterTuning? fighterTuning = null)
    {
        ArgumentNullException.ThrowIfNull(tiles);

        Tiles = tiles;
        FloorTopPx = floorTopPx;
        Random = new SeededRandomSource(seed);
        FighterTuning = fighterTuning ?? GroundedFighterTuning.Default;
    }

    public SimTileGrid Tiles { get; }

    public IRandomSource Random { get; }

    public GroundedFighterTuning FighterTuning { get; }

    public int FloorTopPx { get; }

    public int CurrentTick { get; private set; }

    public IReadOnlyList<SimBody> Bodies => _bodies;

    public Action<SimBody, SimWorld>? OnPlayerStep { get; set; }

    public static SimWorld FlatArena(
        int widthTiles = 60,
        int heightTiles = 30,
        int wallThicknessTiles = 3,
        ulong seed = 12345,
        GroundedFighterTuning? fighterTuning = null)
    {
        if (wallThicknessTiles < 0 || wallThicknessTiles * 2 >= widthTiles || wallThicknessTiles * 2 >= heightTiles)
        {
            throw new ArgumentOutOfRangeException(
                nameof(wallThicknessTiles),
                wallThicknessTiles,
                $"wallThicknessTiles must leave an open interior in a {widthTiles}x{heightTiles} arena.");
        }

        var grid = new SimTileGrid(widthTiles, heightTiles);

        for (int y = 0; y < heightTiles; y++)
        {
            for (int x = 0; x < widthTiles; x++)
            {
                bool isBorder =
                    x < wallThicknessTiles ||
                    x >= widthTiles - wallThicknessTiles ||
                    y < wallThicknessTiles ||
                    y >= heightTiles - wallThicknessTiles;

                if (isBorder)
                {
                    grid.SetTile(x, y, SimTileType.Solid);
                }
            }
        }

        int floorTopPx = (heightTiles - wallThicknessTiles) * Tick.PxPerTile;
        return new SimWorld(grid, floorTopPx, seed, fighterTuning);
    }

    public void SetTile(int tileX, int tileY, SimTileType type) => Tiles.SetTile(tileX, tileY, type);

    public SimBody SpawnPlayer(
        int tileX,
        bool onGround = true,
        string id = "player:0",
        int widthPx = 20,
        int heightPx = 42)
    {
        float xPx = tileX * Tick.PxPerTile;
        float yPx = onGround ? FloorTopPx - heightPx : FloorTopPx - heightPx - Tick.PxPerTile * 2;
        var player = new SimBody(id, SimEntityRole.Player, new Vector2(xPx, yPx), widthPx, heightPx, onGround: onGround);
        _bodies.Add(player);
        return player;
    }

    public SimBody SpawnNpc(
        NpcArchetype archetype,
        int tileX,
        int? tileY = null,
        string? id = null,
        int widthPx = 18,
        int heightPx = 40,
        float knockbackResist = 0.5f,
        int walkDirection = -1,
        float spawnOffsetYPx = 0f,
        int lifeMax = 45,
        bool suppressVanillaAi = false,
        IVanillaAiModel? customAi = null)
    {
        string entityId = id ?? $"npc:{_nextNpcIndex++}";
        float xPx = tileX * Tick.PxPerTile;
        float yPx = tileY.HasValue
            ? tileY.Value * Tick.PxPerTile + spawnOffsetYPx
            : FloorTopPx - heightPx + spawnOffsetYPx;
        bool onGround = !tileY.HasValue && spawnOffsetYPx == 0f;

        IVanillaAiModel? model = customAi ?? (archetype == NpcArchetype.GroundedFighter
            ? new GroundedFighterModel(FighterTuning)
            : null);

        var body = new SimBody(entityId, SimEntityRole.Npc, new Vector2(xPx, yPx), widthPx, heightPx, archetype, model, onGround)
        {
            KnockbackResist = knockbackResist,
            WalkDirection = walkDirection,
            Facing = walkDirection > 0 ? Facing.Right : Facing.Left,
            LifeMax = lifeMax,
            Life = lifeMax,
            SuppressVanillaAi = suppressVanillaAi
        };

        _bodies.Add(body);
        return body;
    }

    public SimBody SpawnBody(
        SimEntityRole role,
        string id,
        float xPx,
        float yPx,
        int widthPx = 18,
        int heightPx = 40,
        bool onGround = false,
        IVanillaAiModel? aiModel = null)
    {
        var body = new SimBody(id, role, new Vector2(xPx, yPx), widthPx, heightPx, NpcArchetype.None, aiModel, onGround);
        _bodies.Add(body);
        return body;
    }

    public void ScheduleStrike(
        SimBody target,
        int atTick,
        int damage,
        float knockback,
        int hitDirection,
        bool crit = false)
    {
        ArgumentNullException.ThrowIfNull(target);
        _scheduledStrikes.Add(new ScheduledStrike(target, atTick, damage, knockback, hitDirection, crit));
    }

    public Trace Run(int ticks)
    {
        if (ticks < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(ticks), ticks, "Tick count must be non-negative.");
        }

        _traceRows.Clear();

        for (int i = 0; i < ticks; i++)
        {
            Step();
        }

        return new Trace(_traceRows);
    }

    public void Step()
    {
        int tick = CurrentTick;
        StepPlayers(tick);
        StepNpcs(tick);
        StepProjectiles(tick);
        CurrentTick = tick + 1;
    }

    private void StepPlayers(int tick)
    {
        foreach (SimBody body in _bodies)
        {
            if (body.Role != SimEntityRole.Player)
            {
                continue;
            }

            OnPlayerStep?.Invoke(body, this);
            IntegrateVelocityAndCollision(body, applyGravity: false);
            RecordRow(tick, body);
        }
    }

    private void StepNpcs(int tick)
    {
        foreach (SimBody body in _bodies)
        {
            if (body.Role != SimEntityRole.Npc)
            {
                continue;
            }

            body.GravityMultiplier = 1.0f;

            if (!body.SuppressVanillaAi && body.AiModel is not null)
            {
                body.AiModel.StepAi(body, this);
            }

            IntegrateVelocityAndCollision(body, applyGravity: true);
            RecordRow(tick, body);
        }
    }

    private void StepProjectiles(int tick)
    {
        int i = 0;
        while (i < _scheduledStrikes.Count)
        {
            ScheduledStrike strike = _scheduledStrikes[i];
            if (strike.AtTick != tick)
            {
                i++;
                continue;
            }

            _scheduledStrikes.RemoveAt(i);
            ApplyStrike(strike);
        }
    }

    private void ApplyStrike(in ScheduledStrike strike)
    {
        SimBody target = strike.Target;
        target.Life = Math.Max(0, target.Life - strike.Damage);
        target.AddFlag("HIT");

        float effectiveKb = strike.Knockback * target.KnockbackResist *
            (strike.Crit ? FighterTuning.CritKnockbackMultiplier : 1.0f);

        if (effectiveKb > 0f)
        {
            float newVx = effectiveKb * strike.HitDirection;
            float newVy = target.Velocity.Y - FighterTuning.KnockbackVerticalRatio * effectiveKb;
            target.Velocity = new Vector2(newVx, newVy);
        }
    }

    private void IntegrateVelocityAndCollision(SimBody body, bool applyGravity)
    {
        Vector2 velocity = body.Velocity;

        if (applyGravity && !body.NoGravity && body.GravityMultiplier != 0f)
        {
            float gravity = FighterTuning.GravityPxPerTick2;
            float maxFall = FighterTuning.MaxFallSpeedPxPerTick;

            if (body.AiModel is GroundedFighterModel fighterModel)
            {
                gravity = fighterModel.Tuning.GravityPxPerTick2;
                maxFall = fighterModel.Tuning.MaxFallSpeedPxPerTick;
            }

            float nextVy = velocity.Y + gravity * body.GravityMultiplier;
            velocity.Y = MathF.Min(maxFall, nextVy);
        }

        if (body.NoTileCollide)
        {
            body.CollideX = false;
            body.CollideY = false;
            body.OnGround = false;
            body.Position += velocity;
            body.Velocity = velocity;
            return;
        }

        Tiles.ResolveAabbCollision(
            body.Position,
            velocity,
            body.WidthPx,
            body.HeightPx,
            body.FallThroughPlatforms,
            out Vector2 clampedVelocity,
            out bool collideX,
            out bool collideY);

        body.CollideX = collideX;
        body.CollideY = collideY;
        body.OnGround = collideY && velocity.Y > 0f;
        body.Position += clampedVelocity;
        body.Velocity = new Vector2(
            collideX ? 0f : clampedVelocity.X,
            collideY ? 0f : clampedVelocity.Y);
    }

    private void RecordRow(int tick, SimBody body)
    {
        _traceRows.Add(new TraceRow(
            tick,
            body.Id,
            body.Position.X,
            body.Position.Y,
            body.Velocity.X,
            body.Velocity.Y,
            body.OnGround,
            body.CurrentState,
            body.ConsumeFlags()));
    }
}
