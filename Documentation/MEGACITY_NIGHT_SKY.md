# Night sky and night light

Candidate. Code: `Art/WN/Shaders/ToyboxSky.shader`, `ToyboxCommon.hlsl`.

- Three star layers hashed on the view direction (no screen grid), four colours, sizes set in pixels from screen
  derivatives, slight twinkle stronger near the horizon, halos on the bright ones.
- A faint Milky Way band, a moon with maria and halos, a violet band and warm town glow at the horizon.
- Clouds draw over the stars; stars fade out toward the horizon.
- City light: lit windows are a minority, street, park, bridge and shopfront lamps, and light pools round monuments
  through the lamp map.

Not checked: shimmer in motion (only stills were looked at). Glass and water reflections show no stars.
