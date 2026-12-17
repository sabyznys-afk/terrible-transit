# DR-0010: finish the game, order of work and limits (delegated)

Status: **Delegated decision, recorded 2026-12-16.** The owner asked for the game to be completed before testing it again and gave the planning session authority to decide; the interpretation below is that session's and can be changed by the owner.

## Goal
All 133 tasks in `AI/Registry/state.json`. A task closes only when its acceptance and verify lines are really met. Anything that waits for the owner or for a person goes under "Needs the owner" in `TODO.md`, and work continues elsewhere.

## Order
1. Everything that code and data can do (level simulator and E01 with its dependents, menus, game, sound layer, tools).
2. Content and graphics.
3. Multiplayer last.

## Delegated limits
- Art and sound that our own free tools can make (Blender, procedural, synthesis) may be made as **candidates marked "awaiting visual approval"**. They are never marked approved.
- At the multiplayer stage the network message format may change, with a format version bump and a network test.
- No paid services, no Krea generation without new approval, no force push, no history rewrite, no weakening of tests.
