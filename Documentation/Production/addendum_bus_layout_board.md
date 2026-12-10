
## Addendum: bus layout follow-up (DR-0004, not scheduled, no dates)

| ID | Task | Depends on | Acceptance |
|---|---|---|---|
| BL-01 | Done 2026-12-10: owner approved the 14.5 m City Bus | DR-0004 | Decision recorded |
| BL-02 | Build the 14.5 m, 24-seat city bus art with station furniture, LODs, colliders, pivots, anchors (part of G05) | BL-01 | Layout tests pass against the model's colliders |
| BL-03 | Crew movement and ladder climbing in the bus frame (part of A03) | BL-01 | Eight bots reach their stations in a lurching bus |
| BL-04 | Host-side station distance rule, radius 0.5 m (part of C05, A15) | BL-01 | Claims from outside the zone are denied |
| BL-05 | Station layout or double-up rule for the minibus and both coaches | BL-01 | Written rule plus greybox per vehicle |
| BL-06 | Passenger sitting pose and crew-passenger collision rule | BL-02 | Boarding with a full crew never deadlocks |
