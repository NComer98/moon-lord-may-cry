#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Utilities;

namespace MoonLordMayCryTraceHarness;

public sealed class MoonLordMayCryTraceHarness : Mod
{
}

internal sealed class TraceScenario
{
    public string Name { get; set; } = "unnamed";
    public int Seed { get; set; } = 12345;
    public int Ticks { get; set; } = 120;
    public string CaptureMode { get; set; } = "vanilla";
    public ArenaConfig Arena { get; set; } = new();
    public NpcConfig Npc { get; set; } = new();
    public List<StrikeConfig> Strikes { get; set; } = new();
    public string? OutputCsvPath { get; set; }
    public string? ScenarioFileRelative { get; set; }
}

internal sealed class ArenaConfig
{
    // If <= 0, the arena is centered around (Main.spawnTileX, Main.spawnTileY).
    public int OriginTileX { get; set; }
    public int OriginTileY { get; set; }
    public int WidthTiles { get; set; } = 60;
    public int HeightTiles { get; set; } = 30;
    public int WallThicknessTiles { get; set; } = 3;
}

internal sealed class NpcConfig
{
    public int NpcId { get; set; } = NPCID.Zombie;
    public string? EntityLabel { get; set; }
    // Relative to the arena's left tile origin (arenaX * 16).
    public int SpawnTileX { get; set; } = 14;
    // Pixels above the arena floor surface (0 = resting flush on the floor).
    public float SpawnOffsetYPx { get; set; }
    // Optional diagnostic switches (WP4 SPIKE-2 Q3).
    public bool SuppressVanillaAi { get; set; }
    public bool ZeroGravityMultiplier { get; set; }
}

internal sealed class StrikeConfig
{
    public int Tick { get; set; }
    public int Damage { get; set; }
    public float Knockback { get; set; }
    public int HitDirection { get; set; } = 1;
    public bool Crit { get; set; }
}

internal sealed class StrikeSnapshot
{
    public int AppliedAtTick { get; set; }
    public int VisibleAtTick { get; set; }
    public int Damage { get; set; }
    public float Knockback { get; set; }
    public int HitDirection { get; set; }
    public bool Crit { get; set; }
    public int LifeBefore { get; set; }
    public int LifeAfter { get; set; }
    public float PosXBefore { get; set; }
    public float PosYBefore { get; set; }
    public float VelXBefore { get; set; }
    public float VelYBefore { get; set; }
    public float VelXImmediatelyAfter { get; set; }
    public float VelYImmediatelyAfter { get; set; }
    public int FirstIntegratedTick { get; set; }
    public float FirstIntegratedVelX { get; set; }
    public float FirstIntegratedVelY { get; set; }
}

internal sealed class TraceMetadata
{
    public string TmlVersion { get; set; } = "";
    public string TerrariaVersion { get; set; } = "";
    public string ScenarioName { get; set; } = "";
    public string ScenarioFile { get; set; } = "";
    public string CaptureMode { get; set; } = "";
    public List<string> LoadedMods { get; set; } = new();
    public string RecordedAtUtc { get; set; } = "";
    public int Seed { get; set; }
    public int Ticks { get; set; }
    public string WorldTimeSetup { get; set; } = "dayTime=false, time=16200 (midnight), raining=false, wind=0";
    public string CoordinateSpace { get; set; } = "arena-local (origin at top-left tile of arena; 16 px/tile; +Y down)";
    public string StrikePhase { get; set; } = "PostUpdateProjectiles(tick t); first integrated & flagged HIT in PostUpdateNPCs(tick t+1)";
    public int WorldOriginTileX { get; set; }
    public int WorldOriginTileY { get; set; }
    public int ArenaWidthTiles { get; set; }
    public int ArenaHeightTiles { get; set; }
    public float FloorTopLocalPx { get; set; }
    public int NpcId { get; set; }
    public string EntityLabel { get; set; } = "";
    public int NpcWidth { get; set; }
    public int NpcHeight { get; set; }
    public int NpcLifeMax { get; set; }
    public float KnockBackResist { get; set; }
    public float SpawnLocalX { get; set; }
    public float SpawnLocalY { get; set; }
    public bool SuppressVanillaAi { get; set; }
    public bool ZeroGravityMultiplier { get; set; }
    public bool PreAiReturnedFalse { get; set; }
    public bool GravityMultiplierAppliedZero { get; set; }
    public List<StrikeSnapshot> Strikes { get; set; } = new();
    public TraceTolerances Tolerances { get; set; } = new();
    public long SimulationElapsedMs { get; set; }
}

internal sealed class TraceTolerances
{
    public double PositionPx { get; set; } = 0.5;
    public double VelocityPxPerTick { get; set; } = 0.05;
    public int StateTick { get; set; } = 1;
}

internal sealed class TraceScenarioSystem : ModSystem
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    private static TraceScenario? _scenario;
    private static string? _outputCsvPath;
    private static string _entityLabel = "npc";
    private static bool _scenarioActive;
    private static bool _initialized;
    private static bool _completed;
    private static bool _worldLoaded;
    private static bool _inTick;
    private static bool _driverSubscribed;

    private static MethodInfo? _mainUpdateMethod;
    private static readonly object?[] UpdateArgs = new object?[1];
    private static TimeSpan _totalGameTime;
    private static readonly TimeSpan FixedStep = TimeSpan.FromSeconds(1.0 / 60.0);

    private static int _tick;
    private static int _arenaOriginTileX;
    private static int _arenaOriginTileY;
    private static float _originPxX;
    private static float _originPxY;
    private static float _floorTopPx;
    private static int _trackedNpcIndex = -1;
    private static int _npcWidth;
    private static int _npcHeight;
    private static int _npcLifeMax;
    private static float _npcKnockBackResist;
    private static float _spawnLocalX;
    private static float _spawnLocalY;

    private static bool _hitVisibleThisTick;
    private static bool _sawPreAiFalse;
    private static bool _sawGravityZero;
    private static StrikeSnapshot? _pendingStrikeSnapshot;
    private static readonly List<StrikeSnapshot> RecordedStrikes = new();
    private static readonly StringBuilder Csv = new();
    private static readonly Stopwatch SimStopwatch = new();

    internal static bool IsScenarioActive => _scenarioActive;
    internal static int TrackedNpcIndex => _trackedNpcIndex;
    internal static TraceScenario? ActiveScenario => _scenario;

    internal static void MarkPreAiSuppressed() => _sawPreAiFalse = true;
    internal static void MarkGravityZeroed() => _sawGravityZero = true;

    public override void OnModLoad()
    {
        ResetState();

        if (!Main.dedServ)
        {
            return;
        }

        string? scenarioPath = Environment.GetEnvironmentVariable("MLMC_SCENARIO");
        if (string.IsNullOrWhiteSpace(scenarioPath))
        {
            Mod.Logger.Warn("[MLMC-TRACE] MLMC_SCENARIO env var not set; trace harness is idle.");
            return;
        }

        try
        {
            string fullScenarioPath = Path.GetFullPath(scenarioPath);
            string json = File.ReadAllText(fullScenarioPath);
            TraceScenario? loaded = JsonSerializer.Deserialize<TraceScenario>(json, JsonOptions);
            if (loaded is null)
            {
                throw new InvalidDataException($"Scenario JSON deserialized to null: {fullScenarioPath}");
            }

            _scenario = loaded;
            _entityLabel = ResolveEntityLabel(loaded.Npc);

            string? envOutput = Environment.GetEnvironmentVariable("MLMC_OUTPUT_CSV");
            if (!string.IsNullOrWhiteSpace(envOutput))
            {
                _outputCsvPath = Path.GetFullPath(envOutput);
            }
            else if (!string.IsNullOrWhiteSpace(loaded.OutputCsvPath))
            {
                _outputCsvPath = Path.GetFullPath(loaded.OutputCsvPath);
            }
            else
            {
                _outputCsvPath = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), $"{loaded.Name}.csv"));
            }

            _mainUpdateMethod = typeof(Main).GetMethod(
                "Update",
                BindingFlags.Instance | BindingFlags.NonPublic,
                binder: null,
                types: new[] { typeof(GameTime) },
                modifiers: null);

            if (_mainUpdateMethod is null)
            {
                throw new MissingMethodException("Could not locate protected Main.Update(GameTime).");
            }

            Main.OnTickForThirdPartySoftwareOnly += OnServerTick;
            _driverSubscribed = true;
            Console.WriteLine($"[MLMC-TRACE] Loaded scenario '{loaded.Name}' ({loaded.Ticks} ticks, mode={loaded.CaptureMode}, npcId={loaded.Npc.NpcId}).");
        }
        catch (Exception ex)
        {
            FailAndShutdown(ex);
        }
    }

    public override void Unload()
    {
        if (_driverSubscribed)
        {
            Main.OnTickForThirdPartySoftwareOnly -= OnServerTick;
            _driverSubscribed = false;
        }

        ResetState();
    }

    public override void OnWorldLoad()
    {
        _worldLoaded = true;
    }

    public override void OnWorldUnload()
    {
        _worldLoaded = false;
        _scenarioActive = false;
    }

    private static void ResetState()
    {
        _scenario = null;
        _outputCsvPath = null;
        _entityLabel = "npc";
        _scenarioActive = false;
        _initialized = false;
        _completed = false;
        _worldLoaded = false;
        _inTick = false;
        _tick = 0;
        _trackedNpcIndex = -1;
        _hitVisibleThisTick = false;
        _sawPreAiFalse = false;
        _sawGravityZero = false;
        _pendingStrikeSnapshot = null;
        _totalGameTime = TimeSpan.Zero;
        RecordedStrikes.Clear();
        Csv.Clear();
        SimStopwatch.Reset();
    }

    private static void OnServerTick()
    {
        if (_inTick || _completed || _scenario is null || !_worldLoaded || Main.gameMenu || Netplay.Disconnect)
        {
            return;
        }

        _inTick = true;
        try
        {
            if (!_initialized)
            {
                InitializeScenario(_scenario);
                _initialized = true;
            }

            // Drive the requested number of deterministic 1/60 s world updates uncapped on the server main thread.
            while (_tick < _scenario.Ticks && !Netplay.Disconnect)
            {
                _totalGameTime += FixedStep;
                UpdateArgs[0] = new GameTime(_totalGameTime, FixedStep);
                _mainUpdateMethod!.Invoke(Main.instance, UpdateArgs);
                _tick++;
            }

            if (!_completed)
            {
                FinishAndShutdown(_scenario);
            }
        }
        catch (Exception ex)
        {
            FailAndShutdown(ex);
        }
        finally
        {
            _inTick = false;
        }
    }

    private static void InitializeScenario(TraceScenario scenario)
    {
        SimStopwatch.Restart();

        // Force midnight, clear weather, and zero wind so daytime Zombie fleeing / weather don't pollute traces.
        Main.dayTime = false;
        Main.time = 16200.0;
        Main.raining = false;
        Main.rainTime = 0;
        Main.maxRaining = 0f;
        Main.windSpeedTarget = 0f;
        Main.windSpeedCurrent = 0f;
        Main.bloodMoon = false;
        Main.eclipse = false;

        // Clear all existing entities so nothing consumes RNG or interferes with the arena.
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            Main.npc[i].active = false;
        }

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Main.projectile[i].active = false;
        }

        for (int i = 0; i < Main.maxItems; i++)
        {
            Main.item[i].active = false;
        }

        ArenaConfig arena = scenario.Arena;
        int width = Math.Max(20, arena.WidthTiles);
        int height = Math.Max(12, arena.HeightTiles);
        int wall = Math.Max(1, arena.WallThicknessTiles);

        int rawOriginX = arena.OriginTileX > 0 ? arena.OriginTileX : Main.spawnTileX - (width / 2);
        int rawOriginY = arena.OriginTileY > 0 ? arena.OriginTileY : Main.spawnTileY - height + wall;

        _arenaOriginTileX = Math.Clamp(rawOriginX, 40, Main.maxTilesX - width - 40);
        _arenaOriginTileY = Math.Clamp(rawOriginY, 40, Main.maxTilesY - height - 40);
        _originPxX = _arenaOriginTileX * 16f;
        _originPxY = _arenaOriginTileY * 16f;
        int floorTileY = _arenaOriginTileY + height - wall;
        _floorTopPx = floorTileY * 16f;

        BuildBrickArena(_arenaOriginTileX, _arenaOriginTileY, width, height, wall);

        // Re-seed right before spawning so tile placement/framing never shifts simulation RNG.
        Main.rand = new UnifiedRandom(scenario.Seed);

        int approxCenterX = (_arenaOriginTileX + scenario.Npc.SpawnTileX) * 16;
        int approxCenterY = (int)_floorTopPx - 32;
        NPC npc = NPC.NewNPCDirect(Entity.GetSource_None(), approxCenterX, approxCenterY, scenario.Npc.NpcId);
        if (!npc.active || npc.whoAmI < 0 || npc.whoAmI >= Main.maxNPCs)
        {
            throw new InvalidOperationException($"Failed to spawn NPC ID {scenario.Npc.NpcId}.");
        }

        // Snap cleanly to the floor surface (minus optional airborne offset).
        npc.position = new Vector2(
            _originPxX + (scenario.Npc.SpawnTileX * 16f),
            _floorTopPx - npc.height - scenario.Npc.SpawnOffsetYPx);
        npc.velocity = Vector2.Zero;
        npc.oldPosition = npc.position;
        npc.oldVelocity = Vector2.Zero;
        npc.timeLeft = NPC.activeTime;
        npc.direction = 1;
        npc.spriteDirection = 1;

        _trackedNpcIndex = npc.whoAmI;
        _npcWidth = npc.width;
        _npcHeight = npc.height;
        _npcLifeMax = npc.lifeMax;
        _npcKnockBackResist = npc.knockBackResist;
        _spawnLocalX = npc.position.X - _originPxX;
        _spawnLocalY = npc.position.Y - _originPxY;

        Csv.Clear();
        Csv.AppendLine("tick,entity,x,y,vx,vy,onGround,state,flags");

        _scenarioActive = true;
        Console.WriteLine(
            $"[MLMC-TRACE] Arena built at tile ({_arenaOriginTileX},{_arenaOriginTileY}) size {width}x{height} (wall={wall}); " +
            $"spawned {_entityLabel} (id={npc.type}, w={npc.width}, h={npc.height}, kbResist={npc.knockBackResist.ToString("F4", CultureInfo.InvariantCulture)}) " +
            $"at local ({_spawnLocalX.ToString("F2", CultureInfo.InvariantCulture)}, {_spawnLocalY.ToString("F2", CultureInfo.InvariantCulture)}).");
    }

    private static void BuildBrickArena(int ox, int oy, int width, int height, int wall)
    {
        for (int x = ox; x < ox + width; x++)
        {
            for (int y = oy; y < oy + height; y++)
            {
                Main.tile[x, y].ClearEverything();
            }
        }

        for (int x = ox; x < ox + width; x++)
        {
            for (int y = oy; y < oy + height; y++)
            {
                bool isBorder =
                    x < ox + wall ||
                    x >= ox + width - wall ||
                    y < oy + wall ||
                    y >= oy + height - wall;

                if (!isBorder)
                {
                    continue;
                }

                WorldGen.PlaceTile(x, y, TileID.GrayBrick, mute: true, forced: true);
                Tile tile = Main.tile[x, y];
                if (!tile.HasTile || tile.TileType != TileID.GrayBrick)
                {
                    tile.HasTile = true;
                    tile.TileType = TileID.GrayBrick;
                    tile.IsHalfBlock = false;
                    tile.Slope = SlopeType.Solid;
                }
            }
        }

        for (int x = ox - 1; x <= ox + width; x++)
        {
            for (int y = oy - 1; y <= oy + height; y++)
            {
                if (x >= 1 && x < Main.maxTilesX - 1 && y >= 1 && y < Main.maxTilesY - 1)
                {
                    WorldGen.SquareTileFrame(x, y, resetFrame: true);
                }
            }
        }
    }

    public override void PostUpdateNPCs()
    {
        if (!_scenarioActive || _scenario is null || _trackedNpcIndex < 0 || _tick >= _scenario.Ticks)
        {
            return;
        }

        NPC npc = Main.npc[_trackedNpcIndex];
        float localX = npc.position.X - _originPxX;
        float localY = npc.position.Y - _originPxY;
        float vx = npc.velocity.X;
        float vy = npc.velocity.Y;
        bool onGround = npc.active && npc.collideY && vy >= 0f;

        string state;
        if (!npc.active)
        {
            state = "Dead";
        }
        else if (_scenario.Npc.SuppressVanillaAi)
        {
            state = onGround ? "SuppressedGround" : "SuppressedAir";
        }
        else
        {
            state = onGround ? "Walk" : "Airborne";
        }

        var flags = new List<string>(2);
        if (_hitVisibleThisTick)
        {
            flags.Add("HIT");
            if (_pendingStrikeSnapshot is not null)
            {
                _pendingStrikeSnapshot.FirstIntegratedTick = _tick;
                _pendingStrikeSnapshot.FirstIntegratedVelX = vx;
                _pendingStrikeSnapshot.FirstIntegratedVelY = vy;
                _pendingStrikeSnapshot = null;
            }
            _hitVisibleThisTick = false;
        }

        if (!npc.active)
        {
            flags.Add("DEAD");
        }

        Csv.Append(_tick.ToString(CultureInfo.InvariantCulture)).Append(',')
            .Append("npc:").Append(_entityLabel).Append(',')
            .Append(localX.ToString("F4", CultureInfo.InvariantCulture)).Append(',')
            .Append(localY.ToString("F4", CultureInfo.InvariantCulture)).Append(',')
            .Append(vx.ToString("F4", CultureInfo.InvariantCulture)).Append(',')
            .Append(vy.ToString("F4", CultureInfo.InvariantCulture)).Append(',')
            .Append(onGround ? '1' : '0').Append(',')
            .Append(state).Append(',')
            .Append(string.Join('|', flags))
            .Append('\n');
    }

    public override void PostUpdateProjectiles()
    {
        if (!_scenarioActive || _scenario is null || _trackedNpcIndex < 0 || _tick >= _scenario.Ticks)
        {
            return;
        }

        NPC npc = Main.npc[_trackedNpcIndex];
        if (!npc.active)
        {
            return;
        }

        foreach (StrikeConfig strike in _scenario.Strikes)
        {
            if (strike.Tick != _tick)
            {
                continue;
            }

            int lifeBefore = npc.life;
            float posXBefore = npc.position.X - _originPxX;
            float posYBefore = npc.position.Y - _originPxY;
            float velXBefore = npc.velocity.X;
            float velYBefore = npc.velocity.Y;

            // Step 3 (Projectile phase) of tick t: matches ARCHITECTURE.md §6 hook-order contract.
            npc.SimpleStrikeNPC(
                damage: strike.Damage,
                hitDirection: strike.HitDirection,
                crit: strike.Crit,
                knockBack: strike.Knockback,
                damageType: DamageClass.Melee,
                damageVariation: false,
                luck: 0f,
                noPlayerInteraction: true);

            var snapshot = new StrikeSnapshot
            {
                AppliedAtTick = _tick,
                VisibleAtTick = _tick + 1,
                Damage = strike.Damage,
                Knockback = strike.Knockback,
                HitDirection = strike.HitDirection,
                Crit = strike.Crit,
                LifeBefore = lifeBefore,
                LifeAfter = npc.life,
                PosXBefore = posXBefore,
                PosYBefore = posYBefore,
                VelXBefore = velXBefore,
                VelYBefore = velYBefore,
                VelXImmediatelyAfter = npc.velocity.X,
                VelYImmediatelyAfter = npc.velocity.Y,
            };

            RecordedStrikes.Add(snapshot);
            _pendingStrikeSnapshot = snapshot;
            _hitVisibleThisTick = true;

            Console.WriteLine(
                $"[MLMC-TRACE] Strike applied in PostUpdateProjectiles(tick={_tick}): " +
                $"dmg={strike.Damage}, kb={strike.Knockback.ToString("F2", CultureInfo.InvariantCulture)}, dir={strike.HitDirection}, crit={strike.Crit}, " +
                $"life {lifeBefore}->{npc.life}, immediate vel=({npc.velocity.X.ToString("F4", CultureInfo.InvariantCulture)}, {npc.velocity.Y.ToString("F4", CultureInfo.InvariantCulture)})");
        }
    }

    private static void FinishAndShutdown(TraceScenario scenario)
    {
        SimStopwatch.Stop();
        _scenarioActive = false;
        _completed = true;

        string csvPath = _outputCsvPath!;
        string? dir = Path.GetDirectoryName(csvPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        // Write LF line endings consistently across platforms.
        File.WriteAllText(csvPath, Csv.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        string metaPath = Path.ChangeExtension(csvPath, ".meta.json");
        var meta = new TraceMetadata
        {
            TmlVersion = BuildInfo.tMLVersion.ToString(),
            TerrariaVersion = Main.versionNumber,
            ScenarioName = scenario.Name,
            ScenarioFile = scenario.ScenarioFileRelative ?? Path.GetFileName(Environment.GetEnvironmentVariable("MLMC_SCENARIO") ?? ""),
            CaptureMode = scenario.CaptureMode,
            LoadedMods = ModLoader.Mods.Select(m => $"{m.Name}@{m.Version}").OrderBy(s => s, StringComparer.Ordinal).ToList(),
            RecordedAtUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
            Seed = scenario.Seed,
            Ticks = _tick,
            WorldOriginTileX = _arenaOriginTileX,
            WorldOriginTileY = _arenaOriginTileY,
            ArenaWidthTiles = scenario.Arena.WidthTiles,
            ArenaHeightTiles = scenario.Arena.HeightTiles,
            FloorTopLocalPx = (scenario.Arena.HeightTiles - Math.Max(1, scenario.Arena.WallThicknessTiles)) * 16f,
            NpcId = scenario.Npc.NpcId,
            EntityLabel = _entityLabel,
            NpcWidth = _npcWidth,
            NpcHeight = _npcHeight,
            NpcLifeMax = _npcLifeMax,
            KnockBackResist = _npcKnockBackResist,
            SpawnLocalX = _spawnLocalX,
            SpawnLocalY = _spawnLocalY,
            SuppressVanillaAi = scenario.Npc.SuppressVanillaAi,
            ZeroGravityMultiplier = scenario.Npc.ZeroGravityMultiplier,
            PreAiReturnedFalse = _sawPreAiFalse,
            GravityMultiplierAppliedZero = _sawGravityZero,
            Strikes = RecordedStrikes,
            SimulationElapsedMs = SimStopwatch.ElapsedMilliseconds,
        };

        File.WriteAllText(metaPath, JsonSerializer.Serialize(meta, JsonOptions) + "\n", new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        Console.WriteLine($"[MLMC-TRACE] SUCCESS: Wrote '{csvPath}' ({_tick} ticks) and '{metaPath}' in {SimStopwatch.ElapsedMilliseconds} ms.");
        Netplay.SaveOnServerExit = false;
        Netplay.Disconnect = true;
    }

    private static void FailAndShutdown(Exception ex)
    {
        _scenarioActive = false;
        _completed = true;
        Console.WriteLine($"[MLMC-TRACE] ERROR: {ex}");
        Netplay.SaveOnServerExit = false;
        Netplay.Disconnect = true;
    }

    private static string ResolveEntityLabel(NpcConfig npc)
    {
        if (!string.IsNullOrWhiteSpace(npc.EntityLabel))
        {
            return npc.EntityLabel.Trim();
        }

        return npc.NpcId == NPCID.Zombie ? "zombie" : npc.NpcId.ToString(CultureInfo.InvariantCulture);
    }
}

internal sealed class TraceNpcController : GlobalNPC
{
    public override bool CheckActive(NPC npc)
    {
        if (TraceScenarioSystem.IsScenarioActive)
        {
            return false;
        }

        return base.CheckActive(npc);
    }

    public override bool PreAI(NPC npc)
    {
        if (!TraceScenarioSystem.IsScenarioActive || npc.whoAmI != TraceScenarioSystem.TrackedNpcIndex)
        {
            return true;
        }

        TraceScenario? scenario = TraceScenarioSystem.ActiveScenario;
        if (scenario is null)
        {
            return true;
        }

        if (scenario.Npc.ZeroGravityMultiplier)
        {
            npc.GravityMultiplier *= 0f;
            TraceScenarioSystem.MarkGravityZeroed();
        }

        if (scenario.Npc.SuppressVanillaAi)
        {
            TraceScenarioSystem.MarkPreAiSuppressed();
            return false;
        }

        return true;
    }
}
