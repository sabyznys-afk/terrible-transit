# DR-0007: What the Chaos Bonus 100/50/25 steps apply to

Status: **provisional, not yet confirmed by the owner** (2026-12-14).

## Context
F-091 asks for a Chaos Bonus capped at 35 % of the base fare with "100/50/25 diminishing", without saying what repeats.

## Choice
Within one shift, the first chaotic moment of a kind pays its full share of the base fare, the second 50 %, the third 25 %, later ones nothing. The total is capped at 35 %.

## Consequences
Variety pays better than repeating one trick. The shares per kind of moment are tuning values that do not exist yet. Changing the reading only touches `ChaosBonus`.
