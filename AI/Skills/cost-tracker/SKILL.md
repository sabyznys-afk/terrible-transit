---
name: cost-tracker
description: Record model tier and token/credit use per task. Use after each task.
---

# Record model tier and token/credit use per task

**When to use:** Use after each task.

**Recommended model tier:** small

**Allowed paths:** AI/Registry/

## Procedure
1. Append a row to AI/Registry/usage.csv: task, model tier, minutes, outcome, rework needed
2. Flag tasks with rework > 1 for tier review

## Definition of done
Procedure completed, outputs attached to the PR, evidence rung stated honestly.

## Never
Expose secrets, delete files without approval, claim unrun tests passed.
