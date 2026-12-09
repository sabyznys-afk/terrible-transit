---
name: git-worktree
description: Create and clean an isolated worktree for a task. Use at the start and end of every task.
---

# Create and clean an isolated worktree for a task

**When to use:** Use at the start and end of every task.

**Recommended model tier:** small

**Allowed paths:** *

## Procedure
1. Tools/Setup/new_worktree.ps1 -Task <ID> -Lane <lane>
2. Work only inside that worktree
3. On completion open PR; remove worktree only after merge, never with uncommitted changes

## Definition of done
Procedure completed, outputs attached to the PR, evidence rung stated honestly.

## Never
Expose secrets, delete files without approval, claim unrun tests passed.
