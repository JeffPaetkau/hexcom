# The rifle and his bones over time, for muzzle.py: how near the muzzle comes to the pouch on his left thigh.
#   "$GODOT" --headless --fixed-fps 10 --path <game> -s <this file> -- --view hero --to <out.json> [--seconds 120]
extends SceneTree
var node; var n := 0; var out := {"t": [], "rifle": [], "bones": [], "poses": []}; var sk: Skeleton3D; var rifle: Node3D; var to := ""; var secs := 120.0
func flat(t: Transform3D) -> Array:
	return [t.basis.x.x, t.basis.y.x, t.basis.z.x, t.origin.x, t.basis.x.y, t.basis.y.y, t.basis.z.y, t.origin.y, t.basis.x.z, t.basis.y.z, t.basis.z.z, t.origin.z]
func _initialize():
	var a = OS.get_cmdline_user_args(); to = a[a.find("--to") + 1]
	if a.find("--seconds") >= 0: secs = float(a[a.find("--seconds") + 1])
	node = load("res://scenes/Hangar.tscn").instantiate(); root.add_child(node)
func dump():
	out.t.append(n / 10.0); out.rifle.append(flat(rifle.global_transform)); var p := []
	for i in range(sk.get_bone_count()): p.append(flat(sk.global_transform * sk.get_bone_global_pose(i)))
	out.poses.append(p)
func _process(_d):
	n += 1
	if n == 2:
		sk = node.find_children("*", "Skeleton3D", true, false)[0]; rifle = node.find_children("Rifle_Mesh", "MeshInstance3D", true, false)[0]
		for i in range(sk.get_bone_count()): out.bones.append(sk.get_bone_name(i))
		sk.skeleton_updated.connect(dump)
	if n > secs * 10:
		var f = FileAccess.open(to, FileAccess.WRITE); f.store_string(JSON.stringify(out)); f.close(); print("[muzzle] frames ", out.t.size()); OS.kill(OS.get_process_id())
	return false
