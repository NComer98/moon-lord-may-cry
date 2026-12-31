# Decision Log (Lightweight ADRs)

Format: **ID — Title** · Status (Proposed / Accepted / Superseded) · Date · Context → Decision → Consequences. Append new entries; don't rewrite history. Supersede instead.

---

### ADR-0001 — Core lives inside the mod folder; tests compile it separately
**Status:** Proposed (pending SPIKE-1) · 2026-12-31
**Context:** tModLoader compiles and packages a mod from its folder. We want pure, tModLoader-free logic that can be tested in CI without Terraria.
**Decision:** Core source lives at `src/MoonLordMayCry/Core/`. `tests/MoonLordMayCry.Core.Build` compiles those same files (linked `<Compile Include>`) with no tModLoader reference.
**Consequences:** One copy of the code, no DLL shipping, compiler-enforced purity, CI without tModLoader. Risk: the in-game builder or the CLI build may treat the folder differently. SPIKE-1 verifies.

### ADR-0002 — Layered testing with a deterministic Sim calibrated by golden traces
**Status:** Accepted · 2026-12-31
**Context:** Agent-written code needs fast, objective checks. Full in-game automation per change is too slow. A from-scratch copy of vanilla is a maintenance trap and an IP risk.
**Decision:** L0 unit + L1 Sim scenarios on every PR. L2 golden-trace comparison keeps the Sim honest. L3 headless in-game capture via the TraceHarness companion mod runs on demand. L4 human playtests at milestones. See [TESTING.md](TESTING.md).
**Consequences:** The Sim only approximates vanilla behavior. Any feature relying on uncalibrated vanilla behavior must add a trace.

### ADR-0003 — Official hooks over IL/detours
**Status:** Accepted · 2026-12-31
**Decision:** Use `ModItem`/`GlobalItem`/`ModProjectile`/`ModPlayer`/`GlobalNPC`/`ModSystem` hooks. IL edits and `On_` detours need their own ADR.
**Consequences:** Cheaper 1.4.5 migration via `tModPorter`. Some behaviors may need creative hook use (e.g. `PreAI` returning false during juggle).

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
