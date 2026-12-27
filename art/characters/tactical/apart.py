"""Imported first by every script that runs in Blender: stops it when Blender uses the user's own settings folder, out of which it would throw what their add-ons need."""
import os

if not os.environ.get("BLENDER_USER_RESOURCES"): print("Start this with blend.sh, not with blender: it would damage the user's add-ons.", flush=True); os._exit(3)
