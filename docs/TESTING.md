# Testing Strategy

> Status: **Draft v1 (Phase 0)**. **[VERIFY]** marks assumptions that a spike must confirm.

Agents need **objective, fast, readable pass/fail signals**. This project is built so that nearly every gameplay rule can be checked by `dotnet test` in seconds, with the real game used only to **calibrate** and **confirm** that simulation.

## 1. Test layers

| Layer | What | Runs where | Speed | Catches | Misses |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **L0 Unit** | Pure Core functions: combo FSM transitions, input buffer, cancel windows, style math, launch/juggle formulas, broadsword detection, packet round-trips | `MoonLordMayCry.Core.Tests` · CI | ms | Logic and math errors, edge cases | Anything about the game's own behavior |
| **L1 Scenario** | Multi-tick scenarios in the deterministic **Sim**: "Stinger closes 10 tiles in ≤ 12 ticks", "High Time keeps a zombie airborne ≥ 40 ticks", "EoC is never launched" | `MoonLordMayCry.Scenario.Tests` · CI | ms–s | Timing, interactions between systems, hook-order bugs (if the Sim mirrors the order correctly) | Places where the Sim differs from the real game |
| **L2 Golden-trace calibration** | Sim replays a scenario recorded from the real game and must match its trace within tolerance | `MoonLordMayCry.Scenario.Tests` · CI | ms–s | Sim drifting from real vanilla physics | Behaviors never recorded |
| **L3 In-game automated** | The **TraceHarness** companion mod runs scripted scenarios on a headless dedicated server and writes traces | Local, on demand | ~1–3 min/run **[VERIFY]** | Real engine behavior; adapter wiring | Rendering, feel, client-only code |
| **L4 Human playtest** | You play it | Milestones only | Slow | Game feel, fun, visuals, audio | — |

**Every feature spec must say which layers are required.** The default for gameplay features is **L0 + L1**. Add **L2/L3** when the feature depends on vanilla physics we haven't calibrated yet.

## 2. The Sim (`tests/MoonLordMayCry.Sim`)

A small deterministic world that **hosts Core the same way the adapter does**.

- **Fixed 60 Hz ticks.** Same units as Terraria (px, px/tick, ticks).
- **`SimWorld`**: a tile grid (bool solid + platform flag, 16 px tiles), a list of `SimBody` (player / npc / projectile roles), and a tick counter.
- **Step order mirrors the hook-order contract** in [ARCHITECTURE.md §6](ARCHITECTURE.md#6-hook-order-contract-the-sim-must-mirror-this). Changing the order requires updating that contract and its dedicated test.
- **Vanilla behavior models (`IVanillaAiModel`)** are *behavioral approximations* of vanilla archetypes, written from documented, observed, and recorded behavior: `GroundedFighterModel` (zombie-like), `FlyerModel` (demon-eye-like), `BossModel` (knockback-immune, EoC-like). **Never transcribe decompiled Terraria code.** Each model's constants are calibrated by L2 traces, and their origin is noted in a comment (e.g. `// calibrated: fixtures/traces/zombie_knockback_right.csv`).
- **Collision:** AABB vs tile grid (solid floors, walls, ceilings, one-way platforms). Slopes, liquids and half-blocks are out of scope until a spec needs them.
- **Determinism:** seeded `IRandomSource`. Same seed + same inputs ⇒ byte-identical trace.
- **Fluent scenario API** (target shape):

```csharp
var sim = SimWorld.FlatArena(widthTiles: 60, heightTiles: 30);
var player = sim.SpawnPlayer(tileX: 10, onGround: true).WithBroadsword(BroadswordPresets.Rebellionish);
var zombie = sim.SpawnNpc(NpcArchetype.GroundedFighter, tileX: 14);

sim.Input(player).Press(Input.Attack).At(tick: 0)
                 .Hold(Input.LockOn).Press(Input.Back, Input.Attack).At(tick: 30); // High Time

var trace = sim.Run(ticks: 120);

trace.Of(zombie).Should().BeAirborneBetween(tick: 33, tick: 75)
                .And().ReachApexHeightAtLeastPx(4 * 16);
```

## 3. Traces: the shared language of Sim, game, and agents

A **trace** is a per-tick table, stored as CSV so agents and humans can diff it:

```
tick,entity,x,y,vx,vy,onGround,state,flags
0,npc:zombie,224.00,432.00,0.00,0.00,1,Walk,
1,npc:zombie,224.00,432.00,0.00,0.00,1,Walk,
33,npc:zombie,226.50,420.10,0.50,-11.20,0,Launched,HIT
```

- **Golden traces** (from the real game, via TraceHarness) live in `tests/fixtures/traces/<scenario>.csv`, each with a sidecar `<scenario>.meta.json` (tModLoader version, scenario script, date, tolerances).
- **Comparison** uses per-column tolerances (default `±0.5 px` position, `±0.05 px/tick` velocity, landing/state-change ticks `±1`). On failure, the test prints a **readable diff table** of the first N diverging ticks. Never print a bare "assert failed".
- **Snapshot traces** (Sim output for our own features) may be approved snapshots (e.g. with the Verify library **[VERIFY choice]**). Updating a snapshot requires a stated reason in the PR ("intentional change: launch velocity tuned per #42").

## 4. TraceHarness: agentic golden-trace capture (L3)

A **separate debug-only mod** (`tools/MoonLordMayCryTraceHarness`), never published, which:
1. Loads on a **headless tModLoader dedicated server** started by an agent via CLI with a dedicated test world **[VERIFY CLI flags, Steam requirement]**.
2. Reads a **scenario file** (`tests/fixtures/scenarios/<name>.json`): arena layout, NPC type & spawn point, scripted hits (`tick`, `damage`, `knockback`, `direction`), duration, RNG seed, and whether the main mod is enabled.
3. Builds the arena (`WorldGen` tile placement), prevents despawn (keeps `timeLeft` topped up and seeds `Main.rand` where possible **[VERIFY: NPC behavior with zero players]**), applies hits through the official strike API, logs every tick, writes `<name>.csv` + `.meta.json`, then shuts the server down.
4. Two capture modes: **vanilla** (main mod disabled, which calibrates Sim vanilla models) and **modded** (main mod enabled, which checks that adapter + Core behave in-engine like they do in the Sim).

Player-side traces (player physics, swings) without a real client are **unproven**. A spike evaluates a dummy-player approach. Until then, player-side behavior relies on L1 plus L4 checks.

## 5. Test conventions
- **Naming:** `Subject_Condition_ExpectedResult`, e.g. `HighTime_OnGroundedFighter_LaunchesAtLeast4Tiles`. Scenario tests include the spec's acceptance-criterion ID: `[Trait("AC", "#42-AC3")]`.
- **One acceptance criterion ⇒ at least one test** tagged with its ID. QA checks the mapping.
- **No sleeps, no wall-clock time, no randomness without a seed, no file-system state between tests.**
- **Tuning constants** come from the same records the game uses. Tests assert on *behavior* ("airborne ≥ 40 ticks"), not on echoing constants back.
- **Never weaken, skip, or delete a failing test to get green.** If a test is wrong, say why in the PR and get QA sign-off.
- **Commands:** `dotnet test tests/MoonLordMayCry.Core.Tests` (L0), `dotnet test tests/MoonLordMayCry.Scenario.Tests` (L1/L2), `dotnet test` from the root (all CI layers). L3 has its own script, documented when SPIKE-2 lands.

## 6. CI
GitHub Actions runs `dotnet build` + `dotnet test` for `tests/**` on every PR. **No tModLoader install is needed**, because Core.Build, Sim, and the test projects never reference it. Building the actual `.tmod` in CI is optional and deferred.
