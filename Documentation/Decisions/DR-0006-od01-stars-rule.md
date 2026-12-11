# DR-0006: Stars rule for moving to the next stage (OD-01)

Status: **decided by the owner on 2026-12-11**.

## Decision
A stage's star requirement is met when **at least 3 of the last 5 shifts** reached the required stars (`k_of_5` in `economy_sim.py`). Fewer than five shifts never qualify.

The other conditions of a promotion are unchanged: the stage's minimum number of shifts and its money gate. A new stage starts with an empty history.

## Alternatives not taken
Mean of the last 3 shifts, and mean of the last 5.

## Still open (not decided by this record)
- The stage numbers (shifts, income, money gates, stars needed) are the simulator's ASSUMED values (OD-02/03).
- How a shift becomes 1 to 5 stars was never designed. `Progression.cs` uses a PROVISIONAL weighting: stops served 50 %, passengers who got where they were going 30 %, mistakes (lost fare disputes, lost luggage, wrong rulings) 20 %.
- The simulator reports that 4 and 5 star requirements are hard for casual and average crews. Not re-checked against the game's own formula.
