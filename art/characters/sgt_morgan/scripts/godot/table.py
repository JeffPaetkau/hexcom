"""What the Godot export makes of each part: triangles, texture size, which objects are baked detail only. Read by part.py, figure.py, materials.py."""
import os
PROJECT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.environ.get("SGT_GODOT_OUT") or os.path.join(PROJECT, "cache", "godot", "parts")

# tris      triangle budget of the game mesh        size     texture side, pixels
# hosts     {text in the object's name: the object it is baked onto}; such objects get no game mesh of their own
# shares    {text in the object's name: share of the budget}: decimated class by class, each class as one mesh
# sharp     edges steeper than this (degrees) stay hard; 0 = smooth all over, the normal map carries the rest
# whole     {text in the object's name}: not decimated (thin metal rails)
# extrude / reach   how far out rays start, and how far they look, metres      ao   occlusion distance
# near      parts whose game meshes shade this one      flat   no levels: the objects belong to one surface
# under     colour under worn transparent paint         drop   objects never exported
# cull      False: unseen triangles stay (in the shirt only 34, deep in the folds of the scarf)
PARTS = {
    "trousers": dict(tris=52000, size=4096, flat=True, sharp=0, extrude=.004, reach=.014, near=("armour", "belt", "boots", "carrier"),
                     hosts={".Stitches": "Trousers.Shell", ".Studs": "Trousers.Shell", ".Seams": "Trousers.Shell"}, shares={"Shell": 5.0, "Pocket": 1.0, "Tab": .3}),
    "shirt": dict(tris=44000, size=4096, sharp=0, cull=False, extrude=.003, reach=.012, near=("armour", "carrier", "belt"), shares={"Shell": 3.0, "Gaiter": 1.2, "Waist": .35}),
    "boots": dict(tris=56000, size=4096, flat=True, sharp=60, extrude=.002, reach=.008, near=("trousers",), drop=("Sock.",),
                  hosts={".Stitches": "Boot.{s}.Upper", ".Tacks": "Boot.{s}.Upper"},
                  shares={"Upper": 1.4, "Sole": .6, "Lugs": .45, "Laces": .7, "Eyelets": .35, "Stays": .6, "": 1.0}),
    "gloves": dict(tris=48300, size=2048, flat=True, sharp=0, extrude=.0015, reach=.006, near=("armour", "shirt")),
    "carrier": dict(tris=125000, size=4096, sharp=55, extrude=.0025, reach=.008, near=("shirt", "belt"), whole=("Ladder",), hosts={"Carrier.Front.Patch": "Carrier.Front.Panel"}),
    "armour": dict(tris=90000, size=4096, sharp=50, extrude=.0025, reach=.008, near=("shirt", "trousers"), hosts={"Pauldron.L.Tier1.Mark": "Pauldron.L.Tier1.Panel"}),
    "belt": dict(tris=80000, size=4096, sharp=55, extrude=.0025, reach=.008, near=("trousers", "carrier")),
    "carbine": dict(tris=52000, size=2048, sharp=40, extrude=.0015, reach=.005, keep_below=700, under=(.022, .022, .024), shares={"Magazine": .35, "": 1.0},
                    hosts={"Mark.Lower": "Carbine.Lower", "Mark.Magwell": "Carbine.Lower", "Mark.Rail": "Carbine.Handguard"}),
}

# Skinning (figure.py, reskin): `move` gives one bone's share to another ({s}: the same side); loose pieces smaller than `rigid` metres are hard
# in life and move as one, on their `bones` strongest bones (1).
SKIN = {
    "shirt": dict(move={"head": "neck01"}, folds=True),              # the scarf's rolled edge turns with the neck, as shirt_scarf.py weights it
    "carrier": dict(move={"head": "spine01", "neck*": "spine01", "upperarm*": "clavicle.{s}", "shoulder01*": "clavicle.{s}", "breast*": "spine01", "pelvis*": "spine04", "spine05": "spine04"}, rigid=.16),
    "armour": dict(rigid=.30),
    "belt": dict(move={"lowerleg*": "upperleg02.{s}", "spine02": "spine04", "spine03": "spine04"}, rigid=.20),
}
