---
name: perf-budget
description: Check body budget, frame time and memory budgets. Use for physics/perf work.
---

# Check body budget, frame time and memory budgets

**When to use:** Use for physics/perf work.

**Recommended model tier:** mid

**Allowed paths:** Game/Assets/Scripts/Sim/

## Procedure
1. Body budget 60 = 12 + 40 + 8 via IBodyBudget
2. Profile on target spec; record p95 frame time
3. Never raise a budget without a decision record

## Definition of done
Procedure completed, outputs attached to the PR, evidence rung stated honestly.

## Never
Expose secrets, delete files without approval, claim unrun tests passed.
