# DR-0031 — Krea surface textures may ship

Date: 2026-12-29 · Task: F12 · Status: approved by the owner on 2026-12-29 (in the working session, after being told the rule below); the seat fabric is in the game; the other textures are pending.

## Decision

- Surface textures made in Krea with FLUX.2 [klein] 4B may be put in the game.
- This is an exception to "no external textures; no AI-generated images or models" (`ART_PRODUCTION_MASTER_PLAN.md`, section 4) and to "no Krea generation without new approval" (DR-0010), for tiling surface textures only. Models, characters, fonts, audio and every other AI model keep the old rules.
- First set: brick, painted plaster, asphalt, pavement slabs, bus seat fabric.
- Every file is listed in `ASSET_LICENCE_LOG.json` with its prompt, model and date. Flat colour stays the source of each surface's hue; the texture adds detail only, so removing it restores the look before.

## What the licence rests on (a reading, not legal advice)

- FLUX.2 [klein] 4B is published under Apache-2.0 (`THIRD_PARTY_SOFTWARE_AND_MODEL_LICENSES.md`, section 5). Krea's model picker describes the model used as the 4-billion-parameter Flux 2.
- Krea's pricing page lists a commercial licence for the plan in use.
- Krea's terms of use (https://www.krea.ai/terms, read 2026-12-29 through a page summary) claim no ownership of output, allow commercialising it only subject to Krea's policies and plan, may be changed by Krea at any time, give no warranty, and leave the user responsible for third-party claims.
- Nobody has had this reviewed legally. That is for the release review.

## Added 2026-12-31

The owner's Krea brief for the expansion asks for road, building, decal and dirt assets. Under it, cobbles, clay roof tiles and slate join the tiling set, and four flat marks (oil, two leaf piles, mud) are used as road decals, which goes beyond "tiling surface textures only". Same model and licence reading. Not yet seen in the running game.
