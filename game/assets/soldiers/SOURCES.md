# Soldiers

Made in this repository by the scripts in `art/characters/tactical/` (see README.md there). Nothing was downloaded for them but what is named here;
all of it is CC0 and lies in `art/characters/sgt_morgan/assets/` (its `manifest.json` and `scripts/setup/` say where it came from).

| What | From |
|---|---|
| Trousers, boots, gloves, neckcloth, plate carrier, belt, knee pads | reduced from Sgt. Alex Morgan's own (`art/characters/sgt_morgan`); **no part of his head or face** |
| Field jacket, combat shirt, T-shirt | cut in `cut.py`, hung by Blender's cloth simulation |
| Heads and bare arms | MakeHuman's base mesh, shapes, eyebrows and skins (CC0, makehumancommunity.org, by way of MPFB 2.0.17 and its asset packs): skins by the MakeHuman team, *Jartur69*, *mindfront* and *OnlyTheGhosts* |
| Service rifle | M4A1 by *Nisu* (CC0, opengameart.org); painted anew |
| Helmets, caps, beret, goggles, webbing, packs, radio, the specialists' weapons, both camouflage prints | procedural |

`morgan/`: Sgt. Alex Morgan made light for the raid by `art/characters/tactical/morgan.sh`; in git since 27 December 2026, when Jeff said yes. The full model
(`game/characters/morgan/`, 428 MB) stays out. His head's shape was fitted with **ICT-FaceKit** (USC Institute for Creative Technologies, MIT licence,
github.com/ICT-VGL/ICT-FaceKit), which must be named in the game's credits; his skin comes from pictures made with ChatGPT for this project; body, clothes and kit
as above; his carbine was modelled here.

`motion/motion.json`: recorded human movement from the CMU Motion Capture Database and 100STYLE (CC BY 4.0), cut and scaled by
`art/characters/motion/extract.py`. Terms and credit lines, which must go into the game's credits: `art/characters/motion/SOURCES.md`.

`hand.json`: how fingers close round each of the eight rifles, fitted to the surfaces the game draws (`SoldierDemo --surfaces`) by `art/characters/hands/fit_hands.py`; and where on the glove each finger bone
pulls, from Sgt. Morgan's own.
