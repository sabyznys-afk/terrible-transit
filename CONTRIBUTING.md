# Contributing (humans and agents)
Trunk-based with short-lived branches and a merge queue. See `Documentation/GITHUB_AND_DEVOPS_GUIDE.md`.
- Branch: `agent/<lane>/<TASK>-<slug>` or `human/<name>/<slug>`.
- PR must: link the task, state evidence rung reached, paste test commands run, list files outside the lane (should be none).
- Required checks: contracts-dotnet, validate-plan, secret-scan; Unity checks on the self-hosted runner for any change under `Game/`.
- Squash merge only. `main` always builds.
