# DR-0009: 20 failable levels

Status: **Design approved by the owner on 2026-12-16 (`Documentation/DESIGN_PROPOSAL_LEVELS.md`), with the balance choices delegated to the agent. The numbers below are the agent's, not the owner's. None of them has been played.** Core implemented and not yet wired into the game.

## Decision
- One level is one shift with pass or fail. 20 levels. A failed level is repeated. After level 20 is passed, free mode unlocks.
- A level fails when: too many passengers leave angry, too many stops are missed, the bus is destroyed, it stays broken down longer than the grace period, or the time limit is exceeded. Restarting or quitting counts as a failed attempt.
- The missed-stop limit is an addition by the agent: without it a crew could drive past stops to beat the clock.
- A level can be several routes ("legs") driven one after the other, because one route (1.8 km) takes only about 5 minutes.
- Code: `Game/Assets/Scripts/Levels` (no engine references). The table is `LevelTable.cs`.

## Levels (crew of four)
Clean = estimated clean run at 50 km/h with every stop served (a calculation, not a measurement).

| Level | Legs | Waiting per stop | Clean min | Limit min | Angry allowed | Missed allowed | Pass rate aim |
|---|---|---|---|---|---|---|---|
| 1-5 | 1 | 1-3 to 2-4 | 5.3-5.6 | 10-8.7 | 9-12 | 5-3 | about 90 % to 70 % |
| 6-8 | 2 | 2-5 | 11 | 17-15 | 14-18 | 2 | 60-40 % |
| 9-10 | 2 | 2-6 | 12 | 15-14 | 10-12 | 1 | 30-20 % |
| 11-15 | 2-3 | 2-6 to 3-7 | 11-18 | 14-21 | 8-14 | 1 | 15-5 % |
| 16-20 | 3-4 | 3-8 to 4-8 | 22-33 | 24-35 | 12-18 | 0 | 5 % or less |

**The pass rates are aims, not measurements.** Nothing shows that these numbers produce them.

Other levers per level (never easier with a higher level, enforced by a test): time slack 1.90 to 1.06, angry share 35 % to 4 %, forced breakdowns 0 to 6, breakdown grace 90 to 20 s, hazard intensity 0 to 1, weather sunny, golden hour, overcast, rain, fog, night.

## Crew size 2 to 8
The table is for four. Smaller crews get fewer waiting passengers (75 % for two), more time (+15 %), more tolerance for angry passengers, fewer and slower-to-lose breakdowns. Larger crews get the opposite, mildly (120 % passengers for eight). Whether this is fair is unplayed.

## Money
- Pass: level reward (200 to 2000) x shift quality / 0.8, clamped to 0.4..1.3. Passing a level again pays half.
- Fail: 35 % of the reward x the share of the level driven.

## Superseded
The four-stage table of DR-0007 (and the E01/E05/E10/K06 targets built on it) is superseded **once the levels are wired into the game**. Until then it stays in force and its tests stay. The schedule needs an update at that point.

## Known limits
- The estimate ignores traffic events, repairs and disputes. The slack of the last levels (6-10 %) may not cover them: 6 forced breakdowns alone could use it up. Playtest this first.
- The game does not yet have a bus health value or destruction (`BusDamage` is not wired), so only the breakdown grace can fail a run on the bus side.
- An unmanned mechanic repairs after 10 s, so the grace period only bites when someone mans that station.
- The easiest levels might be passable with Clunky Auto doing almost everything.
- Only the downtown route has a built city in the demo; the other routes need their scenery before they can be legs as designed.
- Network sync of the level, its limits and its result is not designed here. It touches contracts or networking and needs its own decision.
- Long excursions (the owner's later-update idea) are out of scope.
