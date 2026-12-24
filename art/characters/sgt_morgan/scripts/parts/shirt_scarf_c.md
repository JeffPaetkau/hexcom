# Round 4 trial, 2026-12-24: the scarf open at the front, the near side of the neck (copies only)

On top of the round 3 trial head (`head_c.blend`, `scanhead_c/`). Nothing accepted is touched.

| step | what | makes |
|---|---|---|
| 1 | `neck_c.py` in Blender, then with `$SGT_PYIMG -I` | `cache/parts/head_c4.blend`; the stubble on that skin, `cache/round4_c/scanhead/hair.npz` |
| 2 | `shirt_scarf_c.py` in Blender (fits to `head_c4`) | `cache/parts/shirt_c.blend` |
| 3 | `cache/round4_c/tools/head.sh`, `shirt.sh`, then `game.sh` (copies in `round4_c/`) | the engine's head parts, the baked shirt, the private game `cache/round4_c/game` |

Always all three: the scarf is fitted to the neck, the neck's shade to the scarf.

**Measured** (hero view at t = 22, laid on the drawing by twelve points of the face; the drawing's pixels, 1 px is about 2.1 mm):
the neck's outline on his right, y 120 to 144: drawn 771 to 772, round 3 764 to 768, now about 771 to 773. The scarf's front edge, read off a grid, at x 782 / 800 / 810 / 820:
drawn 159.5 / 155.5 / 152 / 147, round 3 153.7 / 153.7 / 152 / 146, now 160 / 157 / 153.5 / 148.

**What was learnt**
- The scan's skin widens again below z 1605 and ends at z 1535 to 1565. In a lower opening the first stood out as a spur and the ring that goes on from the second showed as
  upright streaks. `foot()` holds the breadth and draws the skin 32 mm further down.
- With the scarf counted as full shade in what the skin sees, the skin shader turned the edge red. 40 % of its directions, on the throat side only (`rest_c.py`), shades it without.
- The sewn line 20 mm under the edge read as a shirt's hem: out. A crease 12 mm down and a paler edge make the roll.
- At his left (phi 45) the gap is 23 mm: with less, the jaw came through the roll at 40 degrees left.

**Motion** (600 s recorded): the head turns from about 9 degrees right to 34 left on the chest, and nods 25 at most.

**Left**: a black slit in a fold at his right with the head 40 degrees to his right (thinner in round 3; he does not turn that far). The cause is not known: it is not `part.py`'s cull.
With the head 15 degrees down in the hero turn, 8 of 2464 points of the outer cloth lie up to 4.6 mm inside the chin.
