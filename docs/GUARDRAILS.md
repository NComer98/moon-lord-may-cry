# Guardrails (Non-Negotiable Rules for All Contributors and Agents)

If a task seems to require breaking one of these, **stop and ask a human**. Do not work around it.

## Legal / IP
1. **Never copy decompiled Terraria/vanilla source code** into this repo: not into code, tests, comments, docs, or issues. You may *describe* vanilla behavior and cite type/method names (e.g. "`Collision.TileCollision` clamps velocity against solid tiles"). Recreate behavior, not code.
2. **Original assets only.** No ripped or traced sprites, sounds, music, voice lines, or fonts from Devil May Cry or any other game. No Capcom names on items ("Rebellion", "Dante", etc.). DMC-*inspired* mechanics are fine.
3. Code from other mods may be **adapted only if its license is permissive** (MIT/BSD/Apache, e.g. `ParryMechanicMod`, `DirectionalMelee`), with attribution in a comment and in `THIRD_PARTY_NOTICES.md`. Copyleft (GPLv3: `TerrariaOverhaul`, `StarlightRiver`, `SpiritReforged`) and proprietary/unlicensed (`CalamityModPublic`, `RedemptionAlpha`, `C.I.V.E.`, `Terrakill`) mods are **patterns-only — never copy code from them**.
4. The repo is **public**. Never commit local absolute paths, usernames, machine details, secrets, or personal notes. Machine-specific settings go in `*.local.*` files (gitignored).

## Architecture
5. **Core purity & dual-compiler hygiene:** `src/MoonLordMayCry/Core/**` must not reference `Terraria`, `Terraria.ModLoader`, `Microsoft.Xna`, `ReLogic`, `Main.*`, wall-clock time, static mutable state, or unseeded randomness. Because tModLoader's in-game `RoslynCompile` ignores `.csproj` and `Directory.Build.props`, **every `.cs` file in `src/MoonLordMayCry/**` must start with `#nullable enable` and use explicit `using` directives** (no `ImplicitUsings`, and exclude files via `build.txt` `buildIgnore`, never `.csproj` `<Compile Remove>`). See [ARCHITECTURE.md §2](ARCHITECTURE.md#2-the-core-pattern-functional-core-imperative-shell).
6. **Gameplay rules live in Core.** If adapter code contains a gameplay decision, move it to Core and test it there.
7. **Official hooks first.** In `src/MoonLordMayCry/**`, IL edits, `On_*` detours, or reflection into private/protected vanilla members require an approved ADR in [DECISIONS.md](DECISIONS.md) explaining why no official hook works. (Never use `Thread.Sleep` for hitstop; never launch multi-segment/worm or `ShouldBeCountedAsBoss` NPCs.)
8. **Units are Terraria units** (px, px/tick, ticks; 16 px/tile; `+Y` down). Put the unit in tuning-constant names. No magic numbers in gameplay code: use named tuning records.
9. **Don't change the Sim step order or a vanilla model's constants** without updating [ARCHITECTURE.md §6](ARCHITECTURE.md#6-hook-order-contract-the-sim-mirrors-this) or citing a golden trace.
10. **Multiplayer awareness:** any new persistent/combat state struct needs a serialize/deserialize round-trip test.

## Process
11. **No feature code without a Ready spec issue** (see [AGENT_WORKFLOW.md](AGENT_WORKFLOW.md)). Bug fixes need a bug issue with reproduction steps (ideally a failing test).
12. **Every acceptance criterion maps to at least one test** tagged with its ID.
13. **Never weaken, skip, or delete tests, or re-approve snapshots/golden traces, just to get green.** Justify changes in the PR.
14. **Stay in scope.** Do only what the issue says. Note follow-ups as new issues; don't fold them in.
15. **Small PRs.** About 400 changed lines of non-test code is a soft limit. Split larger work.
16. **Escalate after 3 failed QA round-trips** or 2 failed attempts at the same bug: write up what was tried and hand it to a human or a higher-tier model.
17. **Don't guess about tModLoader APIs.** Check `tModLoader.xml` (in the local install), ExampleMod, or the wiki, and cite what you used. Mark anything unconfirmed as `UNVERIFIED`.
