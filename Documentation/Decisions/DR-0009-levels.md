# DR-0009: 20 failable levels

Status: **Design approved by the owner on 2026-12-16 (`Documentation/DESIGN_PROPOSAL_LEVELS.md`), with the balance choices delegated to the agent. The numbers below are the agent's, not the owner's. None of them has been played.** Core implemented and wired into the game. The PlayMode tests for it are written but have not been run.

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
| 6-8 | 2 | 2-5 | 11 | 17-15 | 16-18 | 2 | 60-40 % |
| 9-10 | 2 | 2-6 | 12 | 15-14 | 16 | 1 | 30-20 % |
| 11-15 | 2-3 | 2-6 to 3-7 | 11-18 | 14-21 | 16-24 | 1 | 15-5 % |
| 16-20 | 3-4 | 3-8 to 4-8 | 22-33 | 24-35 | 24-32 | 0 | 5 % or less |

**The pass rates are aims, not measurements.** Nothing shows that these numbers produce them.

The angry limit is at least 8 per leg. The loner and the introvert leave a crowded bus whatever the crew does. A headless model (the game's passenger and station code with a simplified bus, no road events, not Unity) gave about 5 to 7 such walk-outs a leg, so a limit taken only from the share of people waiting failed most or all attempts from level 13 up.

Other levers per level (never easier with a higher level, enforced by a test): time slack 1.90 to 1.06, angry share 35 % to 4 %, forced breakdowns 0 to 6, breakdown grace 90 to 20 s, hazard intensity 0 to 1, weather sunny, golden hour, overcast, rain, fog, night.

## Crew size 2 to 8
The table is for four. Smaller crews get fewer waiting passengers (75 % for two), more time (+15 %), more tolerance for angry passengers, fewer and slower-to-lose breakdowns. Larger crews get the opposite, mildly (120 % passengers for eight). Whether this is fair is unplayed.

## Money
- Pass: level reward (200 to 2000) x shift quality / 0.8, clamped to 0.4..1.3. Passing a level again pays half.
- Fail: 35 % of the reward x the share of the level driven.

## In the game
- Levels are how a player and a host play. Automated runs (tests, batch mode, `-tt` arguments) keep levels off unless they switch them on.
- Level select: from "play alone", from the pause and results pages, from the host's lobby and from the depot route board. Locked levels stay visible and do not start.
- A level sets its roads, passengers per stop, weather, event intensity and planned breakdowns. A further leg is the same shift: same clock, same crew at the same stations, a fresh bus.
- The limits are fixed for the crew size at the start of the attempt. A solo player gets the limits of a crew of two.
- An attempt dropped within its first 3 s of play is not counted.
- An overheated engine counts as broken down in a level, and the unmanned mechanic cools it like any other fault.
- The campaign is the `levels` field of the company save. Other fields are kept. A field this build cannot read is left as it is.
- Choosing a line by hand is free mode (after level 20). A free shift is judged and paid as before.
- Garage and contract-tier gates: every 5 passed levels stand for one of the old stages (provisional). An existing company keeps a higher stage it already had.
- Level money (shown on the level page) is the total earned by levels. The same amount also goes into the wallet that the garage spends.

## Network
No message or wire format changed. The level number travels in the existing `ShiftStartParams.Stage` field (0 = no level). The host judges the run.

A client:
- sees the level number and the leg, the level's road and weather, and that the level is over;
- does not see the clock, the limits, the breakdown grace, the pass or fail result, or the unlock;
- does not learn the chosen level before the shift starts;
- keeps its own campaign: the host's pass does not unlock anything for it;
- works out the leg from the host's route distance starting again. A client that rejoins during a later leg would draw the first leg's road.

## Superseded
The four-stage company progression of DR-0007 is replaced by the levels as what the player sees. Its code and tests stay, for free mode, automated runs and existing saves.

## Schedule acceptance texts changed (2026-12-16)
| Task | Old text | New text |
|---|---|---|
| E01 | Stage durations 1.5-2 / 3-4 / 4-5 h at med skill | 20 levels tabled and tested; playtest pass aims: about 90-70 % (L1-5), 5 % or less (L16-20) |
| E05 | Gates match Master 7.1/7.2 tables | Levels unlock in order, free mode after 20; rank and garage gates as in DR-0009 |
| E10 | Stage durations in target bands | Playtested level pass rates near the DR-0009 aims |
| K06 | Generates valid endless contracts | Free mode after level 20 runs endless valid shifts; varied contract generator still to build |

The economy simulator and its gate (`Tools/Simulation`, `check_economy_gate`) still model the four stages. They have not been moved to the levels.

## Known limits
- The estimate ignores traffic events, repairs and disputes. The slack of the last levels (6-10 %) may not cover them: 6 forced breakdowns alone could use it up. Playtest this first.
- The game does not yet have a bus health value or destruction (`BusDamage` is not wired to it), so only the breakdown grace can fail a run on the bus side.
- An unmanned mechanic repairs after 10 s, so the grace period only bites when someone mans that station.
- The easiest levels might be passable with Clunky Auto doing almost everything.
- Road events run through the event director in a solo shift and through the simpler road events in a network shift, so the same hazard intensity does not feel the same in both.
- Routes other than downtown use the street the game builds along their road line; their look in a level has not been checked.
- Long excursions (the owner's later-update idea) are out of scope.
