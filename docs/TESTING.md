# Testing Strategy

> Status: **Phase 0 Verified Design (v1.2)**. Headless L3 `TraceHarness` and initial golden trace (`tests/fixtures/traces/zombie_knockback_right.csv`) are live and verified in SPIKE-2 ([#2](https://github.com/NComer98/moon-lord-may-cry/issues/2)).

Agents need **objective, fast, readable pass/fail signals**. This project is built so that nearly every gameplay rule can be checked by `dotnet test` in seconds, with the real game used only to **calibrate** and **confirm** that simulation.

## 1. Test layers

| Layer | What | Runs where | Speed | Catches | Misses |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **L0 Unit** | Pure Core functions: combo FSM transitions, input buffer, cancel windows, style math, launch/juggle formulas, broadsword/NPC trait detection, packet round-trips | `MoonLordMayCry.Core.Tests` · CI | ms | Logic and math errors, edge cases | Anything about the game's own behavior |
| **L1 Scenario** | Multi-tick scenarios in the deterministic **Sim**: "Stinger closes 10 tiles in ≤ 12 ticks", "High Time keeps a zombie airborne ≥ 40 ticks", "EoC is never launched" | `MoonLordMayCry.Scenario.Tests` · CI | ms–s | Timing, interactions between systems, hook-order bugs | Places where the Sim differs from the real game |
| **L2 Golden-trace calibration** | Sim replays a scenario recorded from the real game and must match its trace within tolerance | `MoonLordMayCry.Scenario.Tests` · CI | ms–s | Sim drifting from real vanilla physics | Behaviors never recorded |
| **L3 In-game automated** | The **TraceHarness** companion mod runs scripted scenarios on a headless dedicated server (`-tmlsavedirectory` isolated) and writes traces | Local, on demand | **~5.6 s warm** / **~23.2 s cold** worldgen (measured in [#2](https://github.com/NComer98/moon-lord-may-cry/issues/2)) | Real engine behavior; adapter wiring | Rendering, feel, client-only code |
| **L4 Human playtest** | You play it | Milestones only | Slow | Game feel, fun, visuals, audio | — |

**Every feature spec must say which layers are required.** The default for gameplay features is **L0 + L1**. Add **L2/L3** when the feature depends on vanilla physics we haven't calibrated yet.

## 2. The Sim (`tests/MoonLordMayCry.Sim`)

A small deterministic world that **hosts Core the same way the adapter does** (specified for v0 in [#4](https://github.com/NComer98/moon-lord-may-cry/issues/4)).

- **Fixed 60 Hz ticks.** Same units as Terraria (px, px/tick, ticks; 16 px/tile; `+Y` down).
- **`SimWorld`**: a tile grid (`Air`, `Solid`, one-way `Platform`, 16 px tiles), a list of `SimBody` (player / npc / projectile roles), scheduled actions/hits, and a tick counter.
- **Step order mirrors the hook-order contract** in [ARCHITECTURE.md §6](ARCHITECTURE.md#6-hook-order-contract-the-sim-mirrors-this). Changing the order requires updating that contract and its dedicated test.
- **Vanilla behavior models (`IVanillaAiModel`)** are *behavioral approximations* of vanilla archetypes, written from documented, observed, and recorded behavior: `GroundedFighterModel` (zombie-like), and later `FlyerModel` (demon-eye-like) and `BossModel` (knockback-immune, EoC-like). **Never transcribe decompiled Terraria code.** Each model's constants are calibrated by L2 traces, and their origin is noted in a comment (e.g. `// calibrated: fixtures/traces/zombie_knockback_right.csv`).
- **Collision:** AABB vs tile grid (solid floors, walls, ceilings, one-way platforms). Slopes, liquids and half-blocks are out of scope until a spec needs them. (Optional local cross-check against `Collision.TileCollision` is evaluated in SPIKE-3 [#3](https://github.com/NComer98/moon-lord-may-cry/issues/3).)
- **Determinism:** seeded `IRandomSource`. Same seed + same inputs ⇒ byte-identical trace.
- **Fluent scenario API** (built directly into `MoonLordMayCry.Sim` per ADR-0009, no commercial-licensed assertion dependency):

```csharp
var sim = SimWorld.FlatArena(widthTiles: 60, heightTiles: 30);
var zombie = sim.SpawnNpc(NpcArchetype.GroundedFighter, tileX: 14);
// Combat player/input fluent extensions attach here once moveset specs land:
// var player = sim.SpawnPlayer(tileX: 10, onGround: true).WithBroadsword(...);

var trace = sim.Run(ticks: 120);

trace.Of(zombie).Should().StayOnGround();
```

## 3. Traces: the shared language of Sim, game, and agents

A **trace** is a per-tick table, stored as CSV (`InvariantCulture`) so agents and humans can diff it:

```
tick,entity,x,y,vx,vy,onGround,state,flags
0,npc:zombie,224.00,432.00,0.00,0.00,1,Walk,
1,npc:zombie,224.00,432.00,0.00,0.00,1,Walk,
33,npc:zombie,226.50,420.10,0.50,-11.20,0,Launched,HIT
```

- **Golden traces** (from the real game, via TraceHarness) live in `tests/fixtures/traces/<scenario>.csv`, each with a sidecar `<scenario>.meta.json` (tModLoader version, scenario script, date, capture mode, tolerances).
- **Comparison (`TraceComparer`, ADR-0008)** uses a custom built-in deterministic CSV comparer (rather than `Verify` NuGet) with per-column tolerances (default `±0.5 px` position, `±0.05 px/tick` velocity, landing/state-change ticks `±1`). On failure, `TraceComparer` prints a **readable diff table** of the first N diverging ticks. Never print a bare "assert failed".
- **Snapshot traces** (Sim output for our own features) use the same CSV format + `TraceComparer`. Updating an approved trace fixture requires a stated reason in the PR ("intentional change: launch velocity tuned per #42").

## 4. TraceHarness: agentic golden-trace capture (L3)

A **separate debug-only mod** (`tools/MoonLordMayCryTraceHarness`), never published (tracked in SPIKE-2 [#2](https://github.com/NComer98/moon-lord-may-cry/issues/2) and ADR-0008), which:
1. **Launches headless & isolated via CLI:** invokes `dotnet tModLoader.dll -server -nosteam -tmlsavedirectory <isolatedSaveDir> -config <cfg> -world <wld> -autocreate 1 -worldname MLMCTrace -seed 12345 -noupnp -port 7788 -maxplayers 1 -autoshutdown` directly from the tModLoader install directory (`DOTNET_ROLL_FORWARD=Disable`), bypassing interactive wrapper scripts. `Program.SetSavePath()` points both `SavePath` and `SavePathShared` to `<isolatedSaveDir>`, ensuring real user worlds, configs, and `Mods/enabled.json` are never touched.
2. **Reads a scenario file** via `MLMC_SCENARIO` environment variable (`tests/fixtures/scenarios/<name>.json`): arena layout, NPC type & spawn point, scripted hits (`tick`, `damage`, `knockback`, `direction`), duration, RNG seed, and capture mode.
3. **Drives deterministic zero-client ticks:** `Main.DedServ_PostModLoad` pauses `Game.Update` when `Netplay.HasClients == false`, but fires `Main.OnTickForThirdPartySoftwareOnly` unconditionally on the server main thread every iteration. `TraceHarness` hooks that event after world load to drive uncapped world ticks (ADR-0008), returns `false` from `GlobalNPC.CheckActive(NPC)` to prevent zero-player despawning, seeds `Main.rand = new UnifiedRandom(seed)`, clears/builds the flat brick arena (`Tile.ClearEverything`, `WorldGen.PlaceTile`, `WorldGen.SquareTileFrame`), applies hits via `NPC.SimpleStrikeNPC` / `StrikeNPC`, logs every tick in `ModSystem.PostUpdateNPCs`, writes `<name>.csv` + `.meta.json`, and exits cleanly with `Netplay.SaveOnServerExit = false; Netplay.Disconnect = true;`.
4. **Two capture modes** (controlled by `<isolatedSaveDir>/Mods/enabled.json`): **vanilla** (`["MoonLordMayCryTraceHarness"]`, calibrating Sim vanilla models) and **modded** (`["MoonLordMayCry", "MoonLordMayCryTraceHarness"]`, checking adapter + Core integration in-engine).

Player-side traces (player physics, swings) without a real client remain out of scope for v0 (mutating `Main.player[0].active` directly is overwritten by `Netplay.UpdateConnectedClients()`). Until a loopback dummy client is ever needed, player-side behavior relies on L1 plus L4 checks.

## 5. Test conventions
- **Naming:** `Subject_Condition_ExpectedResult`, e.g. `HighTime_OnGroundedFighter_LaunchesAtLeast4Tiles`. Scenario tests include the spec's acceptance-criterion ID: `[Trait("AC", "#42-AC3")]`.
- **One acceptance criterion ⇒ at least one test** tagged with its ID. QA checks the mapping.
- **No sleeps, no wall-clock time, no randomness without a seed, no file-system state between tests.**
- **Tuning constants** come from the same records the game uses. Tests assert on *behavior* ("airborne ≥ 40 ticks"), not on echoing constants back.
- **Never weaken, skip, or delete a failing test to get green.** If a test is wrong, say why in the PR and get QA sign-off.
- **Commands:** `dotnet test tests/MoonLordMayCry.Core.Tests` (L0), `dotnet test tests/MoonLordMayCry.Scenario.Tests` (L1/L2), `dotnet test MoonLordMayCry.CI.slnf` (all CI layers without tModLoader). L3 golden-trace capture: `powershell -ExecutionPolicy Bypass -File tools/run-trace-harness.ps1 -Scenario tests/fixtures/scenarios/<name>.json` (optional `-Mode vanilla|modded`, `-ColdWorld`).

## 6. CI
GitHub Actions (`.github/workflows/ci.yml`) runs `dotnet build` + `dotnet test` for `tests/**` (`MoonLordMayCry.CI.slnf`) on `ubuntu-latest` with `.NET 8.0.x` on every push and PR. **No tModLoader install is needed**, because `Core.Build`, `Sim`, and the test projects never reference it. Building the `.tmod` in CI is deferred.
