# Architecture

> Status: **Draft v1 (Phase 0)**. Items marked **[VERIFY]** are design assumptions that a Phase 0 research task or spike must confirm or correct. Do not build on a **[VERIFY]** item without checking whether it has been resolved in [DECISIONS.md](DECISIONS.md).

## 1. Goals that drive the architecture

1. **Agent-friendly testability.** Most code will be written by AI agents. Almost every gameplay rule must be checkable by `dotnet test` in seconds, without launching Terraria.
2. **Global broadsword conversion.** Every broadsword (vanilla *and* other mods') gets a Rebellion-style moveset. That means a *data-driven moveset system* applied through `GlobalItem`, not per-item classes.
3. **Engine-boundary discipline.** Use official tModLoader hooks. IL edits and `On_` detours need a written decision (ADR) in [DECISIONS.md](DECISIONS.md). This keeps the 1.4.4 → 1.4.5 migration (`tModPorter`) cheap.
4. **Multiplayer-ready from day one.** Single-player ships first, but state must be serializable and changes must be expressible as events/packets.

## 2. The core pattern: functional core, imperative shell

```
┌───────────────────────── tModLoader process ─────────────────────────┐
│                                                                       │
│  Adapter layer ("shell")            Core layer ("functional core")    │
│  namespace MoonLordMayCry.Content   namespace MoonLordMayCry.Core     │
│  ───────────────────────────        ────────────────────────────────  │
│  GlobalItem / ModProjectile   ──►   Combo state machine, input buffer │
│  ModPlayer  (reads input)     ──►   Cancel windows, move definitions  │
│  GlobalNPC  (reads NPC state) ──►   Juggle / hitstun / launch physics │
│  ModSystem / UI               ──►   Style meter scoring & decay       │
│        ▲  writes results back  ◄──  returns new state + commands      │
└────────┼──────────────────────────────────────────────────────────────┘
         │
         │ same Core code, different host
         ▼
┌──────────────── dotnet test (no Terraria) ────────────────┐
│  MoonLordMayCry.Sim  — deterministic 60 Hz world that      │
│  calls Core exactly the way the adapter does                │
│  Tests: unit (Core) + scenario (Sim) + golden-trace checks  │
└────────────────────────────────────────────────────────────┘
```

**Rules:**
- **Core never references Terraria, tModLoader, XNA/FNA, or ReLogic types.** This is enforced by the compiler: the Core test build has no reference to `tModLoader.dll`, so any such reference breaks the build (see §4).
- **Core is deterministic.** No `Main.rand`, `DateTime`, `Stopwatch`, static mutable state, or frame-rate-dependent math. Randomness comes in through an injected `IRandomSource`. Time is measured only in **ticks** (60 ticks = 1 second).
- **Core takes plain data and returns plain data.** For example, `JuggleStep(BodyState body, JuggleState state, in JuggleTuning tuning) → (BodyState, JuggleState)`. It never holds a reference to an `NPC` or `Player`.
- **The adapter is thin.** It (1) copies game state into Core structs, (2) calls Core, (3) writes the results back and plays effects. If adapter code needs an `if` that encodes a gameplay rule, that rule belongs in Core.
- **Units match Terraria's:** positions in **pixels**, velocities in **pixels/tick**, accelerations in **pixels/tick²**, durations in **ticks**, 1 tile = **16 px**. Core never converts units. Tuning values are named constants or config records with the unit in the name, e.g. `LaunchVelocityPxPerTick`, `HitstunTicks`.
- **Vectors:** Core uses `System.Numerics.Vector2` (float, same semantics as XNA's `Vector2`). The adapter converts at the boundary through one helper (`VectorInterop`).

## 3. Planned solution layout

```
moon-lord-may-cry/
├─ MoonLordMayCry.sln
├─ Directory.Build.props              # shared C# settings (LangVersion 12, nullable, warnings)
├─ src/
│  ├─ tModLoader.targets               # shim → imports tMLMod.targets via a local path property [VERIFY]
│  ├─ tModLoader.local.props.example   # template; the real *.local.props is gitignored
│  └─ MoonLordMayCry/                  # THE MOD (folder name = internal mod name)
│     ├─ MoonLordMayCry.csproj
│     ├─ MoonLordMayCry.cs             # Mod class
│     ├─ build.txt, description.txt, icon.png
│     ├─ Core/                         # PURE C# — compiled into the mod AND into Core.Build
│     │  ├─ Abstractions/              # BodyState, IRandomSource, Tick, Facing...
│     │  ├─ Combat/                    # moveset defs, combo FSM, input buffer, cancel windows
│     │  ├─ Physics/                   # launch, juggle gravity, hitstun, bounce, stagger
│     │  └─ Style/                     # style meter (D–SSS) scoring, decay, penalties
│     ├─ Content/                      # ADAPTER — tModLoader-facing code
│     │  ├─ Items/  (GlobalItem broadsword conversion, swing projectiles)
│     │  ├─ NPCs/   (GlobalNPC juggle/hitstun adapter)
│     │  ├─ Players/(ModPlayer: input, combat state host)
│     │  ├─ Systems/(ModSystem, hook-order glue)
│     │  ├─ UI/     (style meter HUD)
│     │  └─ Net/    (ModPacket handlers)
│     ├─ Common/                       # adapter utilities (VectorInterop, config, debug draw)
│     ├─ Assets/                       # Textures/, Sounds/, Effects/ — ORIGINAL ASSETS ONLY
│     └─ Localization/en-US_Mods.MoonLordMayCry.hjson
├─ tests/
│  ├─ MoonLordMayCry.Core.Build/       # class library: <Compile Include="..\..\src\MoonLordMayCry\Core\**\*.cs" />
│  ├─ MoonLordMayCry.Sim/              # deterministic 60 Hz simulation harness (test infra)
│  ├─ MoonLordMayCry.Core.Tests/       # xUnit: pure unit tests of Core
│  ├─ MoonLordMayCry.Scenario.Tests/   # xUnit: Sim-driven scenario + golden-trace tests
│  └─ fixtures/traces/                 # golden traces recorded from the real game (CSV)
├─ tools/
│  └─ MoonLordMayCryTraceHarness/      # companion DEBUG mod, never published (see TESTING.md)
├─ docs/                               # this folder
└─ .github/                            # issue forms, PR template, CI
```

### Why Core lives *inside* the mod folder (ADR-0001)
tModLoader packages and compiles a mod from its own folder. Keeping Core as `src/MoonLordMayCry/Core/` means the mod always compiles it, whatever build path is used (CLI `dotnet build` or the in-game "Build + Reload"). `tests/MoonLordMayCry.Core.Build` then compiles **the same source files** as a standalone library **without** a tModLoader reference. That gives us:
- one copy of the code (no DLL shipping, no `dllReferences`)
- a compiler-enforced purity check (Core touching `Terraria.*` breaks the Core.Build project)
- CI can run every Core and Sim test **without tModLoader installed**.

**[VERIFY in SPIKE-1]:** (a) both CLI and in-game builds compile `Core/**` correctly; (b) the `src/tModLoader.targets` shim lets you build from the repo path, not only through the `ModSources` junction.

## 4. Purity enforcement (guardrail mechanics)
1. `MoonLordMayCry.Core.Build.csproj` has no tModLoader/FNA references, so a Terraria type in Core is a compile error.
2. A Core.Tests architecture test scans Core source files for banned tokens (`Terraria.`, `Microsoft.Xna`, `ReLogic`, `Main.rand`, `DateTime.Now`, `static` mutable fields) and fails with a message pointing to this doc.
3. Code review checklist item (see [AGENT_WORKFLOW.md](AGENT_WORKFLOW.md)).

## 5. Engine integration points (adapter responsibilities)

| Concern | Planned hook(s) | Notes |
| :--- | :--- | :--- |
| Broadsword detection & conversion | `GlobalItem.AppliesToEntity`, `SetDefaults` | Detect "broadsword" by heuristics (useStyle Swing + melee damage + not a projectile-only weapon + not a tool…), with an explicit allow/deny list in config. Detection rules are a Core function on an `ItemTraits` struct → unit-testable. |
| Swing execution | Held "swing projectile" (`ModProjectile`) spawned per move; item `noMelee = true` | Standard pattern in melee overhaul mods. The hitbox comes from the projectile, so arcs/timing are data-driven. **[VERIFY vs prior art]** |
| Input / combo / cancels | `ModPlayer.ProcessTriggers`, `ModKeybind`, `PreUpdate` | Raw input → `InputFrame` struct → Core input buffer. |
| Player motion (Stinger, aerial hang, Helm Breaker) | `ModPlayer.PreUpdateMovement` / `PostUpdateRunSpeeds` **[VERIFY best hook]** | Core returns desired velocity overrides; adapter applies them. |
| Enemy launch / juggle / hitstun | `GlobalNPC.PreAI` (return `false` while juggled to suppress vanilla AI), `PostAI`, `OnHitByProjectile` | Vanilla AI must not fight our velocity. While in a Core "controlled" state, PreAI returns false and the adapter applies Core-computed velocity. **[VERIFY]** whether vanilla collision/gravity still run after PreAI=false (see §6). |
| Bosses / knockback-immune | Same hooks; Core decides by `BodyState.KnockbackResist`, `IsBoss` | Bosses don't juggle. Stagger/poise and parry windows instead. |
| Hitstop | Freeze attacker swing progress + target for N ticks | Design is to be taken from prior art; must stay consistent in multiplayer. |
| Style meter | `ModPlayer` hosts `StyleState`; `ModSystem.ModifyInterfaceLayers` draws it | Scoring is pure Core. |
| Multiplayer | `ModPacket` + `NPC.netUpdate` | Core state structs need `Write/Read` round-trip tests. |

## 6. Hook-order contract (the Sim must mirror this)

The Sim harness is only trustworthy if it calls Core **in the same order** as the game. Research must confirm and correct this table. Until then it is a **[VERIFY]** assumption:

| Order within one game tick (assumed) | Sim equivalent |
| :--- | :--- |
| 1. Players update (input → `ModPlayer` hooks → item use) | `SimWorld.StepPlayers()` |
| 2. NPCs update: `PreAI` → vanilla `AI` (skipped if PreAI false) → `PostAI` → velocity/collision (`Collision.TileCollision`) → position += velocity | `SimWorld.StepNpcs()`, using an `IVanillaAiModel` per archetype |
| 3. Projectiles update: movement, then hit detection → `OnHitNPC` / knockback applied | `SimWorld.StepProjectiles()` |
| ⇒ A hit landed in step 3 of tick *t* first affects NPC motion in step 2 of tick *t+1* | Asserted by a dedicated Sim test |

A research task must also document: where vanilla applies knockback (`StrikeNPC` / `HitInfo` in 1.4.4) and how `knockBackResist` scales it; vanilla gravity and terminal velocity per AI style; whether gravity/collision run when `PreAI` returns false; and when `velocity` is reset by vanilla AI.

## 7. Moveset data model (direction, not final)
- A **Moveset** is a graph of **Moves**. A Move has: input condition (e.g. `Attack`, `Lock-on+Forward+Attack`, `Hold`, in-air flag), duration in ticks, **active-frame windows** (hitbox on), **cancel windows** (which move categories may interrupt at which ticks), hitbox shape/arc over time, and **on-hit effects** (damage multiplier, launch vector, hitstun ticks, hitstop ticks, style points).
- Moves are **data** (C# records in Core, or later JSON). The FSM is generic. The Rebellion-parallel moveset is just one data set. Scaling per weapon (size, speed, damage) is a pure function of `ItemTraits`.
- Feature specs describe moves in a standard **move table** (see the issue template), so implementers can't misread the timings.

## 8. Non-goals for now
- Headless-client automated playtesting on every PR (too slow; see [TESTING.md](TESTING.md) L3).
- IL edits of vanilla melee code (only with an ADR).
- Content beyond the v0.1 vertical slice.
