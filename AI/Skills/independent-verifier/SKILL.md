---
name: independent-verifier
description: Verify another agent's claim without seeing its reasoning. Use for high-stakes gates and security review.
---

# Verify another agent's claim without seeing its reasoning

**When to use:** Use for high-stakes gates and security review.

**Recommended model tier:** strong

**Allowed paths:** *

## Procedure
1. Receive only the claim and the artifact, not the author's notes
2. Re-run the check from a clean checkout
3. Try to break it (fuzz, edge values)
4. Report PASS/FAIL with command output

## Definition of done
Procedure completed, outputs attached to the PR, evidence rung stated honestly.

## Never
Expose secrets, delete files without approval, claim unrun tests passed.
