# AI Skills Registry

Skills are short, single-purpose procedures in `AI/Skills/<name>/SKILL.md`. Registry data: `AI/Registry/skills.json`.

Selection rule: pick the skill whose 'when' matches the task; if two match, run both in order listed in the task packet. A skill never overrides `AGENTS.md`.

| Skill | Purpose | Default model tier | Allowed paths |
|---|---|---|---|
| unity-batch-build | Compile or build the Unity project headless on the runner | small | Game/, Tools/Build/ |
| contract-test-author | Write tests against ITransportAdapter/ISessionService/etc via the abstract base fixtures | mid | Game/Packages/, Tests/ |
| netcode-scenario-test | Add or run multiplayer recovery scenarios | strong | Tests/Multiplayer/, Game/Assets/Scripts/Net/ |
| save-migration | Add a save format version and migration with golden fixtures | strong | Game/Packages/, Tests/ |
| economy-sim-run | Run and interpret the economy simulation | mid | Tools/Simulation/, Reports/ |
| bandwidth-capture | Analyze a real bandwidth capture against the 40 KB/s p95 target | small | Tools/Simulation/, Reports/ |
| task-packet-writer | Write a task packet an agent can execute without asking | mid | AI/, Documentation/ |
| pr-review | Review a PR against lane, contract, evidence and secret rules | mid | * |
| independent-verifier | Verify another agent's claim without seeing its reasoning | strong | * |
| security-review | Review RPC validation, rate limits, saves, telemetry | strong | Game/, Tests/ |
| steam-integration | Work behind IPlatformService only | mid | Game/Assets/Scripts/Platform/ |
| steam-store-page | Prepare store page assets and submission checklist | small | Documentation/Store/ |
| content-add | Add events, passengers, rule cards, cosmetics with cross-references | small | Game/Assets/Content/ |
| localization-keys | Add or change localization keys safely | small | Game/Assets/Localization/ |
| accessibility-check | Run the accessibility checklist | mid | Game/Assets/UI/ |
| perf-budget | Check body budget, frame time and memory budgets | mid | Game/Assets/Scripts/Sim/ |
| git-worktree | Create and clean an isolated worktree for a task | small | * |
| release-candidate-checklist | Run the RC checklist for J08 | strong | * |
| status-reporter | Produce a short honest status update | small | MASTER_STATUS.md |
| cost-tracker | Record model tier and token/credit use per task | small | AI/Registry/ |

## Lifecycle
- New skill: create folder + SKILL.md, add to registry via `Tools/Validation/validate_skills.py` (fails if description, procedure or tier missing).
- Change a skill: PR with a sample task where the old version failed; reviewer re-runs it.
- Retire a skill: move to `AI/Skills/_retired/`; never delete.

## Gaps (honest)
- No skill has been exercised by a real agent run yet; each needs one dry run on a real task in the first 3 days (T004 calibration). Until then they are untested procedures.
- Skills that depend on Unity (unity-batch-build, perf-budget) are unverified until the runner exists.