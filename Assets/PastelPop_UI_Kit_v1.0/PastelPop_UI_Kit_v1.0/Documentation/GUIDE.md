# Pastel Pop UI Kit: developer guide

This guide covers importing the kit, resizing frames, recolouring, building a menu and using component states. It ends with short recipes for Godot, Unity and web engines.

## 1. What is in the box

| Folder | Contents |
|---|---|
| `PNG/1x`, `PNG/2x`, `PNG/3x` | Transparent component textures, one sub-folder per category |
| `SVG/<Category>` | The same components as SVG, written as plain paths without `<use>` |
| `Icons/PNG/<size>px`, `Icons/SVG` | 24 starter icons at 24, 32, 48, 64 and 96 px, plus SVG. The full 133-icon set is the free *Pastel Pop Icons* pack |
| `Nine_Slice` | Every stretchable frame at 1x, 2x and 3x, plus `nine_slice_margins.json` |
| `Example_Screens` | Example screens in landscape and portrait, built from kit parts only |
| `Themes` | Design tokens as JSON and CSS, plus a GIMP / Aseprite palette (`.gpl`) |
| `Metadata` | `assets.json` (every asset) and one file per category |
| `Documentation` | This guide, the design system and contact sheets |

**Names:** files are named `<category>_<kind>_<colour>_<size>_<state>`, for example `button_primary_mint_md_pressed.png`. A frame you can stretch ends in `_9slice`.

**No text is baked into the art.** Draw labels, numbers and titles with your engine's text system. The kit uses [Nunito](https://fonts.google.com/specimen/Nunito) (SIL Open Font License): ExtraBold 800 for headings and Bold 700 for labels. Nunito is not bundled with the kit; download it from Google Fonts and keep its licence with your game.

## 2. Which resolution to use

Every asset is drawn at **1x = the size you see in the screens** (1280×720 landscape, 720×1280 portrait).

- For a 1280×720 or 1920×1080 game, use `1x`, or `2x` scaled to 0.5–0.75 for sharper edges.
- For high-DPI phones, or 4K, use `2x` or `3x`.
- SVG scales without limit where your engine supports it. See section 5.

## 3. Nine-slice (stretchable frames)

Each `_9slice` texture has its margins in `Nine_Slice/nine_slice_margins.json`, given in 1x pixels. Multiply them by 2 or 3 for the 2x and 3x files.

```json
"panel_standard_9slice": {"margins_1x": {"left": 26, "top": 26, "right": 26, "bottom": 26}}
```

The four corners never scale, the edges stretch in one direction and the centre stretches both ways. Because the 2 px outline is drawn inside each shape, the edges stay crisp at any size.

Pressable textures (buttons, keys, segments) include a 3 px ink lip under the face and a 4 px margin around everything. When you stretch them, keep the bottom margin at least `lip + 4`. The metadata lists the face rectangle as `face_px`.

## 4. Component states

Every pressable control has the same footprint in every state, so you can swap textures without moving anything.

| State | Look | When |
|---|---|---|
| default | face resting on the ink lip | idle |
| hover | lighter face | pointer over it |
| pressed | face moved down 3 px, no lip | held |
| selected | second inner outline | toggled on, current tab |
| disabled | grey face, grey outline, no lip | not available |
| focused | 2 px focus ring (`#6C63D9`) in the margin | keyboard or gamepad focus |
| loading | three dots, hide your label | waiting on the network |

**Pressed state:** move the label down 3 px too. In the metadata this is `pressed_offset_y`.

**Meaning never depends on colour alone.** Errors carry an icon, toggles move their knob, and disabled controls lose their lip.

## 5. Recolouring

- **PNG:** the fills are flat, so the engine's colour modulate works well on the white and cream assets. This applies to `panel_standard`, `button_round_white`, the soft blobs and the dot pattern. Coloured assets come pre-made in 6 accents.
- **SVG:** every fill is a plain hex value from `Themes/pastelpop_tokens.json`. Search and replace one hex value to recolour a whole set. For example, replace `#FFDB9B` (yellow) with your brand colour.

## 6. Building a menu (any engine)

1. **Background:** `Decorations/background_landscape_1.png`, or a flat `#FFF9ED` fill plus a few `deco_blob_*` shapes.
2. **Panel:** `Panels/panel_modal_lavender_9slice.png`, stretched to the size you need. The header band is 56 px tall; put your title text inside it.
3. **Buttons:** `Buttons/button_primary_yellow_md_*.png` for the main action and `button_secondary_md_*` for the others. Space them 16 px apart.
4. **Close button:** `button_icon_close_*` at the panel's top-right corner, 6 px inside it.
5. **HUD:** `HUD/hud_counter_coin.png` and a stat bar. Stat bars are three layers, drawn in this order: `hud_bar_health_frame` (track), `hud_bar_health_fill` stretched inside the frame's `fill_area_px`, then `hud_bar_health_cap` (the icon circle) at the frame's top-left. The fill starts under the cap, so it reaches the icon with no gap. Boss bars work the same way with `hud_boss_bar_cap`.
6. **Feedback:** `Popups/toast_success.png` slides in from the top.

The example screens use exactly these parts.

## 7. Replacing placeholder content

- Cards and windows list their placeholder areas in the metadata: `art_px`, `portrait_px`, `item_center_px`, `text_top_px` and `content_px`. Put your own art or text there.
- Icons are separate files. Place any `icon_*` in a button's icon well or in a card's item well.
- The example screens use a made-up game ("Pip & Petal"). They are layout references, not assets for your game's identity.

## 8. Design tokens

`Themes/pastelpop_tokens.json` holds the palette, derived hover and pressed tones, radii, spacing, button sizes, icon grid, type scale and state list. `pastelpop_tokens.css` has the same values as CSS custom properties, and `pastelpop_palette.gpl` imports into GIMP, Aseprite or Krita.

## 9. Engine recipes

### Godot 4

- **Import:** copy the `PNG/2x` folder into `res://ui/`. Under Import, set *Filter* to **Linear** with *Mipmaps* off. For pixel-exact UI at 1x, you can use the 1x set without filtering.
- **Panels:** create a `StyleBoxTexture`, set *Texture* to the panel and set the four *Texture Margin* values from `nine_slice_margins.json`, times 2 for 2x. Assign it to a `PanelContainer`'s `panel` style.
- **Buttons:** create one `StyleBoxTexture` per state and assign them to the `Button` theme's `normal`, `hover`, `pressed`, `disabled` and `focus` styles. Set the content margins so the label sits inside `face_px`. Give the pressed style a top content margin 3 px larger, so the label drops with the face.
- **Bars:** use a `TextureProgressBar` with `under` set to the frame, `progress` set to the fill and `over` set to the cap. Set *Texture Progress Offset* to the fill area's top-left. Turn on *Nine Patch Stretch* and use the fill's margins.
- **Rings:** use `progress_ring_track` with a `TextureProgressBar` in radial mode, or swap between the 10 % step textures.
- **SVG:** Godot imports SVG as a texture at the scale set in its import options.

### Unity (uGUI and UI Toolkit)

- **Import:** *Texture Type* **Sprite (2D and UI)**, *Mesh Type* **Full Rect**, *Compression* none or high quality. Set *Pixels Per Unit* to 100, or to 200 for the 2x set.
- **Nine-slice:** in the Sprite Editor, set *Border* L/T/R/B from `nine_slice_margins.json`. Then use `Image` with *Image Type* **Sliced**. In UI Toolkit, use `-unity-slice-left/top/right/bottom`.
- **Buttons:** set the `Button` component's *Transition* to **Sprite Swap**, with Highlighted = hover, Pressed = pressed, Selected = focused and Disabled = disabled.
- **SVG:** use `com.unity.vectorgraphics`, or use the PNG sets.

### Web (HTML/CSS, Phaser, PixiJS)

- **CSS:** `border-image: url(panel_standard_9slice.png) 26 fill / 26px stretch;`. Load the tokens with `@import "pastelpop_tokens.css";`.
- **Phaser 3/4:** `this.add.nineslice(x, y, 'panel', null, w, h, 26, 26, 26, 26)`. Icons are plain images.
- **PixiJS:** `new NineSliceSprite({ texture, leftWidth: 26, topHeight: 26, rightWidth: 26, bottomHeight: 26 })`.
- SVG files work directly in `<img>` tags and as CSS backgrounds.

### Other engines

Unreal (UMG *Box* draw mode with Margin as a fraction of size), GameMaker (sprite nine-slice editor), Construct (9-patch object) and Defold (slice9 on box nodes) all take the same pixel margins.
