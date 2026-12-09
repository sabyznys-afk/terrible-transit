# PC and Development Environment Guide

Status: written without access to the owner's PC (no folder was connected). Everything below is a **target state and checklist**, not a description of the current machine. The read-only audit script `Tools/Setup/audit_pc.ps1` produces the real facts; see `STUDIO_ENVIRONMENT_AUDIT.md`.

## 1. Minimum target
| Item | Target | Why |
|---|---|---|
| OS | Windows 10/11 64-bit, current updates | Unity Windows target, Steam |
| RAM | 32 GB recommended (16 GB workable for one editor) | Unity + two game instances for net tests + runner |
| Disk | 200 GB free SSD (Library caches per worktree are 2-10 GB each, ASSUMED) | Worktree farm |
| GPU | Any DX11/12 GPU for editor; test on the lowest spec target separately | Perf budget |
| Software | Git + Git LFS, GitHub CLI, Unity Hub + Unity 6000.3.x (with Windows Build Support, Windows IL2CPP if used), .NET 8 SDK, Python 3.11+, Steam client, a code editor | |
Do not disable Windows Defender, the firewall or backups. Exclude the project and Library folders from real-time scanning only if the owner chooses to; that is a security trade-off decided by the owner, not by an agent.

## 2. Folder layout
`<Drive>:\Dev\TerribleTransitCo` (main clone, kept clean) and `<Drive>:\Dev\TT-worktrees\<TASK>` (one per task, created by `Tools/Setup/new_worktree.ps1`). Short paths avoid Windows path-length problems.

## 3. Unity
- Install via Unity Hub; confirm the exact 6000.3.x patch in T002 and pin it in `Game/ProjectSettings/ProjectVersion.txt`.
- Licensing: the Personal licence is tied to the signed-in account/machine activation. A CI runner on a second machine needs its own activation and the terms must be checked (OD-07). Do not store licence files or credentials in the repo or in logs.
- Batchmode: `Tools/Build/run_unity.ps1 -Mode compile|editmode|playmode|build` with `UNITY_EXE` set. Only one Unity process can open a project folder at once, hence worktrees.
- Library cache seeding: copy a pristine `Library` into a new worktree to avoid a full reimport (a worktree-farm optimisation; measure the gain, do not assume it).

## 4. Self-hosted runner
Register a GitHub Actions runner on the owner PC with labels `self-hosted, windows, unity`. Run it as a normal user service, not as administrator. Repo must stay private or restrict fork workflows, because a self-hosted runner runs repository code on the owner's machine. Runner token is entered by the owner during registration; agents never see it.

## 5. Background operation
Agent work is headless: shell commands, `dotnet`, Python, Unity batchmode. GUI automation is avoided so the owner can keep using the PC. Unity batchmode uses CPU/GPU heavily; schedule heavy runs outside the owner's play sessions or cap runner concurrency to 1.

## 6. Steam test setup
Steam client logged in on at least two machines/accounts for A01/S-05; Steam Playtest or a private app needs a Steamworks account (owner). App IDs are not secrets but upload credentials are.

## 7. Backups and recovery
Git remote is the code backup; LFS assets are on the remote too. Owner keeps the existing OS backup active. A weekly zip of `AI/Registry` and `Reports` is optional.

## 8. Verification
`Tools/Build/verify_env.ps1` exits 0 only if git, git-lfs, dotnet, python and `UNITY_EXE` are present. Nothing is claimed installed until that script's output is committed to `Reports/`.
