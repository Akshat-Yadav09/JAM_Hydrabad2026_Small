# Pastel Pop UI Kit: design system

## Tokens (also in `Themes/pastelpop_tokens.json`)

| Token | Hex | Use |
|---|---|---|
| ink | `#191919` | every outline, text, lips |
| white | `#FFFFFF` | main surfaces |
| cream | `#FFF9ED` | secondary surfaces, page, tracks |
| yellow | `#FFDB9B` | primary actions |
| mint | `#83BE9C` | positive, confirm, success |
| lavender | `#C6C2FA` | secondary actions, panel headers |
| coral | `#F48D93` | alerts, destructive, close |
| peach | `#FFC8A8` | warm accent |
| blue | `#DDEAF1` | neutral info, image placeholders |
| grey | `#A6A6A6` | disabled outline and text |
| grey_fill | `#EDEDED` | disabled surfaces |
| focus | `#6C63D9` | keyboard and gamepad focus ring |

Derived tones are calculated, not chosen by hand: hover is 35 % towards white and pressed is 8 % towards ink.

## Geometry rules

- **Outline:** 2 px ink at 1x, drawn inside the shape (`align: inside`). Nine-slice edges therefore stay crisp, and nothing bleeds out of the texture bounds.
- **Lip:** pressable controls sit on a solid 3 px ink lip. When pressed, the face drops 3 px and the lip is hidden. Cards and panels stay flat, so you can tell what is clickable from its shape and not only its colour.
- **Radii:** xs 6, sm 10, md 16, lg 20 (cards), xl 24 (panels). Buttons and pills use half their height.
- **Spacing:** 4, 8, 12, 16, 24, 32, 48 or 64.
- **Buttons:** lg is 56 px high (220 px default width), md is 44 px (168 px) and sm is 32 px (112 px). Round icon buttons are 44 px, and 36 px when compact.
- **Focus margin:** every button and input texture carries a 4 px margin on all sides. The focus ring is drawn in that margin, so all 7 states share one footprint and can be swapped without moving the control.
- **Icons:** drawn on a 32 px grid with about 2 px of padding and a 2 px stroke. Line-only glyphs (close, back, search handle) use 2.75 px for optical balance. Fills come from the pastel tokens. Each icon is exported at 24 and 32 px and as SVG.
- **Type:** Nunito ExtraBold for headings and Nunito Bold for UI (SIL Open Font License 1.1, free for commercial use and redistribution). The scale is display 40, h1 32, h2 24, h3 20, body 16, label 14 and caption 12. **No text is baked into any exported asset.**

## Component states

default, hover, pressed, selected, disabled, focused, loading.

| State | Look |
|---|---|
| selected | an inner 2 px ring, a second outline 4 px inside the edge |
| disabled | grey fill, grey outline, no lip |
| focused | a 2 px focus-colour ring in the margin |
| loading | three ink dots, label hidden |

## Naming

`<category>_<kind>_<color>_<size>_<state>`, for example `button_primary_yellow_md_hover.png`. Panels: `panel_<kind>_9slice`. Icons: `icon_<name>_<24|32>.png` and `icon_<name>.svg`.

## Nine-slice margins

The margins are in `Nine_Slice/nine_slice_margins.json`, in 1x pixels; multiply them by 2 or 3 for the 2x and 3x files. Panels use a 24 px corner. The modal uses a 60 px top margin so that its header band does not stretch vertically.

## How the art is made

Every asset is vector geometry (rects, circles, paths and boolean shapes) drawn and exported by the Shapumi engine.

## Component anatomy

- **Raised control:** an ink lip 3 px below a face with a 2 px inside outline, inside a 4 px focus margin. Used for buttons, keys, steppers, page buttons, segments, ability slots and FABs.
- **Banded box:** a white face with a coloured 56 px header band and an ink divider. Used for modals, windows, cards and popups.
- **Medallion:** a circle with an icon, optionally on a 3 px lip, overlapping the panel's top edge. Used for popups, the pause menu, game over and achievements.
- **Ribbon:** a banner with folded tails, for section headers and the victory title.
- **Tube:** a thick coloured stroke over a wider ink stroke, for rings, arcs, wands and bows. It gives a single outline with round ends.

## Rarity colours

| Rarity | Hex |
|---|---|
| common | `#D6D6D6` |
| uncommon | `#83BE9C` |
| rare | `#9CCBE8` |
| epic | `#AFA5F7` |
| legendary | `#FFDB9B` |

Rarity is always shown by colour and pip count together, never by colour alone.
