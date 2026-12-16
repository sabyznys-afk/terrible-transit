# Design proposal: about 20 failable levels (approved for implementation)

Status: **approved for implementation by the owner on 2026-12-16. The numbers are the agent's and unplayed.** What was built is in [DR-0009](Decisions/DR-0009-levels.md); the text below is the proposal as recorded, and where the two differ DR-0009 holds.

## The owner's wishes (relayed by the planning session, shortened)
- About 20 levels instead of 4 stages.
- A level can be **failed**; difficulty scales as in PEAK or R.E.P.O.
- The first 5 or so are doable with natural concentration, after that it gets clearly harder.
- Around level 9 it is very hard; at level 11 few players make it.
- A long game with time pressure.
- When all 20 are done, a free mode unlocks.
- For a later update: "zájezdy", long excursion trips, for example over mountains.

## Draft by the planning agent (not the owner's; every number is a target to playtest)
One level is one shift with pass or fail.

| Levels | Meaning | Target pass rate | Length |
|---|---|---|---|
| 1-5 | learning | about 90 % falling to 70 % | 8-10 min |
| 6-8 | harder | 60-40 % | not set |
| 9-10 | very hard | 30-20 % | not set |
| 11-15 | few make it | 15-5 % | not set |
| 16-20 | elite | 5 % or less | 20-30 min |

- A level fails when too many passengers leave angry, the bus breaks down or is destroyed, or the route time limit is missed.
- A failed level is repeated; part of the earnings is kept.
- Difficulty levers: passenger count and mood, schedule tightness, weather and night, breakdowns, route length and hazards (mountain).
- After level 20: free mode.

## What it would replace
The four stages of the economy (`Game.Progression`, `Tools/Simulation/economy_tables.json`, `Documentation/Decisions/DR-0007`), whose current values are themselves **not approved**. It would also change the E01, E05, E10 and K06 acceptance targets, so the schedule would need an update before work on it starts.

## Open questions for the owner
1. Approve the direction, and the level table above or a different one?
2. What exactly fails a level, and how much is kept after a failure?
3. Do crews of 2 and of 8 get the same difficulty or scaled limits?
4. Does the free mode have an economy of its own?
