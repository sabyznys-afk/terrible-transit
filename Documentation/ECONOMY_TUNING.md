# Economy tuning (E10)

**Nothing here was played.** Every pass rate and every time to afford something below is MODEL output (the campaign simulator, `Tests/Balance.DotNet`, and `Tools/Simulation/level_economy.py`). The only MEASURED items are exact rule outputs: what the level table pays, what the garage sells, what `LevelRules` returns. The E10 acceptance ("playtested level pass rates near the DR-0009 aims") is **not met**: it needs people at the controls.

## What the economy contains today (read from code, MEASURED)
- Income: level rewards 200 to 2000 (`LevelTable`), first pass x quality factor 0.4..1.3 (quality 0.8 pays x1.0), replay half, failed attempt 35 % x share of the level driven. Free mode contracts after level 20 (`FreeContracts`). Chaos Bonus up to 35 % on top of a fare.
- Sinks: **only the four buses** (`Garage.Buses`; cosmetics cost Chaos Stamps, not cash). **There is no repair price, no fuel price and no fine in the code** (`RecoveryActions` repairs and refuels for free). So "cannot afford a needed repair" cannot happen, and nothing was added: a repair or fuel cost is a design decision for the owner.
- Gates: every 5 passed levels open one garage stage; ranks come from reputation (10 per star).

## Part 1: small buses (levels, `LevelRules`)
Problem (DR-0009 "known residue", MODEL): the minibus passed 4 to 11 points more often than the city bus on levels 11 to 20; party bus, skilled crew of 3, level 20: 1.7 % against the 2 % floor.

Rule changes (city bus byte-identical; `The_City_Bus_Keeps_Every_Number_It_Had` and `level_limits.txt` unchanged):
1. Angry share, smaller bus: multiplied by up to 0.8 on the hard levels (table share <= 0.06, levels 11 to 20), 1 on levels with share >= 0.12 (levels 1 to 9), linear between; the cut is full for the minibus and proportional to how far the bus is below 26 places (regional coach about 44 %).
2. Per-leg walk-out floor exponent of a small bus: 1.25 plus up to 0.25 (minibus 1.5), same proportion.
3. Angry share, bigger bus: up to 1.1x on the hard levels, proportional to the places above 26 (party bus 100 %, highway coach about 67 %). This lifts the party bus's skilled crew of 3 on level 20 (probe, 120 attempts: 9.2 %, 1200 attempts: 13.7 %; before 1.7 % / 5.8 %).
Things tried and dropped: floor exponent 1.5 alone (nothing moved: the share, not the floor, binds on late levels); truncating instead of rounding the share (levels 3 to 5 became 4 to 7 points harder than the city bus); a flat 0.8 on every level (levels 3 to 5 fell to 63, 61, 51 percent).

### Result, average crew, mean over crew sizes 2 to 8, percent (skilled crew's worst crew size in brackets)
MODEL. `Tests/Balance.DotNet -- --bus all --runs 120`, 849 s, "campaign gate: pass". The simulator's seeds are the attempt index 0..119 per cell (deterministic: the same build gives the same table). Levels 1 to 9 are unchanged from DR-0009's table (the new rules do not touch them; level 10 moves by at most a point).

| Level | city | minibus | regional | highway | party |
|---|---|---|---|---|---|
| 1 | 88 (100) | 88 (100) | 88 (100) | 90 (100) | 90 (100) |
| 2 | 85 (97) | 85 (97) | 86 (98) | 89 (100) | 88 (100) |
| 3 | 80 (96) | 81 (99) | 82 (98) | 81 (97) | 81 (98) |
| 4 | 78 (94) | 78 (97) | 78 (97) | 81 (94) | 82 (96) |
| 5 | 67 (94) | 68 (95) | 70 (93) | 71 (94) | 72 (96) |
| 6 | 58 (94) | 54 (88) | 58 (98) | 61 (98) | 65 (99) |
| 7 | 53 (92) | 52 (85) | 55 (92) | 57 (91) | 60 (96) |
| 8 | 44 (83) | 44 (75) | 46 (88) | 46 (81) | 48 (88) |
| 9 | 25 (68) | 28 (55) | 27 (69) | 26 (63) | 31 (70) |
| 10 | 23 (60) | 26 (55) | 25 (54) | 23 (58) | 26 (64) |
| 11 | 16 (23) | 13 (19) | 11 (14) | 17 (25) | 20 (32) |
| 12 | 14 (28) | 14 (22) | 16 (33) | 17 (30) | 20 (33) |
| 13 | 9 (18) | 10 (13) | 8 (15) | 10 (19) | 11 (18) |
| 14 | 8 (13) | 7 (8) | 5 (8) | 7 (8) | 7 (9) |
| 15 | 7 (12) | 7 (13) | 6 (11) | 8 (10) | 9 (9) |
| 16 | 4 (9) | 3 (11) | 2 (7) | 3 (7) | 3 (8) |
| 17 | 4 (7) | 3 (7) | 3 (9) | 4 (9) | 4 (12) |
| 18 | 5 (12) | 2 (4) | 3 (8) | 3 (5) | 4 (10) |
| 19 | 3 (14) | 4 (17) | 4 (9) | 4 (12) | 4 (15) |
| 20 | 2 (6) | 4 (10) | 2 (8) | 2 (8) | 3 (9) |

Mean stars of the passes, levels 1-5 / 6-10 / 11-15 / 16-20: city 4.53 3.73 3.86 4.00; minibus 4.78 4.52 4.61 4.28; regional 4.62 3.94 4.13 4.01; highway 4.46 3.66 3.82 4.00; party 4.47 3.65 3.85 4.00. The minibus's stars stay higher than the city bus's (0.7 on levels 11-15, the gate passed it): fewer riders, fewer walk-outs per ride.

Before (DR-0009 table, same method): minibus levels 11-20 were 22 23 20 12 12 8 8 4 8 7; now 13 14 10 7 7 3 3 2 4 4 (city 16 14 9 8 7 4 4 5 3 2). Within about 3 points of the city bus on every level from 11 on (level 18: 2 against 5; 120 attempts per cell and 840 per mean are noisy at these sizes).

Not fixed, stated: crews of 2 and 3 are still well above the mean from level 9 to 15 in every bus, the city bus included (by design of the gate: 15 points allowed). Highway coach and party bus level 11-12 sit at 17-20 percent, inside the 2-20 band, above the city bus by 1-6 points.

Gate run: full `--bus all` (about 14 minutes). Earlier sweeps used `--bus minibus --runs 120 --nogate` (about 75 s each; `--nogate` is new, prints the table only).

Golden file `Golden/level_limits_buses.txt` regenerated with `Balance --limits`: it changed for minibus (levels 11-20), regional coach (levels 10-20), highway coach (levels 11-13, 20), party bus (levels 10-13, 16, 19-20). The city bus's `level_limits.txt` did not change.

## Part 2: money (garage prices), `Meta/Garage.cs`
Level money to level 20 at quality 0.8 (nominal, first pass each, no replays, no Chaos Bonus): 1200 after level 5, 3650 after 10, 8200 after 15, **16350** after 20 (MEASURED sums of the table, test `The_Campaign_Pays_What_The_Table_Says`).

Finding (MEASURED prices, MODEL timing): the old prices were out of step with the gates. Regional coach 6000 (gate level 5) and highway coach 18000 (gate level 10) could be bought at level 13 (regional) and never within the campaign (highway: 18000 against 16350 in total); the party bus at 40000 (gate level 15) was 2.4 campaigns of level money, 25 endgame free contracts. Money did not pile up in the campaign: the opposite, the buses were out of reach.

New prices (PROVISIONAL, unplayed): minibus 1500 (unchanged), regional coach 3000, highway coach 6500, party bus 13000. Tests (`EconomyPacingTests`): each bus is affordable with level money alone within 5 levels of its gate; all four together cost 0.75 to 1.5 campaigns; the rank each bus needs is reached at 4 stars a shift within 5 levels of the gate.

`Tools/Simulation/level_economy.py` (reads the table and the prices from the code; deterministic, no seeds). A company that passes every level once, in order, buys as soon as it can:

| Case (MODEL) | Minibus | Regional | Highway | Party | Cash after level 20 |
|---|---|---|---|---|---|
| quality 0.8 (x1.0) | level 6 | 12 | 18 | not yet | 5350 |
| quality 0.6 (x0.75) | 8 | 13 | 20 | not yet | 1262 |
| quality 1.04 (x1.3) | 5 | 10 | 16 | not yet | 10255 |

The party bus (13000) comes from free mode: the endgame contract pays 1569 on average (min 1020, max 2500; 4000 seeds, crew 4, city bus, MODEL by formula), so about 5 to 8 contracts. With the old price 40000 it would have been 25.

### Findings left for the owner (not changed)
1. **Failed attempts pay a lot on the hardest levels.** A failed attempt pays 35 % x reward x share driven. If the average crew needs 1/p attempts (the simulator's city pass rates: 2 to 5 % on levels 16 to 20), the failures alone pay about 52900 in the model (ASSUMING half of each failed level is driven), against 16350 for the passes. Replaying a passed level pays half, a failure at the end of level 20 up to 700 for the same time. Nobody has played; the model counts 50 attempts at 2 %, which no player would. A rule such as "a failure pays at most as much as the best earlier failure of that level" would need a save field; not done.
2. After the four buses cash has **no sink** (cosmetics use Chaos Stamps). Repair, fuel, fines and upgrades have no price. Free mode will pile up money; a sink is a design decision.
3. The reputation model: failed attempts are assumed to give no reputation, passes 4 stars. Unchecked in the game.
4. Quality 0.8 pays x1.0 (`LevelProgress`); real quality values are unknown.

## What the lead must redo
- Unity EditMode run of `Terrible Transit.Levels.EditModeTests` (new `SmallBusTuningTests`, `EconomyPacingTests`, regenerated golden) and of `TerribleTransit.Meta.Tests`; nothing was run in Unity.
- A PlayMode/Unity check that the garage screen shows the new prices (the label is `garage.buy` with the price); no text changed.
- Playtest: the pass-rate aims, the prices, the reputation pace.
