# Visual quality report

Written 2026-12-31. The look is a stylised low-poly town, not photorealism. Nothing here is owner-approved and nobody has
played it. Characters: [CHARACTER_VISUAL_OVERHAUL_REPORT.md](../Characters/CHARACTER_VISUAL_OVERHAUL_REPORT.md). Earlier
graphics work: [GRAPHICS_OVERHAUL_REPORT.md](GRAPHICS_OVERHAUL_REPORT.md).

Pictures marked "game camera" are rendered by the game's camera in a Unity PlayMode test
(`LightingPicturesPlayModeTests`, run by name), without the HUD.

## Found and fixed

### A stand-in disc hid the driver's steering wheel

The game looks for a part called `steering_wheel`. The five bus models call it `control_Driver`. So a flat placeholder
disc was drawn over the real wheel: it hid the spokes and the instrument screen behind them, and the wheel did not turn with
the road. The centre of the screen is often covered by HUD plates, which is likely why it went unnoticed.

| Before | After (game camera) |
|---|---|
| ![before](../../docs/img/visual-2026-12-31/wheel_before.jpg) | ![after](../../docs/img/visual-2026-12-31/wheel_after.jpg) |

### Dropped luggage was plain teal boxes

The code called them placeholders. They are now suitcases with a handle and two straps in five colours. The size the
walking and throwing rules use is the same.

| Before | After (game camera) |
|---|---|
| ![before](../../docs/img/visual-2026-12-31/luggage_before.jpg) | ![after](../../docs/img/visual-2026-12-31/luggage_after.jpg) |

## Also changed

| Area | Change |
|---|---|
| City bus | Drawn by `TT_CityBus14R2` (rear hatch and lamps, side details, larger headlights, darker glass, wheel rims that no longer render black) |
| Stop marker | The floating tilted cube over each open stop is a pointed diamond |
| Overcast weather | Slightly stronger sun and darker ambient light, so objects cast soft shadows and the street looks less flat. The values are judged from pictures; the old ones are kept in the picture test as "flatter" |
| Driving HUD | The driver's own station plate is put away above 8 km/h and comes back under 3 km/h; the reverse reminder shows only when standing or off the road |

![city bus](../../docs/img/visual-2026-12-31/city_bus_r2.jpg)

## Looked at and left alone

- **Night** reads as night: dark sky, lit windows, street lamps with pools of light (game camera below).
- **Sunny, rain and golden hour** in the player build's own city views (`-ttCityShots`) showed no fault worth a change.
- **Ambient occlusion**: three other settings made no difference worth their cost in these pictures; unchanged.

![night](../../docs/img/visual-2026-12-31/night_street.jpg)

A first run of the picture test showed the street badly washed out. That was the test's fault: the test runner's own sun
lit the scene a second time. The player build never showed it.

## Seen in the built game

Taken from the Windows build of `3961586c` by the smoke run (`-ttSmoke`) and the city views (`-ttCityShots`).

At 37 km/h: the real wheel is in view, the driver's station plate is put away, and the next stop has its diamond marker.

![driving](../../docs/img/visual-2026-12-31/player_driving.jpg)

![bus stop](../../docs/img/visual-2026-12-31/player_bus_stop.jpg)

## Test results

Run on the owner's PC on 2026-12-31 at `98668e0`, the last commit that changes code or tests. The full table and the
skips are in [REALISM_GAMEPLAY_OVERHAUL_REPORT.md](REALISM_GAMEPLAY_OVERHAUL_REPORT.md#test-results).

- Unity EditMode: 2955 of 2959 passed, 0 failed, 4 skipped.
- Unity PlayMode, whole suite: 496 of 506 passed, **1 failed**, 9 skipped. The failure was the demo-edition smoke run
  ("the bus could not back out"). Its test class run alone passed 4 of 4.
- The five picture tests are among the 9 skips: they run only when named. They were run by name while the changes were
  being made.

## Not done or not judged

- Nobody has played it; motion (steering wheel turning, suitcases sliding, figures walking) was not watched.
- **The number on the cab's instrument screen always reads 00.** It is part of the bus model, not a live speedometer;
  the gauge at the lower left shows the real speed. The stand-in disc used to hide it, so it now shows. It should
  either follow the speed or be taken off the model.
- Where kerbed pavement sits at some corners, buses cross it ([REALISM_ROADGRAPH_REPORT.md](REALISM_ROADGRAPH_REPORT.md)).
- The owner's approval of the look.
