# DR-0008: D04a-D05 may close before G03 (owner exception)

Status: **Decided by the owner on 2026-12-16** (answer given in chat, relayed to the lead agent by the planning session).

## Decision
The passenger logic tasks D04a, D04b, D04c and D05 may be completed although their formal dependency G03 (human-made character rig, base mesh and animation set) is not done.

## Limits
- The exception covers only the dependency order. Acceptance criteria, tests and the other rules in `AGENTS.md` are unchanged: a task closes only if its rules really trigger and resolve in tests.
- The evidence of each closed task says: logic only, the G03 rig and model are missing.
- G03 and G07 stay not started. Passenger figures built in code so the crew can tell the types apart in play are placeholders, not approved production art, until the owner has seen them.

## Why
The rules and their tests do not use a rig or a mesh, so waiting for the art would block work that can be verified now.
