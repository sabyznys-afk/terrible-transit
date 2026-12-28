# DR-0021: a played game's bus never drives itself

Date: 2026-12-28. Status: implemented. Owner: asked for it after a playtest ("the bus moved by itself").

## Before

An empty driver seat let Clunky Auto drive to the next stop and wait; the recovery watchdog then sent it on every 30 s. A seat
occupied by a silent driver (still loading, lost input) got Clunky Auto at 60 % of the limit with no stop at all.

## Now

- A silent driver: the bus is brought to a stand at 2 m/s2 and held, the autopilot only keeping it on the road.
- An empty seat in a played game: the same, with a notice. The recovery layer leaves a sound standing bus alone.
- A broken bus still climbs the recovery ladder.
- Automated runs and the balance simulator keep Clunky Auto.

`UnmannedStop` and its tests are removed with the behaviour they described.

## What it costs

A small crew can no longer leave the wheel and have the bus carry on. That was the point of the old rule; the owner chose this.
