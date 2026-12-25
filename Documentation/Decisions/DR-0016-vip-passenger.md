# DR-0016: a VIP passenger

Status: **PROPOSAL, awaiting owner confirmation.** Added 2026-12-25 after the owner asked for the missing game mechanics; every number is PROVISIONAL and nothing has been played.

## Decision
- One of the passengers waiting at the stops when a shift (or level leg) is set up is the VIP. The pick comes from the shift's seed with its own draw, so the rest of the shift is unchanged and a resumed shift picks the same person. Crowds added by events are never the VIP.
- The crew is told when the VIP boards and when they arrive (all screens). A VIP who gets out while not agitated tips 15 cash, paid with a passed shift on top of the stowed-case tip. A failed level pays no tip.
- The achievements `vip_first` and `vip_25` get their source (a career total; the career line is now version 2 and still reads version 1). Like the other career facts they count only with `ExtraAchievementFacts` on, which is off by default.
- Wire: two new notice codes and one byte in the shift receipt (wire format 7, not released). Checkpoint format 3: a checkpoint saved by an earlier build is not offered.

## Open for the owner
The VIP has no look of their own. A gold "VIP" text hangs over their head on every screen (the host's view now carries their id); a model or a proper icon is the owner's call. The marker has never been seen on screen.

## Evidence
`VipPassengerTests` (8) and the career test, outside Unity. The messages, result lines and tip in `DemoGame` compile and have not run. New strings in six languages besides English and Czech were not reviewed by a speaker.
