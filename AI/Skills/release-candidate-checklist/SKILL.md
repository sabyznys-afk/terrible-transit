---
name: release-candidate-checklist
description: Run the RC checklist for J08. Use at D30.
---

# Run the RC checklist for J08

**When to use:** Use at D30.

**Recommended model tier:** strong

**Allowed paths:** *

## Procedure
1. All gate F scope tasks done
2. Clean-machine test, soak, regression reports attached
3. No open S1; S2 list <= owner threshold
4. Tag rc; do not publish; owner decides release

## Definition of done
Procedure completed, outputs attached to the PR, evidence rung stated honestly.

## Never
Expose secrets, delete files without approval, claim unrun tests passed.
