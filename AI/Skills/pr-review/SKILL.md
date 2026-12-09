---
name: pr-review
description: Review a PR against lane, contract, evidence and secret rules. Use for every PR before merge queue.
---

# Review a PR against lane, contract, evidence and secret rules

**When to use:** Use for every PR before merge queue.

**Recommended model tier:** mid

**Allowed paths:** *

## Procedure
1. Check lane boundaries and contract folder untouched
2. Verify pasted commands are plausible and CI shows them
3. Look for weakened tests, deleted assertions, skipped tests
4. Scan diff for secrets and absolute personal paths
5. Approve only with evidence rung stated

## Definition of done
Procedure completed, outputs attached to the PR, evidence rung stated honestly.

## Never
Expose secrets, delete files without approval, claim unrun tests passed.
