# Agent Workflow: Spec → Implement → QA → Human

The loop every feature and bug goes through. It is designed so a mid-tier model can follow it mechanically, and so a reviewer can check every step objectively.

```
 ┌──────────┐   Ready spec   ┌─────────────┐   PR + tests   ┌──────────┐  approve  ┌────────┐
 │ Spec      │ ─────────────► │ Implementer │ ─────────────► │ QA       │ ────────► │ Human  │
 │ Writer    │                └─────────────┘ ◄───────────── │ Reviewer │           │ review │
 └──────────┘                    ▲  fix requests (≤3 rounds) └──────────┘           └────────┘
      ▲                          │
      └── spec gaps found ───────┘  (implementer may NOT invent behavior; kick it back)
```

## 0. Before any task
Read, in order: [GUARDRAILS.md](GUARDRAILS.md) → [ARCHITECTURE.md](ARCHITECTURE.md) → [TESTING.md](TESTING.md) → [GLOSSARY.md](GLOSSARY.md) → the issue. Check [DECISIONS.md](DECISIONS.md) for anything marked **[VERIFY]** that your task depends on.

## 1. Spec Writer
**Input:** a feature idea from the human or the roadmap. **Output:** a GitHub issue using the **Feature Spec** form (`.github/ISSUE_TEMPLATE/feature-spec.yml`), labeled `spec:draft`.

A spec is **Ready** (`spec:ready` label) only when all of these are true:
- [ ] Player-facing behavior described in 1–3 sentences.
- [ ] **In scope / out of scope** listed explicitly.
- [ ] **Tuning table:** every number has a name, a value, and a unit (px, px/tick, ticks).
- [ ] **Move table** (for combat moves): input, duration, active ticks, cancel windows, on-hit effects.
- [ ] **Acceptance criteria** numbered `AC1..ACn`, each in Given/When/Then form, each **objectively testable**, each tagged with a test layer (L0–L4).
- [ ] **Test plan** names the intended tests (`Subject_Condition_Expected`).
- [ ] Adapter touchpoints (which hooks) and multiplayer notes filled in, or "N/A" with a reason.
- [ ] Dependencies (other issues, unresolved **[VERIFY]** items) listed.

Bad AC: "Launcher feels good." Good AC: "**AC2 (L1):** Given a grounded-fighter NPC 2 tiles in front of the player, when the launcher's first active tick connects, then the NPC's apex is ≥ 64 px above its start and it stays airborne ≥ 40 ticks."

"Feels good" belongs in an **L4** criterion for the human, with the specific tunables to adjust.

## 2. Implementer
1. Branch: `feat/<issue#>-<slug>` or `fix/<issue#>-<slug>`.
2. **Write the tests for each AC first** (they should fail), tagged `[Trait("AC", "#<issue>-AC<n>")]`.
3. Implement in Core first, then the thin adapter.
4. Run `dotnet build` and `dotnet test`. All green, no new warnings.
5. If the spec is ambiguous or wrong: **stop**, comment on the issue with the exact question, and apply the `spec:needs-clarification` label. **Do not invent behavior.**
6. Open a PR using the template. Fill in the **AC → test mapping** table.

## 3. QA Reviewer (a different agent/session from the Implementer)
Check, in order. Request changes with specific, numbered findings:
1. **Spec coverage:** every AC has at least one test with the matching trait, and that test actually asserts the AC (not a weaker version).
2. **Tests pass locally;** CI is green.
3. **Adversarial pass:** try at least 2 edge cases the spec implies but doesn't list (e.g. hit at tick 0 of a cancel window, NPC against a wall, knockback-immune target, zero-length input). Add them as tests or file follow-ups.
4. **Guardrails:** Core purity, no magic numbers, no decompiled code, no IP assets, no scope creep, no weakened tests, no local paths.
5. **Readability:** names match the [GLOSSARY](GLOSSARY.md), and tuning lives in records.
6. Verdict: `qa:approved` or `qa:changes-requested`. After **3** change-request rounds, label `needs-human` and summarize the disagreement.

## 4. Human review
The human reviews `qa:approved` PRs, focusing on L4 criteria and design intent, and merges. Milestone builds get an L4 playtest.

## Labels
`spec:draft`, `spec:ready`, `spec:needs-clarification`, `type:feature`, `type:bug`, `type:spike`, `type:docs`, `type:infra`, `qa:changes-requested`, `qa:approved`, `needs-human`, `layer:L3-required`, `good-first-agent-task`.

## Model tiering guidance
- **Spec writing, architecture changes, ADRs, hard bugs:** strongest available model.
- **Implementing a Ready spec, routine tests, docs updates:** mid-tier model.
- **Bulk/mechanical work (renames, fixture regeneration, formatting):** light model.
- **QA review:** at least the same tier as the implementer, in a separate session.
