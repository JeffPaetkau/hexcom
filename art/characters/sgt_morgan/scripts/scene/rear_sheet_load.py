import bpy


def load(path, name):
    """Append one collection of another .blend into the open scene."""
    with bpy.data.libraries.load(path, link=False) as (s, d): d.collections = [c for c in s.collections if c == name]
    if d.collections: bpy.context.scene.collection.children.link(d.collections[0]); return d.collections[0]
