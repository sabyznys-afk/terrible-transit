# UI design system: Toybox Transit (F09)

Status: **candidate, not approved by the owner.** Source of the direction: `Documentation/ART_STYLE_BIBLE.md` section 9.

## Idea

The interface is the signage and paperwork of a small, slightly chaotic city transit company: destination boards, line
numbers on coloured discs, route diagrams with stops, control-room panels and printed tickets. One memorable thing per
screen (a board, a route line, a ticket); everything around it stays flat and quiet. No gradients as decoration, no glass,
no generic game-menu chrome.

## Code

| Layer | Where | What |
|---|---|---|
| Tokens (engine-free) | `Scripts/UI/UiPalette.cs`, `UiFramework.cs` (`UiTokens`) | colours, type scale, radii, motion times |
| Icons (engine-free) | `Scripts/UI/UiIconShapes.cs` (`UiIcon`), `UiShapes.cs` (8 role glyphs) | shapes drawn at run time |
| Kit | `Scripts/UI/Runtime/UiKit.cs` | panels, boxes, text, bullets, chips, key caps, toggles, sliders, bars, stars, dashes |
| Sprites, fonts, motion | `Scripts/UI/Runtime/UiArt.cs`, `UiFontSet.cs`, `UiMotion.cs` | |
| Facades | `Scripts/Game/UiStyle.cs`, `UiFonts.cs` | the older names, still used by game code and tests |

A screen never writes a colour, a font or a sprite of its own: it uses the tokens and the kit.

## Colour

| Token | Hex | Use |
|---|---|---|
| Ink | #15222B | ground of panels and dashboards |
| InkRaised / InkSunken / Line | #1F333F / #0F1920 / #33505E | rows and keys / wells and tracks / dividers |
| Teal / TealDeep | #05757F / #045860 | headers, route lines, current state. Text on teal is Cream only |
| Amber | #FAA614 | focus and the primary action. Text on amber is Ink |
| Cream / CreamDim | #F5F1E6 / #E4DDCB | text on ink; paper of tickets and signs (text on it is Ink or MutedOnCream) |
| Muted / MutedOnCream | #B7C3CB / #55666F | secondary text on ink / on paper. Never Muted on teal |
| Attention (`UiTokens.Accent`) | #FFB21F | highlighted values, near-limit warnings |
| Good | #5FD38A | confirmed, ready |
| Danger (`UiTokens.Danger`) | #FF6B5E | warnings and danger only |

State is never colour alone: pair it with an icon, a shape, a word or a position.

## Type

Real font files ship with the game (SIL OFL 1.1): **Rubik** for all reading text (`UiFace.Regular/Bold/Black`),
**Sofia Sans Extra Condensed** only for signage (`UiFace.Sign/SignHeavy`: wordmark, destination boards, line numbers, big
readouts), **Noto Sans SC** for Chinese in every face. The style bible asks for one rounded sans; the condensed signage
face is a deliberate second voice and is listed as a deviation for the owner to judge.

Scale (reference units): Caption 14, Label 16, Body 18, Title 22, Heading 30, Display 48, Hero 84. Nothing under 14
(best fit may shrink a long translation, never below 12). A text box is at least `UiKit.LineHeight(size)` tall.
Sentence case; capitals only on the wordmark.

## Space, shape, motion

Spacing steps 4, 8, 12, 16, 24, 32, 48. Radii 4 (chips, keys), 8 (rows), 12 (panels). Panels: ink, 1 px Line outline, soft
shadow. Rows that can be chosen are raised (a 3 px InkSunken edge below); information is not.

Motion is 120-240 ms, ease-out, only to show that something arrived or changed (`UiMotion.Appear`). With reduced motion
nothing travels. No idle animation in menus.

## Layout

Canvases use `ScaleWithScreenSize`, reference 1280x800, match 0.5. The canvas in reference units is about:
1349x759 (16:9), 1280x800 (16:10), 1564x655 (21:9), and down to ~1303x546 with the 120 % interface scale.
Anchor to corners and edges; **reflow** for a short canvas (drop decoration, tighten rows, scroll), do not only shrink.
Everything keeps 24 units from the screen edge in menus and 40 in the HUD (safe area 64x40 where `HudLegibility` checks it).

## HUD rules

* The centre of the screen stays empty: at 1280x800 the rectangle x 440..840, y 260..440.
* Fixed places: route top-left, crew top-right, alerts top-centre, speed bottom-left, station plate bottom-centre, map bottom-right or left of it. Panels never overlap.
* A HUD panel is a dashboard instrument, not a list of sentences: one big value, its label, then detail.
* Red only when something is wrong now; amber when it is about to be.

## Text and languages

No literal strings: every visible word is a key in `Game/Assets/UI/Localization/Tables/<lang>.txt`
(cs, de, en, es, fr, pt-BR, ru, zh-Hans). Boxes are sized for German and Russian, not for English. Every text box must pass
the overflow tests in all eight languages.

## Input

Every choice is a `MenuFlow` item and works with mouse (hover focuses, click presses), keyboard (arrows, Enter, Esc) and
pad (stick or d-pad, A, B). The focused thing is filled amber with ink text. Key hints at the bottom of a screen name the
keys that work there.

## What tests pin (do not break, do not weaken)

Menu rows are direct children `Shade/Panel/<itemId>` with a `Button`; the row's own `Image.color` is
`UiStyle.Tok(UiStyle.ButtonFocus)` exactly when focused. `Shade/Panel/Wordmark` holds "TERRIBLE" first. Crew rows hold
`Mark/Glyph` with `UiStyle.RoleGlyph(n)`. The station HUD holds `Station/Plate/Glyph`. Every graphic whose name does not
end in `Shadow` or equal `Shade` stays inside the canvas. HUD panels keep their names (`Route`, `Crew`, `Alerts`,
`Station`, `SpeedCard`, `Map`, `Arrow`).

## Text in taller faces

The Chinese face stands taller than the Latin ones. A wrapped paragraph calls `UiKit.FitWrapped` instead of relying on
Unity's best fit (which shrinks Chinese far too much), and a single large number in a fixed box overflows vertically
rather than truncating (otherwise Unity drops it).
