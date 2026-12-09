---
name: netcode-scenario-test
description: Add or run multiplayer recovery scenarios. Use for disconnects, host loss, late join, reconnect, duplicates.
---

# Add or run multiplayer recovery scenarios

**When to use:** Use for disconnects, host loss, late join, reconnect, duplicates.

**Recommended model tier:** strong

**Allowed paths:** Tests/Multiplayer/, Game/Assets/Scripts/Net/

## Procedure
1. Add scenario to Tests/Multiplayer/scenarios.json (id, setup, injected fault, expected invariant)
2. Run the bot harness at 2/4/8 players
3. Record RTT/loss profile used
4. Invariants: no duplicate rewards, no lost passengers, single owner per object

## Definition of done
Procedure completed, outputs attached to the PR, evidence rung stated honestly.

## Never
Expose secrets, delete files without approval, claim unrun tests passed.
