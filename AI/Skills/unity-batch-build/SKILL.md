---
name: unity-batch-build
description: Compile or build the Unity project headless on the runner. Use for any task that must prove Unity compiles or produce a build.
---

# Compile or build the Unity project headless on the runner

**When to use:** Use for any task that must prove Unity compiles or produce a build.

**Recommended model tier:** small

**Allowed paths:** Game/, Tools/Build/

## Procedure
1. Run Tools/Build/run_unity.ps1 -Mode compile (exit code is the verdict)
2. Read Logs/unity_compile.log for 'error CS'
3. Never open the editor GUI
4. Report exit code and first 5 errors; never summarize as 'builds' without exit 0

## Definition of done
Procedure completed, outputs attached to the PR, evidence rung stated honestly.

## Never
Expose secrets, delete files without approval, claim unrun tests passed.
