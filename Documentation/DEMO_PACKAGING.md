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

| Feature | In demo | Enforced by |
|---|---|---|
| Levels 1-5 over Stage 1 routes | yes | `DemoGameLevels.LevelCount`, `LegsOf`, `SelectLevel` |
| Levels 6-20 | no | the same |
| Free driving | no | `MenuController`, `SelectLevel` |
| Multiplayer host / join | no | `MenuController`, `NetPlay.Automate`; network messages and WireFormat unchanged |
| Contract board (K06) | no | `DemoGame.ContractsOpen` |
| Route choice (title row, depot route board) | no | `MenuController`, `DepotController` |
| Garage, city bus | yes | default bus |
| Garage, other four buses | no | `MenuController`, depot bus bay, `TryTakeBus`, `ApplySelection` |
| Bus upgrades | no | `MenuController`, `TryBuyUpgrade`, not fitted to the shift |
| Settings, tutorial, cosmetics, depot yard | yes | unchanged |
| `-tt...` command line hooks | ignored, except `-ttSmoke` (the nightly check of the demo build) | `DemoEdition.CommandLine` (`DemoGame.Args`), `NetPlay.Automate` |

`DemoGatesPlayModeTests` covers the menu gates, the last demo shift and the smoke run; MEASURED 2026-12-27: passed, and `player_smoke.py` passed on a demo build. `demo_package_check.py` does not check the
contract board, route, bus, upgrade or `-tt` gates, and the gap text its `known-gaps-listed-in-doc` row prints predates them.
No demo build has been made or played, so none of this is confirmed in a player.
Not wired: the weather switches read by the art code (`-ttWeather`, `-ttDayCycle`, `-ttTimeOfDay`) and the `-tt` mute rule still
work in a demo. They open no content.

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
Licences: `BuildScript` player builds are clean builds and exit with code 1 when a packed asset matches a `held_back` or
`blocked` row of `ASSET_LICENCE_LOG.json`, or when the report lists no project asset (`Game/Assets/Editor/LicenceGate`). The
output is left on disk and must not be shipped. File > Build in the editor does not run this gate. Before a build,
`check_asset_licence_log.py` (L6) fails on a held-back asset reachable by GUID reference from the build scenes, Resources or
ProjectSettings. The gate has not yet run in a real Unity build.

Cannot be checked without a build: that TT_DEMO is compiled in (run it once: five levels, no host/join), file size, start-up, store page.
Owner approval is still needed for art and audio candidates before any publication.
