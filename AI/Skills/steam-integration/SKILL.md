---
name: steam-integration
description: Work behind IPlatformService only. Use for Steam Voice, Cloud, achievements, rich presence.
---

# Work behind IPlatformService only

**When to use:** Use for Steam Voice, Cloud, achievements, rich presence.

**Recommended model tier:** mid

**Allowed paths:** Game/Assets/Scripts/Platform/

## Procedure
1. Never call Steamworks outside the adapter
2. Mock platform must pass the same contract tests
3. Never commit app IDs with secrets or credentials; use CI secrets for upload tooling
4. Test with Steam client on a clean machine for I-lane acceptance

## Definition of done
Procedure completed, outputs attached to the PR, evidence rung stated honestly.

## Never
Expose secrets, delete files without approval, claim unrun tests passed.
