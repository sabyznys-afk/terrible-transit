# Audio and atmosphere (EX-A, phase 2)

**Nothing here has been listened to.** The numbers below are measurements of the files; whether they sound like an engine,
rain or a village is unknown until the owner listens. Nothing was run in Unity.

## What existed before
- Placeholder sounds synthesized in code (`PlaceholderSounds.cs`): one engine loop for every bus, one street hum, doors, events.
- 230 candidate action sounds and music stems in `Assets/Audio/Candidates`, behind a Settings switch and **not in the player
  build** (intentional, see `CandidateAudio.cs`). That is unchanged.
- No road, rain, district, passenger or announcement sound apart from those candidates.

## What is new
56 procedural WAV files (mono 16 bit, 4.6 MB, Git LFS) in `Game/Assets/Audio/Resources/Atmosphere`, made by
`Tools/Audio/make_atmosphere.py` (noise, sines, filters; no samples, voices or downloads). Because they are under `Resources`,
**they are part of a player build**, unlike the candidates. Imported as Vorbis quality 0.6 (import settings in the `.meta` files;
the imported size was not measured). Per-file numbers: `Tools/Audio/atmosphere_manifest.json`.
Rebuild: `python Tools/Audio/make_atmosphere.py` (needs numpy). Check: `python Tools/Audio/make_atmosphere.py --verify`.

| Group | Files | Seconds | LUFS | Max true peak dBTP | Longest silence in a loop / late start | Worst seam step / 99.5th percentile step | KB |
|---|---|---|---|---|---|---|---|
| Engines | 5 | 2.00-2.00 | -20.00 to -20.00 | -5.51 | 0.00 s | 0.63 | 430 |
| Doors | 4 | 0.75-1.00 | -18.13 to -18.00 | -1.59 | lead 0.001 s | not a loop | 142 |
| Road | 5 | 3.00-3.00 | -25.00 to -25.00 | -7.78 | 0.00 s | 0.40 | 646 |
| Rain | 1 | 5.00-5.00 | -25.00 to -25.00 | -8.78 | 0.00 s | 0.37 | 215 |
| District ambience | 9 | 6.00-6.00 | -25.00 to -25.00 | -7.24 | 0.00 s | 0.28 | 1687 |
| Passengers | 5 | 0.55-6.00 | -26.00 to -25.00 | -6.61 | 0.00 s | 0.07 | 268 |
| Chimes | 4 | 1.01-1.63 | -18.00 to -17.95 | -5.99 | lead 0.000 s | not a loop | 216 |
| Stop phrases | 23 | 0.93-1.44 | -20.00 to -20.00 | -8.29 | lead 0.004 s | not a loop | 847 |

Loudness targets: engine -20, loops -25, one-shots -18, stop phrases -20, passenger noises -26 LUFS (all +/- 2). Loops are
periodic by construction. Unity's Vorbis import could still change a seam; not checked.

## What plays in the game
All through `AtmosphereAudio`, ticked every frame from `DemoGame.SyncActionAudio`; only while a shift is on screen.

| Sound | When |
|---|---|
| Engine per bus (city, mini, party, regional, highway) | replaces the placeholder engine loop; pitch and volume follow speed and load as before |
| Doors: air (all buses but mini), sliding (mini) | replace the placeholder door sounds, same moments |
| Road: asphalt, cobbles (Historic district), bridge (over the river), gravel (village districts) | by the bus's position; level and pitch follow speed |
| Wet tyres | weather wetness and speed |
| Rain on the roof | weather rain amount; left out while a candidate rain sky bed is playing |
| District ambience (9 loops for the 14 named districts) | by the bus's position, cross-faded; 40 % quieter at night; replaces the placeholder street hum |
| Passenger murmur; cough, rustle, phone, hum | riders aboard: murmur grows up to 12; a noise every few seconds at a random rider |
| Stop announcement: chime, then a public-address phrase | once per stop, within 80 m |

Volumes follow the existing Ambience (district, rain, murmur) and SFX (road, engine, doors, announcements) sliders. There is no
separate switch.

## Limits and what is not connected
- **Lines X1, 24 and N7 (`TransitLines.cs`) are not driven by the game**: nothing calls `TransitNetwork.Plan` outside its own file.
  Their chimes and stop phrases are used only where a stop of a played route lies within 60 m of one of their stops; otherwise the
  general chime and one of two general phrases play. Which stops match in play was not measured. When the lines are connected,
  call `Atmosphere.Announce(lineId, stopName)`.
- The phrases contain **no words**: formant noise with the syllable rhythm and vowels of the stop name, through a narrow "PA" filter.
  The murmur is the same kind of noise. No captions were added (HUD belongs to another work package).
- On lines that are not generated, the stop's place is estimated straight ahead of the bus; after a bend the match can miss.
- No atmosphere in the depot or menus. No other traffic, weather thunder or indoor/outdoor filtering.
- Road surfaces come from the district and the river, not from the mesh under each wheel.
- `make_atmosphere.py --verify` is not part of `Tools/Validation/run_all.py` (not an audio-owned file).

## Checks
- `make_atmosphere.py` and `--verify`: 56 files within limits.
- `AtmosphereAudioTests` (EditMode): files exist for every bus, district, road surface and line stop.
