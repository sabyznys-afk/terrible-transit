# DR-0028 — A timetable: a time of day, and a time to be at each stop

Date: 2026-12-29 · Task: F21 · Status: see the plan for what is tested; not seen by the owner.

## What the crew sees

- A level's route card shows the time of day and by when the next stop is due, for example "06:01" and "due 06:02" at the right of its two level rows; past that (20 s grace) it reads "late, due 06:02". The card keeps its height, so the station panels under it stay clear.
- The hour follows the level's sky (`Timetable.StartSecFor`): fog 05:30, sunny 06:00 (the morning rush), rain 07:00, overcast 08:00, golden hour 17:00, night 22:00.
- The result card counts "Stops on time: X of Y". A stop driven past is never on time.

## How the times are made

- Each leg gets the share of the level's clock that its drive takes (`LegStartSec`); within it the due times come from the same assumptions as the time limit (cruise, braking, doors, boarding), with the level's own slack.
- **Model, not measured:** no played run has been compared with these times, so they may be too easy or too hard.

## What it does not do

- It does not pass or fail a level, pay money or change passengers. The balance gate and the level limits are untouched. Whether punctuality should pay or cost something is the owner's call.
- Free contracts have no timetable.
- A shift resumed from a checkpoint counts only the stops reached after resuming (the checkpoint format is unchanged).

## Network

The status message of a level gained `DueSec` (int32), `InTimeStops` and `TimedStops` (one byte each) after the flags byte. The host works them out; a client only shows them. Host and client must run the same build.
