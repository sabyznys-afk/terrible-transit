# CLAUDE.md

Follow `AGENTS.md` (authoritative). Claude-specific notes:

- Prefer reading `AI/Skills/<skill>/SKILL.md` for the task type over re-deriving process. Skills are listed in `AI/Registry/skills.json`.
- Keep context small: read the task packet, the interface you implement, and the files you change. Do not read the whole repo.
- Run shell work headless. Do not use screen/mouse control unless the task packet says a GUI step is unavoidable (the owner keeps using the PC).
- Unity compile/test: use `Tools/Build/run_unity.ps1` (batchmode) on the runner, not the editor GUI.
- Pure-.NET contract tests: `dotnet test Tests/Contracts.DotNet/Contracts.Tests.csproj`.
- All numbers from simulators are models. Label measured vs assumed in everything you write.
- Commit messages: `<TASK-ID>: <imperative summary>`; reference the decision record if one applies.
