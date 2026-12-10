# Passenger production plan

Date: 2026-12-10. **Plan only: nothing in it is built.** Look rules: [ART_STYLE_BIBLE.md](ART_STYLE_BIBLE.md) section 7.

## 1. Starting point (measured)
- One model, 1.752 m, 1512 triangles, 8 material slots, 24 bones (16 plus 8 twist bones).
- Clips `idle` and `walk` are in the FBX. The demo does **not** play them as gameplay: it sets `Walking = false`.
- Unity Generic avatar valid. A trial Humanoid avatar was valid with animation warnings; retargeting untested. No neck, shoulders, toes or fingers.
- Gameplay already has 16 archetype behaviours (`Game/Assets/Scripts/Passengers/ArchetypeBehaviours.cs`) and states `Boarding, Seated, Standing, Agitated, Alighted` with Mood and Boredom 0 to 1. The traits there were invented from the names and are provisional.

## 2. Archetypes
The first eight are the production set (tasks D04a, D04b). Looks below are **proposals** that follow the existing behaviour.

| Archetype | Behaviour in code | Silhouette | Signature prop | Colour pair | Variations |
|---|---|---|---|---|---|
| Carl, commuter | stands by the door | medium, upright, square shoulders | satchel | navy, tan | coat / suit jacket; glasses |
| Gertrude, elderly | priority seat | short, bent, round | walking stick, handbag | plum, cream | hat / headscarf |
| Zed, loner | goes to the rear | tall, thin, hooded | headphones | charcoal, lime | hood up / down; backpack |
| Brad, rowdy | shoves ahead | wide chest, big arms | sports bag | orange, white | cap / headband |
| Stan, stickler | must sit | pear-shaped, stiff | rolled newspaper, umbrella | olive, brown | flat cap; waistcoat |
| Sally, night shift | sleeps past her stop | medium, slumped | neck pillow, lunch box | mint, slate | scrubs / work fleece |
| Chad, entitled | takes the priority seat | tall, broad, chin up | oversized phone, coffee | sky, sand | sunglasses; gilet |
| Karen, demanding | complains at once | upright, hands on hips | big shoulder bag | magenta, white | hair shape; scarf |

Later: Ron and Rhonda (pair, matching outfits), Tina (map and sun hat), Ian (small, hugging a book), Sid (long coat), then Rita (wheelchair), Pete (pram), Frank (flat cap, moustache), Cathy (bright, talking hands). **Rita and Pete need their own rigs or props and the ramp animations**; plan them as separate work.

Variation system: 2 body meshes per archetype are not needed. One body per archetype plus swappable hair or hat, one accessory and 2 palette swaps gives at least 8 combinations each. The choice must come from the passenger id so every player sees the same person.

## 3. Rig and avatar
1. One shared humanoid skeleton: add neck and two shoulder bones; fingers stay out.
2. Per-archetype proportions by bone scale at build time, not separate skeletons.
3. Unity Humanoid avatar, created by the import script, validated for all eight: valid, human, no import warnings.
4. Retarget test: one clip set drives all eight with feet within 3 cm of the floor and no limb passing through the torso in idle, walk and sit.

## 4. Animations
| Clip | Loop | Drives from | Notes |
|---|---|---|---|
| idle, idle_hold_rail | yes | Standing | rail variant when the bus moves |
| walk | yes | Boarding, moving to a spot | speed matched to movement |
| board_step | no | Boarding at a door | up 0.15 to 0.38 m |
| sit_down, sit_idle, stand_up | sit_idle loops | Seated | needs seat anchors (0.45 m seat height) |
| exit_step | no | Alighted | |
| react_lurch (left, right, brake) | no | lurch above threshold | additive on top of state |
| react_complain, react_call, react_cheer | no | `EscalationAction`, entertainment | |
| sleep | yes | Sally | |
| angry_idle | yes | Agitated | |
| fall, get_up | no | Active (physics) tier | ragdoll hand-off; return pose matching |

## 5. State machine driven by gameplay
Gameplay decides; animation only shows it.

| Gameplay | Animator parameter |
|---|---|
| `PassengerState` | `State` (int) |
| agent speed | `Speed` (float) |
| `Mood` | `Mood` (float), blends calm to angry |
| lurch G and direction | `Lurch` (trigger), `LurchDir` |
| `EscalationAction` | `Escalate` (int trigger) |
| seat assigned | `Seated` (bool) plus anchor transform |
| Active physics tier | animator off, ragdoll on |

Missing in gameplay today and needed first: passengers do not move between door and seat (they appear in place), there are no seat anchors, and no `Boarding`/`Exiting` path. Network: only state, seat and mood are replicated; clips are chosen locally.

## 6. Order of work and estimate
Estimates are agent working days, **assumed, not measured**; owner review time is extra.

| Step | Content | Days | Depends on |
|---|---|---|---|
| P1 | One new passenger to the target proportions, with face | 1 to 2 | style spec approved |
| P2 | Humanoid skeleton, import script, validation | 1 | P1 |
| P3 | State machine with idle and walk driven by gameplay | 1 | P2 |
| P4 | Seat anchors, sit and stand, boarding and exit movement | 2 to 3 | P3, bus decision |
| P5 | Remaining 7 archetypes and variation system | 3 to 5 | P1 approved |
| P6 | Reactions, anger, sleep | 2 | P3 |
| P7 | Fall and get up with ragdoll hand-off | 2 to 4 | B04, known ragdoll test failures |

Risk: BoneDry produced only `idle_breathe` and `walk_cycle` procedurally here. Whether it can author sitting, reacting and falling well enough is **unproven**; P4 starts with that test, and hand keyframing in Blender by script is the fallback.
