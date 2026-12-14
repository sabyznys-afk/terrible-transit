# Daylight and sun shafts

Candidate. Code: `Art/WN/Runtime/ToyboxWeather.cs`, `ToyboxSunShafts.cs`, `Art/WN/Resources/ToyboxSunShafts.shader`.

A URP render graph pass (quarter resolution: sky mask cut by depth and clouds, two 12-sample radial blurs, additive
composite) enqueued from the weather controller for game cameras. It adds no pass at night, with the sun behind the
camera or below the horizon, or with strength zero.

| Preset | Shaft strength |
|---|---|
| sunny | 0.32 |
| golden hour | 0.85 |
| overcast | 0.03 |
| rain | 0.10 |
| fog | 0.24 |
| night | 0 |

Sunny sun elevation 39 degrees, golden hour 14 degrees and ahead-left of a northbound bus.

Checked in the built game by taking one view with and without the pass (`sun_rays_cathedral` / `_off`): the light
wraps the spires and the shaded side stays dark. The effect is deliberately subtle. GPU cost of the pass alone has
not been measured. Water and glass that write no depth do not block shafts; shadows end at 150 m.
