# Pastel Pop UI Kit v1.0 (free)

A soft, friendly game UI kit: pastel colours, thin ink outlines, rounded shapes and no baked-in text.

## What's inside

| Folder | Contents |
|---|---|
| `PNG/1x`, `PNG/2x`, `PNG/3x` | 857 transparent component files, one sub-folder per category |
| `SVG/` | the same components as SVG |
| `Nine_Slice/` | 436 stretchable frames at 1x, 2x and 3x, with `nine_slice_margins.json` |
| `Icons/` | 24 starter icons at 24, 32, 48, 64 and 96 px, plus SVG |
| `Example_Screens/` | 15 example screens (landscape and portrait) |
| `Themes/` | colour and size tokens as JSON and CSS, plus a GIMP / Aseprite palette |
| `Metadata/` | name, size, nine-slice margins and placement data for every file |
| `Documentation/` | step-by-step guide (Godot, Unity, web), design system and contact sheets |

Files per category: Buttons 354, Cards 35, Decorations 61, Forms 107, HUD 89, Navigation 55, Panels 49, Popups 24, Progress 83.

## Quick start

1. Import `PNG/2x` into your engine.
2. Frames ending in `_9slice` stretch; take their margins from `Nine_Slice/nine_slice_margins.json`.
3. Pressable controls share one footprint in every state. Move your label down 3 px in the pressed state.
4. Stat bars are three layers: frame, then fill, then cap. See `Documentation/GUIDE.md`.
5. Draw text with your engine. The kit is designed around **Nunito** (free, SIL OFL, Google Fonts; not included).

## More icons

The complete 133-icon set in the same style is a separate free pack: **Pastel Pop Icons**.

## Licence

Free for personal and commercial projects. Do not resell or redistribute the assets. Credit is appreciated but
not required. See `LICENSE.txt`.
