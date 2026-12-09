# Studio Environment Audit

**Status: INCOMPLETE.** No folder on the owner's PC was connected, so file-level inspection was not possible. The only access request made was not granted, and it was not retried or worked around. Nothing was installed or changed on the PC.

## Observed (from the desktop app's device info, 2026-12-09)
| Item | Value |
|---|---|
| Platform | Windows, x64, device name desktop-o9bjsnb |
| Local MCP servers announced | unityMCP, playwright |
| Unity editor running | No tool call reached one in this session (not verified either way) |
| Top-level home folder names (names only, contents not inspected) | include `.unity`, `.dotnet`, `.nvm`, `.venv`, `.gemini`, `.cursor`, `scoop`, `Projects`, `source`, `Godot`, `My project`, `My project (1)`, `My project (2)` |
Folder names suggest Unity and several other tools have been used, but a name proves nothing about versions, licences or the state of any repo. No Terrible Transit folder was seen under the names listed.

## Not known
Git/LFS/gh versions and login, GitHub repo and visibility, Unity Hub and Editor versions, Unity licence type, RAM/GPU/disk, Antigravity install state, Steam client, Defender/firewall/backup state, existing uncommitted work anywhere.

## How to complete it (about 5 minutes, owner action)
1. In the Claude desktop app open this chat, choose **Add folder** from the + menu, and pick the folder where the project should live (for example `C:\Dev`).
2. Then either ask me to run the audit, or run it yourself: `powershell -ExecutionPolicy Bypass -File Tools\Setup\audit_pc.ps1`. It is read-only and writes `Reports\studio_audit_<date>.json`.
The script reports login state only (never tokens) and reads no credentials.

## Planned setup (nothing done yet; each needs owner approval where it installs or changes accounts)
1. Copy this package to the folder; `git init`, `git lfs install`, first commit on a branch.
2. Create a private GitHub repo (owner approves name/visibility) and push.
3. Install anything missing from the PC guide (Unity 6000.3.x, .NET 8, Git LFS).
4. Register the self-hosted runner (owner enters the token).
5. Run `Tools\Build\verify_env.ps1`; commit its output.
