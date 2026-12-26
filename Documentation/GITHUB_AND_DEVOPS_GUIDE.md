# GitHub and DevOps Guide

Status: designed without access to GitHub (not inspected). Repo name/visibility, existing branches and secrets are unknown. Visibility changes, pushes of major changes and secret creation need owner approval.

## 1. Repository
Private repo `TerribleTransitCo`. LFS for binary assets per `.gitattributes`. Unity `.meta` files are committed; `Library/`, `Temp/`, `Logs/`, `UserSettings/` are ignored.

## 2. Branching
Trunk-based. `main` protected: PR required, linear history, required checks, merge queue enabled, no force-push, no deletion. Branch names `agent/<lane>/<TASK>-<slug>`, `human/<name>/<slug>`. Short-lived: target < 1 day. Tags: `contracts-v1.1.0`, `gate-B`, `rc-1`.

## 3. Required checks
| Check | Where | Purpose |
|---|---|---|
| validate (`run_all.py`) | GitHub-hosted | schedule, plan consistency, skills, contracts tests |
| secret-scan | GitHub-hosted | patterns; GitHub secret scanning/push protection should also be on |
| unity compile + editmode | self-hosted | proves Unity compiles; push to `main`, nightly and manual only, so not a required check; unverified until runner exists |
| nightly: playmode, fuzz, scenarios, soak, perf, demo build and smoke | self-hosted | J-lane; `unity.yml` job `playmode-and-build` runs playmode + Windows player build + the perf budget gate (`perf_gate.py`, J05) at 02:00 UTC and on manual dispatch; job `demo-build` builds the demo, checks the folder and smoke-runs it (not on PRs, not required checks) |

## 4. Unity licensing and runner decision
If a Unity licence is needed for CI (it is for batchmode), the build must run where the owner has an active activation, hence the self-hosted runner on the owner PC (OD-07). GameCI hosted runners would require a licence secret in GitHub; that is an owner decision and is not the default. Security: the repo must be private before a runner is registered, the runner runs under a non-admin account, and no self-hosted job listens to pull requests. A fork PR brings its own workflow files, so the workflow triggers alone do not protect a public repo. Owner steps: `Documentation/Human/RUNNER_SETUP.md`.

## 5. Secrets
Steam upload credentials and any tokens live only in GitHub encrypted secrets (environment `release`, manual approval). No secret appears in the repo, logs, PRs or agent prompts. `secret_scan.py` runs in CI. On a leak: owner rotates the secret; history rewrite requires owner approval.

## 6. Release flow
`main` -> nightly build artefact -> tag `rc-N` by J08 only if the checklist is green -> owner decides public release (OD-08). Steam upload is a manual, approved workflow; agents never upload to a public branch.

## 7. Commands
```
git lfs install
git clone <repo> && cd TerribleTransitCo
python Tools/Validation/run_all.py
powershell -File Tools/Setup/new_worktree.ps1 -Task A02 -Lane A -Slug validator
```
## 8. Not verified
Workflows are untested on a real runner. Branch protection settings are described, not applied.

## 9. Flaky-test quarantine rule (J01)
- A test is flaky when it fails and then passes on an unchanged commit (re-run of the same job).
- The first flaky failure is recorded as an issue labelled `flaky` with the test name, run link and log excerpt. A re-run is allowed once; a second flaky failure within 7 days quarantines the test.
- Quarantine = mark the test `[Category("Quarantine")]` (Unity/NUnit) or move it to a `quarantine` marker list for Python checks, in a PR that links the issue. Quarantined tests still run nightly and report, but do not block merges.
- A quarantine expires after 14 days: the owner of the lane fixes the test or deletes it with a decision record. Deleting or weakening a test to get green is not quarantine and needs lead approval.
- Never quarantine a test that guards networking, save data, or the WireFormat contract without the lead's approval.
- Status: rule written, not yet enforced by tooling; no test currently carries the Quarantine category.

## 10. Needs the owner
Agents cannot do these (they need repository-admin rights or the owner's machine). Until they are done, "PR cannot merge red" (J01 acceptance) is NOT enforced and the intentional-break-PR check has not been run.
- Branch protection on `main`: require PR, linear history, no force-push, no deletion.
- Required status checks: `validate` (its `plan-and-contracts` and `secret-scan` jobs). No `unity` job may be required: they do not run on pull requests.
- Enable the merge queue on `main` where the plan offers it (`validate` listens to `merge_group`; `unity` does not).
- Make the repository private, then register the self-hosted runner (`Documentation/Human/RUNNER_SETUP.md`).
- Restrict Actions from fork PRs (Settings > Actions > fork pull request workflows) and turn on secret scanning with push protection.
- Then open a deliberately broken PR and confirm it is blocked; record the PR link as J01 evidence.
