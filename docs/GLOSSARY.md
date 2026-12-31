# Glossary

Shared vocabulary so specs, code, and tests mean the same thing.

## Engine / units
| Term | Meaning |
| :--- | :--- |
| **Tick** | One game update. 60 ticks = 1 second. All durations are in ticks. |
| **px, px/tick** | Terraria's position and velocity units. 1 tile = 16 px. +Y is **down**. |
| **Adapter** | tModLoader-facing code in `Content/` and `Common/`. Thin; no gameplay rules. |
| **Core** | Pure C# gameplay logic in `Core/`. No Terraria references. |
| **Sim** | Deterministic test world that hosts Core like the adapter does. |
| **Trace** | Per-tick CSV log of entity state. *Golden trace* = recorded from the real game. |
| **knockBackResist** | Vanilla NPC field. 1 = full knockback, 0 = immune. Bosses are usually 0. |
| **Vanilla AI model** | Sim approximation of a vanilla NPC archetype, calibrated by golden traces. |

## Combat (Rebellion-parallel; names here are *descriptions*, not item names)
| Term | Meaning |
| :--- | :--- |
| **Move** | One attack/action with duration, active frames, cancel windows, and on-hit effects. |
| **Moveset** | Graph of moves + input conditions. |
| **Active frames** | Ticks during which a move's hitbox can deal damage. |
| **Cancel window** | Tick range in which a move may be interrupted by specified move categories. |
| **Input buffer** | Short memory of recent inputs, so a press slightly before a window opens still counts. |
| **Lock-on** | Held modifier that turns directional input relative to the target into move selection. |
| **Ground string** | Basic multi-hit combo (attack, attack, attack…). |
| **Gap-closer** ("Stinger"-like) | Fast forward lunge thrust that covers distance. |
| **Launcher** ("High Time"-like) | Upward slash that launches the target; the player may follow when holding. |
| **Aerial string** ("Aerial Rave"-like) | Air combo that slows the player's fall (hang time). |
| **Plunge** ("Helm Breaker"-like) | Downward aerial slam. |
| **Hitstun** | Ticks during which an enemy can't act after being hit. |
| **Juggle** | Keeping an enemy airborne with repeated hits under modified gravity. |
| **Hitstop** | Brief freeze of attacker and target on impact for weight/feel. |
| **Stagger / poise** | Boss-safe alternative to launching: a meter that, when broken, opens a stun window. |
| **Parry** | Timed defensive input that negates a hit and opens a counter window. |
| **Style meter** | D → C → B → A → S → SS → SSS rank from variety, aggression, and not taking damage. Decays over time. |
