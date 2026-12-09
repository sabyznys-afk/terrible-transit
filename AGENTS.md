# AGENTS.md - rules for every AI agent working in this repo

Project: Terrible Transit Co (Unity 6.3 LTS, 2-8 player Steam co-op). Read this file first, then `CLAUDE.md`, then your task packet.

## Non-negotiables
1. **One task per branch per worktree.** Branch `agent/<lane>/<TASK-ID>-<slug>`. Never work on `main`.
2. **Claim before you start**: `python Tools/Validation/task_registry.py claim <TASK-ID> <agent-name>`. If it refuses, pick another task. Release or complete when done.
3. **Contracts are frozen per version.** `Game/Packages/com.terribletransit.contracts` changes only through a decision record (`Documentation/Decisions/`) and a contracts version bump. Do not edit it from a feature branch.
4. **Touch only your lane's folders** (see `AI/Registry/lanes.json`). A change outside your lane needs an interface request, not an edit.
5. **No secrets.** Never write keys, tokens, passwords, Steam credentials or account IDs into any file, log, commit or PR. Secrets live in the CI secret store only.
6. **Never delete, force-push, rewrite history, or overwrite files you did not create** without written owner approval in the task packet.
7. **Never claim success you have not observed.** A test "passes" only if you ran it and saw it pass; paste the command and result summary into the PR. If you could not run it, say so.
8. **Evidence ladder**: implemented < integrated < automated tests passed < human verified < RC ready < public release approved. State the highest rung you reached.
9. **Do not install software, buy anything, change account/security/system settings.** Ask the Orchestrator.
10. **Stop and escalate** when: acceptance criteria conflict, a contract is insufficient, a test is flaky, you are >50 percent over the task's budget, or an Open Decision (OD-xx) blocks you.

## Done means
Acceptance criteria in the task packet met; contract tests green; `Tools/Validation/run_all.py` green; PR description filled from `.github/pull_request_template.md`; task registry updated.

## Model routing (credit efficiency)
Use the cheapest model that can do the job: mechanical edits, formatting, lint fixes, test boilerplate -> small/fast model; feature implementation within a clear contract -> mid model; contract design, netcode, save format, security review, schedule changes -> strongest model. Details: `Documentation/AI_RESOURCE_EFFICIENCY.md`.
