# Visual design specification: "Toybox Transit" (G01)

Date: 2026-12-10. **Status: direction approved by the owner on 2026-12-10 (DR-0005). No asset is approved by that.**

This document states the intended look first (sections 1 to 8) and then judges the existing assets against it (section 10). Where an existing asset disagrees with the intent, the asset changes, not the intent.

## 1. What the visuals must do
The game is eight people running one bus while everything goes wrong. In order of priority:

1. **Read at a glance.** From any station a player can tell who is where, which passenger is about to be trouble, and which control is theirs.
2. **Make failure funny.** Passengers and luggage react broadly; nothing looks like injury or real disaster.
3. **Hold up in motion and in a crowd.** Up to 8 crew and 40 passengers, on screen and moving.
4. **Be producible** by a very small team from scripts: no hand-painted textures, no scanned data.

**Tone:** a cheerful painted tin toy of a mid-sized European town. Warm daylight, saturated but not neon, clean.
**Not:** photorealism, grime and decay, voxel blocks, flat-shaded faceted "asset pack" look on characters, real brands, real cities.

## 2. Proportions and shape
| Rule | Target |
|---|---|
| Unit and pivot | 1 unit = 1 m; pivot on the ground; front +Z |
| Adult height | 1.75 m average, 1.55 to 1.95 m across archetypes |
| Character head | **1/5 of body height** (toy proportion; readable faces at bus distance) |
| Hands, feet | about 1.2 x realistic |
| Torso silhouette | each archetype has one dominant shape (round, tall, wide, bent, top-heavy) |
| Edges | bevelled: every edge a player can see within 5 m has a bevel of at least 1 cm |
| Smallest part | 3 cm thick; thinner things (wires, straps) are enlarged to 3 cm |
| Interaction objects | 1.3 x real size, with a visible moving part (lever, wheel, big button) |
| Architecture | slightly compressed: floors 3.0 to 3.4 m, doors 2.2 m, windows oversized |

## 3. Geometry density
LOD0 triangle targets. They are design targets; **none has been confirmed by a frame-time measurement.**

| Class | LOD0 | LOD1 | LOD2 | Notes |
|---|---|---|---|---|
| City bus, exterior and interior | 60 000 | 30 000 | 12 000 | interior parts drop first |
| Crew character | 6 000 | 3 000 | 1 000 | |
| Passenger | 4 000 | 2 000 | 700 | 40 on screen: 160 000 worst case |
| Building bay | 3 000 | 800 | box | |
| Prop | 800 | 300 | culled | |

Density goes where the player looks: faces, hands, station controls. Flat walls stay flat.

## 4. Colour
### 4.1 Roles of colour
| Meaning | Colour | Rule |
|---|---|---|
| Our bus | teal `#05757F`, amber stripe `#FAA614`, off-white `#EDEDE5` | nothing else in the world uses this combination |
| Something you can hold | yellow `#F5BD0D` | rails, handles, straps |
| Trouble | red `#D91F14` | reserved: upset passengers, alarms, broken parts. **No crew role is red** |
| World | muted brick, ochre, light stone, slate | lower saturation than characters |
| Passengers | one signature colour pair per archetype | saturation above the world, below crew |

### 4.2 Crew role colours (each also has a number and an icon shape, never colour alone)
| Role | Colour | Contrast on UI panel |
|---|---|---|
| 1 Driver | `#F5F1E6` white | 14.4 : 1 |
| 2 Navigator | `#F2872B` orange | 6.4 : 1 |
| 3 Conductor | `#F5C518` gold | 9.9 : 1 |
| 4 Door operator | `#46B35A` green | 6.1 : 1 |
| 5 Mechanic | `#1FA7A0` teal-green | 5.5 : 1 |
| 6 Roof operator | `#4C7CF0` blue | 4.2 : 1 |
| 7 Entertainer | `#A45BD6` violet | 3.9 : 1 |
| 8 Supervisor | `#EC6FB0` pink | 5.8 : 1 |

Role colours are for icons, plates and clothing (3 : 1 minimum). Text is always UI ink.

## 5. Materials
- One shading model: URP Lit, matte (smoothness under 0.4) except glass, chrome trim and wet paint accents.
- No photo textures. Colour comes from palette materials or one shared 512 px palette atlas, so a model has **1 to 4 material slots**.
- Soft vertex-colour or baked occlusion in creases to avoid a plastic look.
- Glass: one tinted transparent material; passengers behind it stay readable.
- Emissive only for lamps, signs, screens and active controls.
- Colour space: the project is **Gamma**. Moving to Linear is recommended before lighting is tuned (open decision; it changes every colour's appearance).

## 6. Lighting
| Element | Target |
|---|---|
| Sun | one, warm (about 5200 K look), 40 to 50 degrees, long enough shadows to show shape |
| Ambient | bright, cool sky and warm ground gradient, so shadowed faces never go near black |
| Cabin | bright and even; no hotspots on the ceiling, no glare on glass |
| Shadows | soft, no visible staircase edges at 10 m |
| Depth | light distance fog that hides where the world ends |
| Post | gentle: tone mapping and a little bloom on emissives only |
| Night and weather (later) | colour change and lamps, never loss of readability inside the bus |

## 7. Characters
- Rounded, chunky, smooth-shaded; simple big eyes and brows that can show calm, annoyed, angry, scared, asleep, delighted.
- Archetypes differ **first by silhouette** (height, width, posture), second by one signature prop, third by colour. Test: solid black silhouettes of all archetypes are told apart at 100 px height.
- Crew wear one company uniform with a role-colour sash and cap, so they never read as passengers.
- Mood is acted: posture, head and arms. Colour change and icons only support it.
- Falls are bouncy and harmless; people always get back up.
- Plan: [PASSENGER_PRODUCTION_PLAN.md](PASSENGER_PRODUCTION_PLAN.md).

## 8. Environment
- Modular kit on a 3 m grid; bays 9, 12 m; corner pieces; closed backs and sides wherever a camera can see them.
- Districts differ by roofline, wall palette and signature props, not by new shapes for everything.
- A bus stop must be recognisable at 80 m: shelter silhouette plus a tall sign with the company colour.
- Vegetation: rounded clumps, two or three greens, same softness as characters.
- Traffic: toy-like, simpler than our bus, never teal and amber.
- Road markings and signs are shapes of our own design with large symbols; no real national sign sets copied.
- The world has no visible edge from any gameplay camera.

## 9. UI visual language
| Element | Rule |
|---|---|
| Panel | dark blue-grey `#15222B` at 85 % or more, rounded 8 px, never bare text on the world |
| Ink / muted | `#F5F1E6` (14.4 : 1) / `#B7C3CB` (9.0 : 1) |
| Attention / good / bad | `#FFB21F` (9.0) / `#5FD38A` (8.6) / `#FF6B5E` (5.8), each with an icon |
| Type | one rounded sans with an open licence (for example OFL), 3 sizes, minimum 18 px at 1080p |
| Layout | route and passengers top left, own station bottom centre, crew status top right; safe margin 5 % |
| In-world | a station plate in the role colour, a prompt inside the interaction zone, a progress ring on the control |
| Motion | 150 to 250 ms eases; nothing blinks faster than 3 times a second |
| Text | every string through the localisation table (G10) |

Contrast values are computed (WCAG formula) against the opaque panel colour; they have not been checked on screen.

## 10. Existing assets judged against this specification
| Asset | Fits | Does not fit | Verdict |
|---|---|---|---|
| WN bus (12 m) | colour scheme, yellow rails, clean shapes | sharp edges; 28 material slots; ceiling hotspots; 0.56 m aisle; wrong seat count | art test; replace after DR-0004 |
| WN passenger | height, rig, simple materials | head about 1/7 not 1/5; faceted; no expressions; one look | **rebuild** |
| Street buildings | warm palette, readable windows, own lettering | sharp edges, blank backs and sides, flat repetition | keep as blockout, revise |
| Street props | readable bench, shelter, sign | thin parts under 3 cm possible (not measured), sharp edges | revise |
| Trees | readable | faceted, unlike the soft target | revise |
| Rocks | none | dark, detailed, textured, floating look | **do not use** |
| Potemkin corner | none | blank face, procedural noise texture | **do not use** |
| Lighting | bright daylight | blocky shadow edges, world ends in a flat plane, no fog | tune |
| Demo HUD | information is there | bare debug text over the world, no hierarchy | replace (G03) |

Pictures behind these judgments: `docs/img/demo.png`, `Reports/asset_pipeline/unity/`. They are the agent's visual review, **not the owner's**.

## 11. Quality standard
Measurable acceptance criteria for each family: [ASSET_ACCEPTANCE_CRITERIA.md](ASSET_ACCEPTANCE_CRITERIA.md).
