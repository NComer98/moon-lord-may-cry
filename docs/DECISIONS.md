# Decision Log (Lightweight ADRs)

Format: **ID — Title** · Status (Proposed / Accepted / Superseded) · Date · Context → Decision → Consequences. Append new entries; don't rewrite history. Supersede instead.

---

### ADR-0001 — Core lives inside the mod folder; tests compile it separately
**Status:** Accepted (verified in [#1](https://github.com/NComer98/moon-lord-may-cry/issues/1)) · 2026-12-31
**Context:** tModLoader compiles and packages a mod from its folder. We want pure, tModLoader-free logic that can be tested in CI without Terraria. Static inspection of `ModCompile.cs` showed CLI `dotnet build` packages the `-eac` precompiled DLL while in-game Build + Reload (`RoslynCompile`) recursively compiles every `*.cs` while ignoring `.csproj` and `Directory.Build.props`, and stock `tMLMod.targets` leaves `$(ProjectDir)` / `$(TargetPath)` unquoted.
**Decision:** Core source lives at `src/MoonLordMayCry/Core/`. `tests/MoonLordMayCry.Core.Build` compiles those same files (linked `<Compile Include>`) with no tModLoader reference. Every `.cs` file in `src/MoonLordMayCry/**` uses explicit `using` statements and `#nullable enable`, exclusions live in `build.txt` `buildIgnore`, and `src/tModLoader.targets` quotes `$(ProjectDir)` and `$(TargetPath)` in `BuildMod`.
**Consequences:** One copy of the code, no DLL shipping, compiler-enforced purity, CI without tModLoader, and compatibility with both CLI builds (even in paths with spaces) and in-game Roslyn builds (verified with `0` warnings and `0` errors across all three build paths in SPIKE-1 [#1](https://github.com/NComer98/moon-lord-may-cry/issues/1)).

### ADR-0002 — Layered testing with a deterministic Sim calibrated by golden traces
**Status:** Accepted · 2026-12-31
**Context:** Agent-written code needs fast, objective checks. Full in-game automation per change is too slow. A from-scratch copy of vanilla is a maintenance trap and an IP risk.
**Decision:** L0 unit + L1 Sim scenarios on every PR. L2 golden-trace comparison keeps the Sim honest. L3 headless in-game capture via the TraceHarness companion mod runs on demand. L4 human playtests at milestones. See [TESTING.md](TESTING.md).
**Consequences:** The Sim only approximates vanilla behavior. Any feature relying on uncalibrated vanilla behavior must add a trace.

### ADR-0003 — Official hooks over IL/detours
**Status:** Accepted · 2026-12-31
**Decision:** Use `ModItem`/`GlobalItem`/`ModProjectile`/`ModPlayer`/`GlobalNPC`/`ModSystem` hooks. IL edits and `On_` detours need their own ADR.
**Consequences:** Cheaper 1.4.5 migration via `tModPorter`. Some behaviors need explicit hook hygiene (e.g. `PreAI` returning `false` + `GravityMultiplier *= 0f` + `CanHitPlayer => false` during juggle).

### ADR-0004 — Target tModLoader 1.4.4 stable
**Status:** Accepted · 2026-12-31
**Context:** As of Dec 2026, 1.4.5 is only on a `1.4.5-dev` beta branch. Local install: 1.4.4.9 (2026.10 stable), net8.0, C# 12.
**Decision:** Build against 1.4.4 stable. Revisit when 1.4.5 reaches stable.

### ADR-0005 — Licensing: All Rights Reserved (source-available)
**Status:** Accepted · 2026-12-31
**Decision:** Public repo, All Rights Reserved. The license may be loosened later (GPLv3 with a Terraria linking exception, or MIT). It cannot be tightened for versions already released under a looser license.

### ADR-0006 — Global broadsword conversion via data-driven movesets
**Status:** Accepted (direction) · 2026-12-31
**Decision:** All broadswords (vanilla + modded, detected by testable heuristics + config allow/deny lists) use a shared, data-driven moveset paralleling Rebellion's. Moves are data. The FSM is generic.

### ADR-0007 — Held `ModProjectile` swing execution and pure Core trait classifiers
**Status:** Accepted · 2026-12-31
**Context:** Prior-art survey of 11 open-source 1.4.4 mods compared modifying vanilla `UseStyle`/`UseItemFrame` (which required 3 IL edits in `TerrariaOverhaul` and ties hitboxes to axis-aligned swing rectangles) against spawning a held `ModProjectile` (`player.heldProj`, `usesLocalNPCImmunity = true`, `localNPCHitCooldown = -1`). It also surfaced severe pitfalls around 1.4.4 reworked wave swords and launching multi-segment worms / boss parts.
**Decision:** Execute converted broadsword moves via a held `ModProjectile` using official hooks only (ADR-0003). Classify items (`ItemTraits`) and NPCs (`NpcTraits`, explicitly checking `npc.boss || NPCID.Sets.ShouldBeCountedAsBoss[npc.type]`, `npc.realLife >= 0`, `NPCAIStyleID.Worm`, and `noTileCollide`) in pure, unit-tested Core functions backed by `ModConfig` allow/deny overrides.
**Consequences:** Zero IL edits, full per-tick control over thrusts/launchers/aerials/plunges/cancels/trails, and clean protection against worm/boss physics corruption. Adapter must delegate `CutTiles()`, set `ItemID.Sets.SkipsInitialUseSound`, and clean up held projectiles on item swap/CC/death.

### ADR-0008 — Isolated `-tmlsavedirectory` headless `TraceHarness` and custom CSV `TraceComparer`
**Status:** Accepted (verified in [#2](https://github.com/NComer98/moon-lord-may-cry/issues/2)) · 2026-12-31
**Context:** L3 trace capture must never pollute the user's real tModLoader saves/mods, and `Main.DedServ_PostModLoad` skips `Game.Update` whenever `Netplay.HasClients == false` while still invoking `public static event Action Main.OnTickForThirdPartySoftwareOnly` every server loop iteration. Meanwhile, L2 trace comparison needs per-column float/tick tolerances (`±0.5 px`, `±0.05 px/tick`, `±1` tick) and readable tick-diff tables rather than line-based snapshot diffing.
**Decision:** (1) Launch L3 via `dotnet tModLoader.dll -server -nosteam -tmlsavedirectory <isolatedDir> ... -autoshutdown`. (2) In the unpublished debug-only `tools/MoonLordMayCryTraceHarness` mod (outside `src/MoonLordMayCry`), subscribe to `Main.OnTickForThirdPartySoftwareOnly` and invoke `Main.Update(new GameTime())` via cached `MethodInfo` so world updates run deterministically and uncapped with zero clients, paired with `GlobalNPC.CheckActive => false`. (3) Build a small deterministic CSV `TraceComparer` in `MoonLordMayCry.Sim` instead of adding the `Verify` NuGet package.
**Consequences:** Complete isolation from personal saves/mods, byte-identical deterministic traces across runs, fast headless L3 execution (**~5.65 s warm / ~23.2 s cold**, ~0.4 s for 120 ticks), zero reflection in the shipping mod (`src/MoonLordMayCry`), and zero snapshot-library ceremony.

### ADR-0009 — xUnit assertions + built-in `Sim` fluent `Should()` extensions (no FluentAssertions)
**Status:** Accepted · 2026-12-31
**Context:** `FluentAssertions` v8+ adopted a commercial license (Xceed) for non-FOSS projects, which conflicts with an All-Rights-Reserved repository (ADR-0005).
**Decision:** Use standard `xunit` assertions (`Assert.*`) across L0/L1/L2 tests, plus purpose-built domain fluent extensions (`trace.Of(body).Should()...`) inside `tests/MoonLordMayCry.Sim`.
**Consequences:** Zero third-party assertion licensing risk, fewer NuGet dependencies, and domain-specific failure messages tailored for AI agents.

### ADR-0010 — Reject in-process `tModLoader.dll` test host for CI; keep L2/L3 traces canonical
**Status:** Accepted (evaluated in [#3](https://github.com/NComer98/moon-lord-may-cry/issues/3)) · 2026-12-31
**Context:** SPIKE-3 tested loading `tModLoader.dll` in-process from a `.NET 8` probe to call `Terraria.Collision.TileCollision`. Setting `Program.SavePath` and `Program.SavePathShared` via reflection before touching `Main` let `Main..cctor` succeed in ~270 ms with zero native/Steam calls, but allocated ~226 MB for the `8401 x 2401` tilemap, required manual `Main.tileSolid`/`tileSolidTop` population, and coupled directly to `Main..cctor` internals and a local tModLoader install.
**Decision:** Do not include an in-process `tModLoader.dll` test project in the solution or CI. Keep `MoonLordMayCry.Sim` (L1) calibrated against L3 `TraceHarness` golden CSV traces (L2) as the canonical verification stack; retain the SPIKE-3 probe recipe in [#3](https://github.com/NComer98/moon-lord-may-cry/issues/3) only as an optional local edge-case micro-oracle.
**Consequences:** Fast, 100% tModLoader-free CI and zero fragility across future tModLoader `Main..cctor` changes.
