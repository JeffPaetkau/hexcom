# The tactical soldiers

Builds the light, game-ready soldiers of `game/assets/soldiers/` from Sgt. Morgan's export and from procedural gear.
The game's side (posing, walking, actions, drawing) is `game/scripts/soldiers/`; look at everything in
`game/scenes/SoldierDemo.tscn` (its options are at the top of `SoldierDemo.cs`).

    bash build.sh [from] [size]      from: hi | shell | gear | low | bake (default) | meshes | game      size: 2048

| Step | Script | What it does |
| --- | --- | --- |
| hi | `export_hi.py` (Blender) | Morgan's parts out of his .glb, in the game's axes |
| shell | `shell.py` | one closed skin round his clothes (voxels), with bone weights |
| gear | `mesh_gear.py` with `gear.py`, `weapons.py`, `sdf.py` | each helmet, plate, pack, cape and weapon meshed from its distance function; name a faction or a piece to do only that |
| low | `lowpoly.py` (Blender) | fewer triangles and one UV sheet a faction; stops if a piece loses its shape |
| bake | `bake.py` | colour, normal, roughness and masks from the nearest point of the dense surface |
| game | `textures.py`, `make_soldiers.gd` | .png and .res files with levels of detail |

- **Axes**: the game's. x to his right, y up, -z ahead, soles at 0. From Morgan's Blender: (x, y, z) -> (-x, z + 0.0362, y).
- **Who wears what**: `WEARS` at the end of `gear.py`. A role's height is `Build(role)` in `Soldier.cs`.
- **The skeleton** is written twice and must agree: `rig.py` here, `Rig.cs` in the game.
- **Colours**: `DYE` in `bake.py` for cloth, the constants at the top of `gear.py` for plates. The accent and the lights
  are masks (`orm.a`, `base.a`), coloured in the game by `SoldierLook.cs` and `SoldierBody.cs` with no new bake.
- **Decimating flat faces**: Blender's decimator puts vertices anywhere on a perfectly flat face, because every collapse
  there costs nothing; boxes came out torn. `lowpoly.py` shakes the vertices by 0.02 mm first, which cures it.
- Intermediates are in `art/characters/sgt_morgan/cache/tactical/` (not committed).
- **A new look for one of theirs**: his pieces in `WEARS["enemy"]`, his colour in `SoldierLook.AccentOrDefault`, his picture in `Portraits.Sitting`.
  The off-duty troopers are bareheaded: their skin and undershirt are painted on the shared body by `roused()` in `bake.py`, where the
  others wear plates over it, and `wash` in the shader makes their black cloth paler. `SoldierLook.Variant` picks one of three heads.
