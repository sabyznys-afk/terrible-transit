# DR-0026 — Driver mirrors, look back, and passengers who sway before they fall

Date: 2026-12-29 · Tasks: F18 (P-08), F19 (P-09, part) · Status: see the plan for what is tested; not seen by the owner.

## Mirrors (F18)

- Both outside mirrors show a real rear view (`DriverMirrors`): one 128×288 picture each, far plane 100 m, no shadows, no post-processing.
- Drawn only while this player sits at the wheel in first person, one mirror a frame (every other frame on the Medium quality level and below). Nobody else pays for them.
- Hold **Left Ctrl** (`view.back`, rebindable) to look over the shoulder: the eye leans 0.45 m into the aisle and looks straight back. No gamepad binding: recorded as a gap in `PadCoverage` (every pad button is taken, and the pad has no look stick yet). A saved key map that already uses Left Ctrl keeps the player's binding and leaves look-back unbound.
- The glass sits where the city bus model has its mirror heads. Other bus bodies use the same rule (from their width and length); their fit is **not verified**.
- **Not measured:** frame time with the mirrors on, and whether the glass is large enough to read at 1080p.

## Passengers (F19)

- A rider on their feet now sways with the bus (up to 8°, 25°/s), forward under braking and outwards in a bend; braced types sway less.
- A full service brake (5 m/s²) no longer throws an average rider down (the old limit was 4.2 m/s²). Frail Gertrude still falls; a hard hit (7 m/s²) still throws the braced ones, and flying bags still knock anybody over.
- Not done: walking back after a ragdoll fall, ramped walking speed and turns, facing the arriving bus.
