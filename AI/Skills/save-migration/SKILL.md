---
name: save-migration
description: Add a save format version and migration with golden fixtures. Use whenever persisted data changes.
---

# Add a save format version and migration with golden fixtures

**When to use:** Use whenever persisted data changes.

**Recommended model tier:** strong

**Allowed paths:** Game/Packages/, Tests/

## Procedure
1. Bump version in SaveEnvelope, add ISaveMigration
2. Commit a golden fixture file for the OLD version
3. Test: old fixture loads; new write then old reader refuses safely; crash sweep passes
4. Never edit an existing fixture

## Definition of done
Procedure completed, outputs attached to the PR, evidence rung stated honestly.

## Never
Expose secrets, delete files without approval, claim unrun tests passed.
