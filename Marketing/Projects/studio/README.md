# Studio: how a video is made

1. `shots.py` describes every take (camera, cast, weather, bus driving, cues) and writes `shots.json`.
2. `film.py shots.json <folder> [--stills] [--only a,b]` runs the real game hidden and records it. It needs the filming build in `C:\tt-studio`: a copy of the game (commit 5ee37185) with `director/TTDirector.cs.txt` in `Assets/Scripts/Game` as `TTDirector.cs`, built with `build.ps1`. The `.txt` ending keeps it out of the shipped game.
3. `voice.py` speaks `lines.json` with Kokoro, `sfx.py` makes our own sound effects.
4. `projects/v*.py` are the editable cuts. Render one from this folder: `python edit.py projects/v1_last_bus.py` (result in `out/`).

`film.py`, `voice.py`, `sfx.py` and `build.ps1` use paths in `C:\tt-studio`. `edit.py` works from this folder.
The takes (`Recordings/first_five/*.mp4`, about 0.9 GB) stay on this PC and are not in git. The `.csv` beside each take is the game's own log of speed and falls.
