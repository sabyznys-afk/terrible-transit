# UI renaissance (F09): report

Status: **candidate. Not approved by the owner.** Branch `agent/F/F09-ui-renaissance`, based on `agent/I/night-shift-2812`
at `7acc06f`. Nothing is merged into `main`.

## 1. Audit of the old interface

Taken from the baseline gallery (44 screens at five resolutions, real rendered frames of the running game).

1. Every menu page was the same centred dark rectangle with a column of identical buttons; nothing told the screens apart.
2. Information was a small block of unformatted lines: level rules, results, garage and lobby were text dumps.
3. Station panels, needs board, tutorial card and ping wheel were purple-navy placeholder rectangles with 12-14 px text,
   unrelated to the menus. The "wheel" was a square.
4. The driving HUD was six unrelated boxes; speed was written as a sentence.
5. Panels collided: the result card lay over the side panels, the depot list over the depot status text.
6. The garage showed no bus. The level screen showed no sense of progress. The lobby repeated its roster as prose.
7. One built-in system font everywhere; Chinese and Russian depended on fonts installed on the player's PC.

## 2. Design system

See [UI_DESIGN_SYSTEM.md](UI_DESIGN_SYSTEM.md). In short: engine-free tokens and icon shapes; a runtime kit (`UiKit`,
`UiArt`, `UiFontSet`, `UiMotion`); the menu split into a frame (`MenuView.cs`) and one page class per screen
(`MenuPages*.cs`); the older `UiStyle` / `UiFonts` names kept as facades. No image files were added: panels, icons and
glyphs are drawn from shapes at run time. The only new assets are the licensed font files.

Deviations from `ART_STYLE_BIBLE.md` section 9, for the owner to judge: two type voices (a condensed signage face beside
the rounded sans); roads' red ring on the speed-limit sign uses red outside a warning.

## 3. Screens redesigned

| Screen | What it is now |
|---|---|
| Main menu | line diagram of destinations beside a wordmark sign, notice card over the live city |
| Levels, contracts, shift day | route map of levels, contract tickets, departure-board day card |
| Garage | bus list, 3D preview that can be turned, six spec bars, wallet and rank strip |
| Upgrades, routes | parts shelf with level pips; numbered, coloured line rows with a stop diagram |
| Multiplayer lobby | eight seat cards, ready and host chips, address plate, role card |
| Join, connection error, host lost, reconnecting | keypad and address card; status dialogs with icon and next step |
| Settings | section tabs, toggles, segmented sliders, selectors, key caps in the Controls list |
| Wardrobe, tutorial, quit, new game | same kit; locks and rarity are shown as icon plus words |
| Results, night entry | printed ticket with stars and stub |
| Pause | paused or live-shift status with the action list |
| Depot | status board, key-cap prompt, toast, list box |
| In-game HUD | destination board, crew line diagram, speed dial with limit sign, station cards, needs board, radial ping wheel, transit map, direction sign, departure board, captions, alert toast, result ticket |

Behaviour kept: the menu item lists, `MenuFlow`, keyboard, mouse and gamepad paths, save data and demo restrictions are
unchanged. Two additions: Left/Right adjusts the focused setting or moves in a grid, and on the General settings page the
name row now comes before the Audio tab.

## 4. Before and after

Real rendered frames of the running game, same camera, resolution and settings. Left: the base commit. Right: this branch.
16 pairs at 1920x1080 are in [`docs/img/ui-renaissance`](../docs/img/ui-renaissance/).

| Screen | Pair |
|---|---|
| Main menu | [title](../docs/img/ui-renaissance/title.jpg) |
| Shift day, levels | [day](../docs/img/ui-renaissance/day.jpg), [levels](../docs/img/ui-renaissance/levels.jpg) |
| Garage, routes | [garage](../docs/img/ui-renaissance/garage.jpg), [routes](../docs/img/ui-renaissance/routes.jpg) |
| Lobby, join | [lobby](../docs/img/ui-renaissance/lobby.jpg), [join](../docs/img/ui-renaissance/join.jpg) |
| Settings | [general](../docs/img/ui-renaissance/settings.jpg), [controls](../docs/img/ui-renaissance/settings_controls.jpg) |
| Pause, results | [pause](../docs/img/ui-renaissance/pause.jpg), [results](../docs/img/ui-renaissance/results_passed.jpg), [result ticket](../docs/img/ui-renaissance/result_card_passed.jpg) |
| Depot, HUD | [depot](../docs/img/ui-renaissance/depot_prompt.jpg), [driver](../docs/img/ui-renaissance/hud_driving.jpg), [mechanic](../docs/img/ui-renaissance/hud_mechanic.jpg), [ping wheel](../docs/img/ui-renaissance/ping_wheel.jpg) |

The full galleries (44 screens before, 54 after, at five resolutions) are local, under `Reports/ui-renaissance/` in the
worktree, and are not committed. `UiGalleryPlayModeTests` regenerates them (set `TT_UI_GALLERY` to a folder).

## 5. Resolutions and languages

- **Resolutions:** all 54 screens rendered at 1280x720, 1280x800, 1920x1080, 2560x1440 and 3440x1440. Reviewed by eye on
  contact sheets (thumbnails, not pixel by pixel): menus at 1280x720, 1280x800, 2560x1440 and 3440x1440 during the menu
  pass and all screens at 1920x1080 at the end; the HUD also at 1280x720 and 3440x1440.
- **Interface size 120 %:** menus reviewed in de, en, ru, cs, es, fr, pt-BR, zh-Hans at 1280x720. The HUD minimap gets very
  small or hides at 120 %.
- **Languages:** the automated cut-text tests pass for all 8. Menus and HUD were also looked at in all 8 (a subset of
  screens for cs, es, fr and pt-BR).
  Translations of the new keys are machine-written; **no native speaker has checked them.**
- **Accessibility:** reduced motion and deuteranopia were spot-checked. The other two colour-blind modes were not viewed.
- **Fixed on the way:** Chinese paragraphs shrank to tiny text (Unity best fit); the speed number vanished in Chinese
  (taller line than its box); cut text on contracts, wardrobe, title notice and garage rows at some sizes.

## 6. Test results

Measured on 2026-12-28 on a copy of the committed code, this PC, Unity 6000.4.0f1, headless.

| Suite | Total | Passed | Failed | Skipped |
|---|---|---|---|---|
| EditMode | 2827 | 2823 | 0 | 4 |
| PlayMode | 418 | 413 | 1 | 4 |
| `Tools/Validation/run_all.py` (includes the .NET test projects) | 75 checks | 75 | 0 | 0 |

- The one PlayMode failure, `PlayableEnglishPlayModeTests.The_Smoke_Run_Plays_Level_15_Off_The_Route_And_Back` ("the bus did
  not get off the route"), passed 3 of 3 when run alone on the same code. It also passed in an earlier full run that
  day, before the last changes. Other Unity jobs ran on the PC during the failing run; that load is the likely cause, not a proven one.
- Skips: two measurement/gallery classes that need an environment variable, and EditMode cases the repository already skips.
- The Windows development build succeeded with 0 errors and passed the licence gate (271 MB). It was not launched.

## 7. Performance

Measured in the editor on this PC with `UiCostPlayModeTests` (600 frames per state), same test on old and new code.
Editor numbers are not player numbers. Draw calls and frame time were **not** measured.

| State | Graphics old → new | Text objects | Mesh vertices | Managed bytes per frame (median) |
|---|---|---|---|---|
| Title | 24 → 54 | 10 → 15 | 1616 → 1572 | 4040 → 2290 |
| Settings, accessibility | 26 → 87 | 12 → 31 | 1920 → 2620 | 4080 → 2330 |
| HUD, driver | 64 → 102 | 29 → 38 | 2464 → 2000 | 3940 → 2306 |
| HUD, mechanic | 68 → 108 | 31 → 41 | 1972 → 2456 | 3426 → 1946 |

The new screens use more UI objects. The first measurement showed about 1.1 KB per frame more than before; the cause was
`UiInput.ActionId` building a new string on every key poll (old code, polled more often by the new Left/Right handling).
The strings are now built once, which puts every state below the old figure. The remaining per-frame allocation was not
traced further; with the menu and game scripts off, the same probe still read 794 bytes.

## 8. Remaining limitations

- **Not owner-approved.** The visual direction is a candidate.
- **Not verified by play:** nobody has played this build by hand. The Windows player was built but not launched. Gamepad
  use, a joined (non-host) client's screens and mouse clicks on the new turn keys were not exercised.
- **Cloud conflict screen:** the two company cards were only seen empty (no conflict data in the test run).
- **Layout:** route, tutorial and depot detail cards have spare space; a two-goal contract ticket uses smaller text at
  120 %; locked buses in the depot list have no lock icon; a depot notice can carry into the next list's footer; the ping
  wheel covers the next-stop sign while it is open; speed and next-stop distance each appear twice on the driver's view, as
  before.
- **World signs:** the large 3D depot sign "City bus 14.5 m" is wider than its board (in the old build too).
- **Results ticket** rows are parsed from the results body text ("Label: value" lines).
- **Font licences:** OFL texts ship in the build but are not shown to the player (for example in credits).
- **Task registry:** F09 is not in `v3_schedule.json`, so the task could not be claimed.

## Changes in behaviour

- Left/Right adjusts the focused setting and moves in grids (name keyboard, keypad, lobby columns, conflict cards).
- Refusing a bus purchase in the garage now keeps the player there with the reason; before, it returned to the title and
  the reason was never seen.
- On General settings the name row comes before the Audio tab.
- The reconnecting screen is headed by the connection-error heading.
- The menu picture test now waits for the page fade before it photographs; its 88 reference pictures were recorded again
  after the new screens were looked at.
