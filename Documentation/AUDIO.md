# Audio (2026-12-11)

Status: **IN PROGRESS. The sound layer works; every sound is a generated PLACEHOLDER. There is no soundtrack, no recorded sound and no voice.** Nobody has listened to it.

## What exists
| Part | Where | State |
|---|---|---|
| Bus names, voice limiter, ducking, music director (logic only, no engine) | `Game/Assets/Audio/Scripts` | tested (EditMode) |
| Placeholder clips, synthesized from sines, noise and our own note patterns (no third-party audio) | `PlaceholderSounds.cs` | tested for finite, audible, loop without a click |
| Event detection from the replicated view | `AudioCues.cs` | tested |
| Mixer, voice pool, engine, street and radio loops | `GameAudio.cs` | tested without an audio device |
| Volumes (master, music, effects, ambience, interface, voice) in Settings, saved | `GameSettings`, `MenuController` | in the build; not used by hand |

## How it works
- **Checks are silent.** Batch mode, any `-tt` argument or `-mute` sets the master listener to 0 every frame, so tests, the player smoke run and `net_smoke.py` never play through the speakers (`AudioTests`). A normal start keeps the volumes from Settings.
- A sound is an event over the **view** every screen already has (`ShiftView`). The host and each client run the same detector, so every machine plays each sound once and nothing about sound is sent over the network. No duplicates between host and client.
- First view after a start or a restart makes no sound (no burst on joining a running shift).
- Mixer: one gain per bus, `BusGain = master * bus`. This is a mixer in code with the names of the audio architecture. **No Unity AudioMixer asset exists**; one can replace the gains later.
- Voices: 12, kept by `VoiceLimiter` (a more important sound evicts a less important one; a footstep never evicts anything).
- Engine pitch and volume follow the speed (placeholder curve). Radio and karaoke follow the entertainer's setting. Menus have no engine or music; the sound pauses while a menu is open over a shift.
- Footsteps: own steps flat, other people's steps placed on the bus.

## Not done
- Real recordings and a soundtrack; a menu or lobby tune; voice and voice chat; acceleration and braking sounds beyond the pitch; hatch, wheel and mechanical sounds; passenger reactions beyond one "angry" sound.
- Tuning by ear, a loudness check, mixing, and a real AudioMixer asset with exposed parameters.
- Audio in the two-computer test.
