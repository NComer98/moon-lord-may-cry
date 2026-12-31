## Linked issue
Closes #

## What changed
<!-- 2–5 bullets. Core vs adapter changes listed separately. -->
- Core:
- Adapter:

## AC → test mapping
| AC | Test(s) | Layer | Passing? |
| :--- | :--- | :--- | :--- |
| AC1 | | | |

## Snapshot / golden-trace changes
<!-- "None", or each changed file + the reason it changed intentionally. -->
None

## Checklist (implementer)
- [ ] `dotnet build` clean (no new warnings) and `dotnet test` green locally
- [ ] Every AC has at least one test tagged `[Trait("AC", "#<issue>-AC<n>")]`
- [ ] Core has no Terraria/tModLoader/XNA references, wall-clock time, or unseeded randomness
- [ ] Tuning values live in named records with units; no magic numbers
- [ ] No decompiled vanilla code, no non-original assets, no local paths/personal info
- [ ] No tests weakened/skipped/deleted to get green
- [ ] Scope matches the issue; follow-ups filed as new issues
- [ ] New/changed state has serialize round-trip tests (if applicable)

## QA verdict (QA reviewer fills in)
- [ ] Spec coverage verified
- [ ] Adversarial edge cases tried (list):
- [ ] Guardrails verified
- Verdict: `qa:approved` / `qa:changes-requested` (round _/3)
