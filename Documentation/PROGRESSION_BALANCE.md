# Progression balance review (2026-12-11)

Nothing here is measured from people playing. The table is computed from the formula in `Progression.cs`; one row is also reproduced by `ResultsPlayModeTests`.

## What the current PROVISIONAL formula gives (route with 16 stops, stage 1)
| Shift | Stars | Pay |
|---|---|---|
| everything served, no mistakes | 5 | 250 |
| 3 stops missed | 5 | 227 |
| 8 stops missed | 3 | 188 |
| 12 stops missed | 2 | 156 |
| all served, 30 % of passengers walk out | 5 | 227 |
| all served, 6 mistakes | 5 | 225 |
| 4 missed, 20 % walk out, 4 mistakes | 3 | 187 |
| drive past everything (also the test) | 1 | 80 |

## Findings
1. **Too lenient at the top.** Five stars survive three missed stops, or 30 % of passengers walking out, or six mistakes.
2. **Missed passengers do not count.** Someone left waiting at a missed stop is not part of "passengers who got where they were going".
3. **Idle play earns money.** Driving past everything pays 80. It never promotes (one star), but would fund any future shop (open decision OD-02/03, risk X1).
4. **Quitting is free.** Leaving before the end books nothing, so a bad shift can be thrown away and the 3-of-5 window kept clean.
5. **Only the host's company moves.** Clients see the host's result and keep nothing.
6. ~~The results screen did not say why the stars came out as they did.~~ Done 2026-12-11: it shows stops served, passengers kept, care and the quality in percent. It also shows the problem of finding 3 directly: driving past everything reads "care 100 %" and 20 % quality.
7. `economy_sim.py` (a MODEL, its own quality formula) reports that 4 and 5 stars are hard for casual crews. That cannot be compared with the game's formula until real shifts are recorded.

## Recommendations (need the owner's yes; the DR-0006 rule itself stays)
| # | Change |
|---|---|
| R1 | Count passengers left at missed stops as not delivered. |
| R2 | Raise the five-star mark so that it needs a nearly clean shift. |
| R3 | Pay nothing when nobody was delivered. |
| R4 | Book an abandoned shift as one star once the first stop has been served. |
| R5 | ~~Show the three parts on the results screen.~~ Done (a display change only; the formula is untouched). |

Tune R1 and R2 after a handful of real shifts, not before.
