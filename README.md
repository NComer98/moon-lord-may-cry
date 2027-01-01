# Moon Lord May Cry

A work-in-progress **Terraria (tModLoader)** melee combat overhaul inspired primarily by *Devil May Cry*, alongside *Ninja Gaiden* and other character action games.

## Vision
- **Style Rating System (D–SSS):** Rewards move variety, aggression, aerial combos, and avoiding damage.
- **In-Depth Melee Movesets:** Multi-hit ground strings, launchers, aerial combos, downward slams, gap-closers, cancel windows, and hitstop.
- **Character-Action Enemy Physics:** Launching, air-juggling, hitstun, and dedicated boss combat interactions (parries, aerial step-cancels, stagger/poise mechanics).

## Status
**Phase 0 Complete — Foundation, Architecture & Simulation Harness.** Core/adapter mod skeleton (`tModLoader 1.4.4`), guardrails, spec-driven QA workflow, headless L3 `TraceHarness`, and deterministic 60 Hz simulation harness (`MoonLordMayCry.Sim`, calibrated against golden engine traces in CI) are in place. Next up: defining the **v0.1 Vertical Slice** feature specs ([#5](https://github.com/NComer98/moon-lord-may-cry/issues/5)). See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) and [docs/TESTING.md](docs/TESTING.md).

## License
Source-available, **All Rights Reserved** — see [LICENSE](LICENSE). You're welcome to read the code and open issues/PRs, but redistribution or re-uploading is not permitted.

*Unofficial fan project. Terraria is a trademark of Re-Logic; Devil May Cry is a trademark of Capcom; Ninja Gaiden is a trademark of Koei Tecmo. Not affiliated with or endorsed by any of them.*
