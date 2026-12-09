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
| unity compile + editmode | self-hosted | proves Unity compiles; unverified until runner exists |
| nightly: playmode, fuzz, scenarios, soak, perf | self-hosted | J-lane |

## 4. Unity licensing and runner decision
If a Unity licence is needed for CI (it is for batchmode), the build must run where the owner has an active activation, hence the self-hosted runner on the owner PC (OD-07). GameCI hosted runners would require a licence secret in GitHub; that is an owner decision and is not the default. Security: private repo, fork PRs do not run on the runner, workflow files changed by a PR run the base version for secrets-bearing jobs, runner runs under a non-admin account.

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
