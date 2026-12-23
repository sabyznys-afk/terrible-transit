# Public demo packaging (K08, Stage 1, 5 shifts)

Status: policy, estimate and checklist exist. Nothing was built or published, and no human has played the demo.
Labels: MEASURED = observed by a tool run; MODEL = campaign simulator output (stand-in driver and crew), not a playthrough.

## What the demo is in this codebase

- Five shifts = levels 1 to 5 of the level table (`LevelTable`), each driven as one long shift over both Stage 1 routes
  (`DemoPlan.Legs`: `Stage1/RouteA_DowntownLoop` then `Stage1/RouteB_HillRoad`, 12 baked chunks each). Rules come from
  `LevelRules.For(n, crew, DemoPlan.Legs)`, so limits follow the longer drive.
- Played alone, with a company folder of its own (`CompanyStorage.ForDemo`), so a full-game save is never touched.
- Switch: the `-demo` command line argument, or the `TT_DEMO` scripting define (`BuildScript.BuildWindows64Demo`, output
  `Build/Demo/`). Both are OFF by default: `ProjectSettings` has no `TT_DEMO`, and `BuildWindows64` has none. The full build is unchanged.
- Policy in pure C#: `Game/Assets/Scripts/Levels/DemoEdition.cs` (`DemoFeature`, `Rule`, `Allows(demo, feature)`, `LevelAllowed`).

| Feature | In demo | Enforced today |
|---|---|---|
| Levels 1-5 over Stage 1 routes | yes | yes (`DemoGameLevels.LevelCount`, `LegsOf`, `SelectLevel`) |
| Levels 6-20 | no | yes |
| Free driving | no | yes (`MenuController`) |
| Multiplayer host / join | no | yes (`MenuController`); network messages and WireFormat unchanged |
| Contract board (K06) | no | Not wired |
| Route select list | no | Not wired |
| Garage, city bus | yes | yes (default bus) |
| Garage, other four buses | no | Not wired (they change the level numbers) |
| Settings, tutorial, cosmetics, depot yard | yes | yes (unchanged) |

Not wired: the three rows above marked so are the policy the next wiring step must apply in `MenuController` (a shared file, not
touched here). Until then a demo player can open the garage, route list and contract board.

## Time goal: about 60 minutes (MODEL)

`dotnet run -c Release --project Tests/DemoMinutes.DotNet -- --runs 40 [--crew N]` plays the five shifts with the campaign simulator
(40 attempts per level and cohort, deterministic seeds) and adds the expected retries, (1-p)/p failed attempts per shift.
Shift clocks only: menus, result pages, depot, tutorial and loading add time and are not modelled.

Run on 2026-12-23 (MEASURED run of a MODEL):

| Crew | Cohort | Clean-run estimate | Simulated with retries | Shifts 8-14 min |
|---|---|---|---|---|
| 2 (solo) | skilled | 53.8 min | 56.2 min | all five 10.9-11.4 |
| 2 (solo) | average | 53.8 min | 56.5 min | all five 10.9-11.6 |
| 4 | skilled | 55.2 min | 56.8 min | not printed per level here |
| 4 | average | 55.2 min | 69.9 min | at the top of the 50-70 band |

All five shifts are about 11 minutes, inside 8-14. Pass rates were 100 percent for the solo cohorts in the model, so the retries add little there; the
crew-of-four average cohort fails more and lands near 70. The PlayMode bot (`DemoPlaythroughBotPlayModeTests`) reported 55.2 minutes in the earlier
unit (needs Unity; not re-run for this task). A person will be slower or faster than any of these.

## Packaging checklist

Run `python Tools/Build/demo_package_check.py [--build DIR] [--estimate]` (`--self-test` checks the checker). It checks the repository
(demo switch, TT_DEMO only in the demo build entry, own build folder, the gates above, own save folder, Stage 1 chunks, the demo line in
all 8 localisation tables, licence file) and, given a finished build folder, that no AI, Reports, Documentation, Tests, Tools or source files are in it.

Must contain: `TerribleTransit.exe`, `TerribleTransit_Data`, the Demo scene only, Stage 1 routes, the licence summary.
Must exclude: levels past 5 from the menus, host/join, free driving, `AI/`, `Reports/`, `Documentation/`, `Tests/`, `Tools/`, sources, candidate
audio awaiting owner approval, any secret.
Cannot be checked without a build: that TT_DEMO is compiled in (run it once: five levels, no host/join), file size, start-up, store page.
Owner approval is still needed for art and audio candidates before any publication.
