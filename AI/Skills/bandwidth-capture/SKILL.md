---
name: bandwidth-capture
description: Analyze a real bandwidth capture against the 40 KB/s p95 target. Use for S-05 and F-028.
---

# Analyze a real bandwidth capture against the 40 KB/s p95 target

**When to use:** Use for S-05 and F-028.

**Recommended model tier:** small

**Allowed paths:** Tools/Simulation/, Reports/

## Procedure
1. Export CSV from net debug overlay (min 600 s per client)
2. python Tools/Simulation/analyze_capture.py capture.csv --host-id <id>
3. Attach output to PR
4. Update bandwidth constants only from measured data

## Definition of done
Procedure completed, outputs attached to the PR, evidence rung stated honestly.

## Never
Expose secrets, delete files without approval, claim unrun tests passed.
