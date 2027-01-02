# blender -b --factory-startup -P this -- in.fbx out.json : every joint's head and axes, metres, at each picture
import bpy, sys, json
a, out = sys.argv[sys.argv.index('--') + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=a, automatic_bone_orientation=False, ignore_leaf_bones=False)
arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
act = arm.animation_data.action; f0, f1 = act.frame_range
sc = bpy.context.scene
B = [b.name for b in arm.data.bones]
T = []
for f in range(int(f0), int(f1) + 1):
    sc.frame_set(f)
    T.append([[round(v, 5) for c in (arm.matrix_world @ arm.pose.bones[n].matrix).to_3x3().normalized().col for v in c] + [round(v, 5) for v in (arm.matrix_world @ arm.pose.bones[n].matrix).translation] for n in B])
rest = [[round(v, 5) for c in (arm.matrix_world @ arm.data.bones[n].matrix_local).to_3x3().normalized().col for v in c] + [round(v, 5) for v in (arm.matrix_world @ arm.data.bones[n].matrix_local).translation] for n in B]
json.dump(dict(fps=sc.render.fps / sc.render.fps_base, frames=[f0, f1], bones=B, rest=rest, parents=[b.parent.name if b.parent else None for b in arm.data.bones], t=T), open(out, 'w'))
print('DUMP', a.split('/')[-1], sc.render.fps, f0, f1, len(B), 'scale', tuple(arm.scale))
