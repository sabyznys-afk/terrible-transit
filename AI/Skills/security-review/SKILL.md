---
name: security-review
description: Review RPC validation, rate limits, saves, telemetry. Use for J10 and any net/save change.
---

# Review RPC validation, rate limits, saves, telemetry

**When to use:** Use for J10 and any net/save change.

**Recommended model tier:** strong

**Allowed paths:** Game/, Tests/

## Procedure
1. Enumerate every RPC and its validator
2. Check token bucket and malformed strike limits
3. Check save tamper handling and path traversal
4. Check telemetry has no personal data
5. List findings with severity and owner

## Definition of done
Procedure completed, outputs attached to the PR, evidence rung stated honestly.

## Never
Expose secrets, delete files without approval, claim unrun tests passed.
