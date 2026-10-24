# Farrowgate art guide

Every sprite in the game is drawn by Python code in `Tools/artgen` onto a fixed pixel
grid. One art pixel is one world unit; a ground tile is 16 x 16. The game shows the
world at 480 x 270 and scales it up by whole numbers, so every pixel you place is seen.

The look: top-down, three-quarter view, hand-placed pixel art in the spirit of a
handheld-era farming RPG, but drained and uneasy beyond the gate. Chunky readable
shapes, a dark outline in the darkest shade of the neighbouring material, light from
the upper left, a small palette of hue-shifted ramps. No gradients, no anti-aliasing,
no noise for its own sake, no dithering except for deliberate texture.

## Tools (`Tools/artgen/core.py`)

`Buf(w, h)` is a pixel buffer that stores a *ramp* and a *shade* per pixel, not a
colour. A ramp is one material (LEATHER, STEEL, BONE ...) in six shades: 0 is the
outline shade, 3 the base, 5 the highlight. Colour comes from a palette at the end,
so one drawing can be recoloured by overriding ramps.

    b = Buf(64, 64)
    b.px(x, y, STEEL, 3)                    one pixel
    b.rect(x0, y0, x1, y1, RUST, 3)         filled, inclusive
    b.ellipse(cx, cy, rx, ry, BONE, 3)
    b.line(x0, y0, x1, y1, DARK, 2, width=1)
    b.stamp(x, y, rows, legend)             ASCII art: legend maps a char to (ramp, shade) or None to erase
    b.shade_dir()                           automatic light from the upper left (edges only)
    b.outline()                             1 px selective outline around everything drawn so far
    b.blit(other, dx=.., dy=..)             draw another buffer on top
    b.flipped(), b.shifted(dx, dy), b.copy()
    b.image(pal)                            to an RGBA image (PIL)

Ramps: `INK SKIN HAIR IRIS TOP PANTS SHOES ACCENT LINEN LEATHER DARK STEEL BRASS STRAW
RED GREEN BLUE KHAKI DENIM OLIVE BURLAP RUST BONE PORTAL EMBER VOID EYEWHITE LIP WOOD
STONE GRASS DIRT`. To give a creature its own colours, override ramps:

    PAL = build_palette({SKIN: '#9cae93', TOP: '#8a7a5c', RUST: '#5a3026'})
    pack.enemy('thing', frame_fn, ANIMS, 48, 48, (20, 45), pal=PAL)

Any ramp can be repurposed (SKIN for a creature's hide, TOP for its cloth, GRASS for
moss). `PORTAL` is the Rootbed's teal (#4fc7b4): use it for the one or two things on a
creature that are *wrong* (an eye, a seam, shards of rootglass). `EMBER` is fire.

Helpers you can import: `from enemies import limb, ghost` (`limb(buf, pts, width, ramp)`
draws a shaded limb along a polyline; `ghost(img, dx, dy, alpha)` adds the faint
misaligned afterimage every Rootbed creature has: use `ghost(img, -2, -1, 0.28)` on
enemies, not on machines), `from boss import box, weather, rivets, wheel` (weathered
metal plates), `from props import blob, shadow` (lumpy organic shapes, soft shadows),
`from packlib import glow` (a halo behind a light source; sparingly).

Read `Tools/artgen/enemies.py` (three complete animated creatures) and
`Tools/artgen/boss.py` (a large machine with three views) before drawing. They are the
standard to meet, and the fastest way to learn the idiom: build each frame from parts
(far limbs darker, then body, then head, then near limbs), `outline()` each part
before blitting it so parts stay separated by ink lines, and drive every part from a
few pose numbers that change per animation frame.

## Rules that make it read

* **Silhouette first.** Fill the creature in one flat colour in your head: can you
  tell what it is and what it is doing? Every boss and enemy must have a silhouette
  no other one has. Size, posture and one exaggerated feature do most of the work.
* **Scale.** The player is about 14 px wide and 30 px tall inside a 32 x 48 frame.
  A husk is the same height. Small enemies 12 to 20 px, big ones 30 to 44 px, bosses
  from 40 px (a human-sized duellist) to 110 px (a machine). Do not draw bosses tiny.
* **Ground point.** `origin` is the pixel under the middle of the feet (or the middle
  of the base). It must be the same in every frame, or the sprite slides.
  Leave 3 to 4 px under the feet for the outline and a little shadow.
* **Three to four shades per material**, plus the outline. Highlights are small.
* **Animation is pose change, not pixel noise.** Idle: 2 to 4 frames of breathing.
  Walk: 4 to 6. Attack wind-up frames must look different from idle at a glance,
  because the player reads them as warnings. Hit: 1 frame recoiling. Death: 3 to 5.
* **Face right.** The game mirrors sprites to face left.
* Keep frames tight: a frame much bigger than the creature wastes texture.
* Glow, smoke and light are drawn by the game (lights, sparks, zones). Do not paint
  big soft glows into sprites; a 1 to 2 px bright core is enough.

## Packs

New art lives in a pack: `Tools/artgen/packs/<name>.py` with `def build(pack):`.
See `Tools/artgen/packlib.py` for the calls. Build and merge with

    cd Tools/artgen && python3 packs.py <name>

which writes the sheets into the game's art folder and previews into
`Tools/artgen/build/packs/<name>/preview.*.png`. **Look at the previews** (open the
PNG) after every change and fix what looks wrong: stray pixels, a broken outline, a
frame that jumps, a limb that detaches, mud-coloured shading, an unreadable pose.
Expect to iterate several times. Then look at it in the game (a screenshot), because
a sprite that is fine on a flat background can vanish against the ground.

    pack.ground = 'windbreak'    # preview background: windbreak, orchard, yards, hollow, threshold, rootbed, arena, dark

Animated sheets: `pack.enemy(name, frame_fn, anims, fw, fh, origin, pal=None)` and
`pack.boss(...)`, with `anims = [(name, frames, fps, loops)]` and
`frame_fn(anim, i) -> Buf or RGBA image`. Single pieces: `pack.prop(name, frames,
origin, pal=None)` (scenery, arena furniture, effects, minions drawn as props; a list
of frames makes it animated), `pack.tile(name, buf)` (16 x 16 ground),
`pack.icon(name, buf)` (16 x 16 item icon).

Names must be unique across the game: prefix props and enemies with the pack's name
(`tallyman_post`, not `post`).
