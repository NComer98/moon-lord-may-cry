# Architecture

> Status: **Phase 0 Verified Design (v1.2)**. Static research and runtime spikes ([#1](https://github.com/NComer98/moon-lord-may-cry/issues/1), [#2](https://github.com/NComer98/moon-lord-may-cry/issues/2), [#3](https://github.com/NComer98/moon-lord-may-cry/issues/3)) verified all build paths, hook orders, and post-AI physics behaviors against tModLoader 1.4.4.9 (`2026.10.3.1` stable). Architectural decisions live in [DECISIONS.md](DECISIONS.md).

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
- **Units match Terraria's:** positions in **pixels**, velocities in **pixels/tick**, accelerations in **pixels/tick²**, durations in **ticks**, 1 tile = **16 px**, `+Y` is **down**. Core never converts units. Tuning values are named constants or config records with the unit in the name, e.g. `LaunchVelocityPxPerTick`, `HitstunTicks`.
- **Vectors:** Core uses `System.Numerics.Vector2` (float, same semantics as XNA's `Vector2`). The adapter converts at the boundary through one helper (`VectorInterop`).
- **Dual-compiler hygiene (`src/MoonLordMayCry/**`):** tModLoader's in-game "Build + Reload" (`ModCompile.CompileMod` → `RoslynCompile`) compiles every `*.cs` file recursively and **ignores `.csproj` and `Directory.Build.props`**. Therefore, every `.cs` file inside `src/MoonLordMayCry/` must include `#nullable enable` at the top and explicit `using` statements (never rely on `ImplicitUsings` or `.csproj` `<Compile Remove>`; file exclusions must live in `build.txt`'s `buildIgnore`).

## 3. Planned solution layout

```
moon-lord-may-cry/
├─ MoonLordMayCry.sln
├─ Directory.Build.props              # shared C# settings (LangVersion 12, nullable, explicit usings)
├─ src/
│  ├─ tModLoader.targets               # shim → imports tMLMod.targets + quotes paths with spaces
│  ├─ tModLoader.local.props.example   # template; the real *.local.props is gitignored
│  └─ MoonLordMayCry/                  # THE MOD (folder name = internal mod name)
│     ├─ MoonLordMayCry.csproj         # keeps <Import Project="..\tModLoader.targets" />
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
│  └─ fixtures/
│     ├─ scenarios/                    # JSON scenario definitions for L3 TraceHarness
│     └─ traces/                       # golden traces recorded from the real game (CSV + .meta.json)
├─ tools/
│  └─ MoonLordMayCryTraceHarness/      # companion DEBUG mod + runner script, never published
├─ docs/                               # this folder
└─ .github/                            # issue forms, PR template, CI
```

### Why Core lives *inside* the mod folder (ADR-0001)
tModLoader packages and compiles a mod from its own folder (`ModCompile.BuildModCommandLine` accepts any mod folder path, not only `ModSources`, and `SourceManagement` expects `<Import Project="..\tModLoader.targets" />`). Keeping Core as `src/MoonLordMayCry/Core/` means the mod always compiles it, whatever build path is used (CLI `dotnet build` with `-eac`, or in-game `RoslynCompile` across `*.cs`). `tests/MoonLordMayCry.Core.Build` compiles **the same source files** as a standalone library **without** a tModLoader reference. That gives us:
- one copy of the code (no DLL shipping, no `dllReferences`)
- a compiler-enforced purity check (Core touching `Terraria.*` breaks the Core.Build project)
- CI can run every Core and Sim test **without tModLoader installed**.

Note: stock `tMLMod.targets` passes `$(ProjectDir)` and `$(TargetPath)` unquoted to `tModLoader.dll -server -build`, so `src/tModLoader.targets` overrides `BuildMod` with properly quoted paths to support repository paths containing spaces (verified across junction `-eac`, repo-direct `-eac`, and non-`-eac` `RoslynCompile` builds in SPIKE-1 [#1](https://github.com/NComer98/moon-lord-may-cry/issues/1)).

## 4. Purity enforcement (guardrail mechanics)
1. `MoonLordMayCry.Core.Build.csproj` has no tModLoader/FNA references, so a Terraria type in Core is a compile error.
2. A Core.Tests architecture test scans Core source files for banned tokens (`Terraria.`, `Microsoft.Xna`, `ReLogic`, `Main.rand`, `DateTime.Now`, `DateTime.UtcNow`, `Stopwatch`, static mutable fields) and verifies `#nullable enable` is present at the top of every Core `.cs` file, failing with a message pointing to this doc.
3. Code review checklist item (see [AGENT_WORKFLOW.md](AGENT_WORKFLOW.md)).

## 5. Engine integration points (adapter responsibilities)

| Concern | Verified hook(s) | Notes & Citations |
| :--- | :--- | :--- |
| Broadsword detection & conversion | `GlobalItem.AppliesToEntity`, `SetDefaults`, `CanHitNPC` | Pure Core classifier on `ItemTraits`: `useStyle == ItemUseStyleID.Swing`, `DamageType.CountsAsClass(DamageClass.Melee)`, `damage > 0`, `!noUseGraphic`, `!channel`, non-tool (`pick/axe/hammer == 0`), non-placeable (`createTile < 0 && createWall < 0`), `!noMelee` (unless explicitly allowlisted for 1.4.4 reworked wave swords), plus `ModConfig` allow/deny lists (ADR-0007). |
| Swing execution | Held `ModProjectile` (`player.heldProj = proj.whoAmI`); suppress vanilla melee hit & `ItemID.Sets.SkipsInitialUseSound` | Confirmed via prior-art review (ADR-0007): 100% official hooks (zero IL edits), `tileCollide = false`, `penetrate = -1`, `usesLocalNPCImmunity = true`, `localNPCHitCooldown = -1`, `Colliding()` per-move arc/line/cone shapes, `CutTiles()` delegation, and clean cancel/swap teardown. |
| Input / combo / cancels | `ModPlayer.ProcessTriggers`, `ModKeybind`, `PreUpdate` | Raw input → `InputFrame` struct → Core input buffer (with TTL and minimum move commitment). |
| Player motion (Stinger, aerial hang, Helm Breaker) | `ModPlayer.PreUpdateMovement` | Confirmed (`Player.cs.patch:4941`, `ExampleShield.cs:84`): runs *after* vanilla `HorizontalMovement()`, wings, and gravity, and *immediately before* position integration and tile collision. (`PostUpdateRunSpeeds` is only for passive speed caps.) |
| Enemy launch / juggle / hitstun | `GlobalNPC.ModifyHitByProjectile`, `OnHitByProjectile`, `PreAI`, `PostAI`, `CanHitPlayer` | Verified empirically in SPIKE-2 ([#2](https://github.com/NComer98/moon-lord-may-cry/issues/2)): returning `false` from `PreAI` skips AI walk/friction while post-AI gravity (`+0.30 px/tick²`) and solid tile collision **still run**, and setting `npc.GravityMultiplier *= 0f` in `PreAI` **completely zeroes post-AI gravity**. For Core-controlled launches/juggles, `ModifyHitByProjectile` calls `modifiers.DisableKnockback()`, `PreAI` returns `false` with `npc.GravityMultiplier *= 0f` (guarding `npc.noTileCollide`), and `CanHitPlayer` returns `false`. |
| Bosses & multi-segment exclusions | Pure Core `NpcTraits` classifier | Never check `npc.boss` alone: check `npc.boss \|\| NPCID.Sets.ShouldBeCountedAsBoss[npc.type]` (catches Eater of Worlds / Skeletron hands) and exclude multi-segment/worm NPCs (`npc.realLife >= 0`, `npc.aiStyle == NPCAIStyleID.Worm`), `noTileCollide` ghosts/worms, `knockBackResist == 0f`, `townNPC`, and `immortal` from launching. Bosses route to stagger/poise & parry instead. |
| Hitstop & camera shake | Core `HitstopTicks` timers + `ModSystem.ModifyScreenPosition` | **Entity-local tick hitstop** (pauses attacker move timer/motion and target physics for `N` ticks; never `Thread.Sleep` or global time-scale). Screen shake uses official `PunchCameraModifier` scaled by client `ModConfig`. |
| Style meter | `ModPlayer` hosts `StyleState`; `[Autoload(Side = ModSide.Client)]` `ModSystem.ModifyInterfaceLayers` | Scoring/decay in pure Core; lightweight direct `SpriteBatch` HUD layer (`InterfaceScaleType.UI`) with client `ModConfig` anchor offsets. |
| Multiplayer | `ModPacket` + `NPC.netUpdate` + `SendExtraAI`/`ReceiveExtraAI` | Core state structs implement `BinaryWriter`/`BinaryReader` round-trip serialization tested at L0. |

## 6. Hook-order contract (the Sim mirrors this)

Verified against `Main.DoUpdateInWorld` (`Main.cs.patch:2805-2894`):

| Order within one game tick (verified) | Engine details | Sim equivalent |
| :--- | :--- | :--- |
| 1. Players update | `PreUpdatePlayers` → `Player.Update` (`ProcessTriggers` → `PreUpdate` → movement/gravity → `PreUpdateMovement` → tile collision → item check → `PostUpdate`) → `PostUpdatePlayers` → `_gameUpdateCount++` | `SimWorld.StepPlayers()` |
| 2. NPCs update | `PreUpdateNPCs` → `NPC.UpdateNPC` (`ResetEffects` → `UpdateNPC_UpdateGravity` resets `GravityMultiplier = 1` → buffs → `PreAI` [non-short-circuiting `&=`] → vanilla `AI` [skipped if `PreAI` false] → `PostAI` [always runs] → post-AI gravity & tile collision → `position += velocity`) → `PostUpdateNPCs` | `SimWorld.StepNpcs()`, using an `IVanillaAiModel` per archetype |
| 3. Projectiles update | *(after Gores)* `PreUpdateProjectiles` → `Projectile.Update` (movement, then hit detection → `ModifyHitByProjectile` → `StrikeNPC(HitInfo)` → `OnHitByProjectile`) → `PostUpdateProjectiles` *(followed by Items, Dusts, Time)* | `SimWorld.StepProjectiles()` |
| **Tick-boundary invariant** | **A hit resolved in step 3 of tick *t* mutates NPC velocity in tick *t* and first integrates into NPC position in step 2 of tick *t+1*.** | Asserted by `ProjectileStepHit_OnTickT_FirstDisplacesNpcPositionOnTickTPlusOne` |

**Knockback pipeline notes (1.4.4):** `NPC.GetIncomingStrikeModifiers` scales `modifiers.Knockback *= knockBackResist` (and calls `DisableKnockback()` when `knockBackResist == 0f`); `HitModifiers.ToHitInfo` produces final `HitInfo.Knockback`; `NPC.StrikeNPC` applies staggered knockback falloff and a 40% critical-hit bonus (`NPC.TML.Hit.cs:231-295`). Exact vanilla knockback impulse and horizontal decay curves for `GroundedFighterModel` are calibrated empirically from SPIKE-2's golden trace ([#2](https://github.com/NComer98/moon-lord-may-cry/issues/2)), never copied from decompiled source.

## 7. Moveset data model (direction, not final)
- A **Moveset** is a graph of **Moves**. A Move has: input condition (e.g. `Attack`, `Lock-on+Forward+Attack`, `Hold`, in-air flag), duration in ticks, **active-frame windows** (hitbox on), **cancel windows** (which move categories may interrupt at which ticks), hitbox shape/arc over time, and **on-hit effects** (damage multiplier, launch vector, hitstun ticks, hitstop ticks, style points).
- Moves are **data** (C# records in Core, or later JSON). The FSM is generic. The Rebellion-parallel moveset is just one data set. Scaling per weapon (size, speed, damage) is a pure function of `ItemTraits`.
- Feature specs describe moves in a standard **move table** (see the issue template), so implementers can't misread the timings.

## 8. Non-goals for now
- Headless-client automated playtesting on every PR (too slow; see [TESTING.md](TESTING.md) L3).
- IL edits of vanilla melee code (only with an ADR).
- Content beyond the v0.1 vertical slice.
