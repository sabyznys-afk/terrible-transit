---
name: economy-sim-run
description: Run and interpret the economy simulation. Use when tuning fares, gates, stars, upgrades.
---

# Run and interpret the economy simulation

**When to use:** Use when tuning fares, gates, stars, upgrades.

**Recommended model tier:** mid

**Allowed paths:** Tools/Simulation/, Reports/

## Procedure
1. python Tools/Simulation/economy_sim.py
2. Compare against Reports/economy_sim_report.md targets by cohort
3. Change one constant per run; log in decision record
4. Remember every constant is ASSUMED until real telemetry exists

## Definition of done
Procedure completed, outputs attached to the PR, evidence rung stated honestly.

## Never
Expose secrets, delete files without approval, claim unrun tests passed.
