# UI restyle (F02): "Toybox Transit" menus and HUD

Branch `g07-ui-restyle`, cut from `agent/G/G06-district-diversity`. All art here is **candidate** until the owner approves it. All pictures are renders of the running game (measured, not mocked up). No Krea credits were used and no AI image generator was used: every sprite is drawn in code.

## What changed

| Area | Change |
|---|---|
| Shared style | `Game/UiStyle.cs` builds 9-slice rounded sprites at run time (panel, button with a dark lip, plate, soft shadow, ring, disc) and small builders (`Card`, `SoftShadow`, `Badge`, `Glyph`, `Label`). The pure maths (signed-distance shapes, layout fitting) is in `UI/UiShapes.cs` (no engine types, so EditMode tests cover it). `UiTokens` colours, sizes and every localisation key are unchanged. |
| Role icons | Eight glyphs (Driver wheel, Doors, Conductor ticket, Mechanic cog, Entertainer note, Navigator pin, Roof suitcase, Supervisor stamp), generated in code from distance functions, 96 px, tinted at use. Shown in the crew room rows, the HUD station plate and the HUD crew list. Shape now carries the identity, so colour is no longer the only cue. |
| Title | Narrow card on the left, the live city behind it, a bus destination-sign wordmark (text comes from the existing `menu.head.title` string, split at its space). The world is frozen behind the title, so the day clock (`TitleDaySeconds` = 150 s per day) and a slow camera swing run on real time in `MenuController`. |
| Menus | Rounded panel with soft shadow, raised buttons, rounded text fields. Every page is scaled to fit the canvas, so the 100 / 110 / 120 % interface-size setting keeps working. |
| Shift HUD | Rounded cards with soft shadows, glyph badges, your own crew row lit, alerts drop under the top row on a narrow canvas (large interface size) instead of overlapping the route card. |
| Driver HUD | Its text (speed, speed warnings) lives in the Stations assembly, so `ShiftHud.BackDriverHud` puts rounded cards behind it (one added line in `DemoGame`). |
| Results | Card with an accent header holding the title; the tally below. `SummaryText` still returns the full text. |

## Screenshots

Before (old build, `docs/img/ui/before`) and after (`docs/img/ui`, written by `UiRestylePlayModeTests`): `title`, `lobby`, `hud`, `settings_large`, `hud_large` at 720p and 1080p where noted by the file suffix (`_720`, `_1080`). The results card is written by the existing `ResultsPlayModeTests` to `docs/img/results`.

## Tests

* EditMode `UiShapesTests`: rounded box and soft shadow shape, every glyph non-empty and not a filled block, all eight differ, layout helpers.
* PlayMode `UiRestylePlayModeTests`: title wordmark, sun and camera move behind the frozen title, every menu page fits the canvas at all three interface sizes (English and Czech), crew room shows each station's own glyph, shift HUD fits at the largest size.
* Existing tests were not weakened.

## Not verified / limits

* Gamepad and keyboard navigation were not tried by hand; the menu flow tests (which drive `Handle(UiAction)`) pass, and the focus logic is unchanged.
* The player was not started without a `-tt` flag, because that would play audio (the rules ask for silent runs). The non-unattended path is the one the title test uses (`Flow.ShowFromSession(Title)`), and `MenuController.Init` still starts at the title when no `-tt` flag or batch mode is given.
* Font is still Unity's built-in legacy font; the wordmark is that font in bold, not drawn lettering.
* At the largest interface size (120 %) the driver "Over the speed limit" line, which belongs to the Stations assembly and cannot move, touches the right edge of the route card (see `hud_large_720.png`).
* `settings_large_720.png` was taken one frame before the panel re-fitted to the larger canvas, so it shows the panel touching the top and bottom; the fit test asserts the fitted layout.
* A first PlayMode run had two failures outside the UI (`A_Passenger_Skeleton_Tumbles...`, `Doors_Let_Crew_Out_Only_While_Open...`, both timing/physics tests, run while another Unity session shared the GPU) and one of mine (the join page's text box ran past the panel, fixed). The rerun passed 169/169.

## Results (this branch)

Compile green; EditMode 610 passed, 0 failed (1 skipped, as before); PlayMode 169/169; `Tools/Validation/run_all.py` green; Windows build succeeded; `net_smoke.py` PASS. Highest rung reached: automated tests passed (not human verified).
