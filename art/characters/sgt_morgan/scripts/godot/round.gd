# Him from eight sides, one PNG a side: whole, his feet, or any spot. Live level unless --film.
#   "$GODOT" --path <game> --resolution 1600x900 -s <this file> -- --view hero --at 4 --still --to <folder>/<prefix> [--spots feet,whole,...] [--turns 0,45,...] [--head degrees]
# A spot is name:x,y,z,distance,height of the eye above it,field of view (Godot's axes: he faces +Z, his left is +X); feet, whole, back, hands are known.
extends SceneTree
const KNOWN = {"feet": [0.0, .10, .05, 2.6, 1.0, 26.0], "low": [0.0, .10, .05, 2.6, .35, 26.0], "whole": [0.0, .95, 0.0, 4.6, .45, 26.0],
	"hips": [0.0, .95, 0.0, 2.2, .15, 26.0], "chest": [0.0, 1.3, 0.0, 2.2, .15, 26.0], "knees": [.0, .52, .1, 1.7, .25, 22.0], "thumb": [.13, .93, .30, .75, .30, 24.0], "grip": [-.06, 1.12, .22, .75, .25, 26.0], "pad": [.19, .50, .15, 1.1, .12, 16.0], "shoulder": [.27, 1.33, 0.0, 1.5, .12, 18.0], "neck": [0.02, 1.58, 0.02, 1.15, .02, 22.0], "seat": [0.0, .93, -.1, 1.7, .10, 20.0], "hands": [.08, 1.05, .25, 1.5, .25, 20.0]}
var node; var n := 0; var to := ""; var jobs := []; var cam: Camera3D
func opt(k: String, d: String) -> String:
	var a = OS.get_cmdline_user_args(); var i = a.find(k); return a[i + 1] if i >= 0 else d
func _initialize():
	to = opt("--to", "")
	for s in opt("--spots", "feet").split(","):
		for t in opt("--turns", "0,45,90,135,180,225,270,315").split(","): jobs.append([s, float(t)])
	node = load("res://scenes/Hangar.tscn").instantiate(); root.add_child(node)
func _process(_d):
	n += 1
	if n == 3: root.mode = Window.MODE_WINDOWED; root.size = Vector2i(1600, 900)
	if n == 30:
		node.set_process(false); cam = Camera3D.new(); cam.near = .05; root.add_child(cam); cam.make_current(); extra()
	if n <= 30: return false
	var k = (n - 31) / 12; var f = (n - 31) % 12
	if k >= jobs.size(): OS.kill(OS.get_process_id()); return true
	var s = KNOWN[jobs[k][0]]; var a = deg_to_rad(jobs[k][1])
	if f == 0:
		cam.fov = s[5]; var c = Vector3(s[0], s[1], s[2]); var flat = sqrt(max(.01, s[3] * s[3] - s[4] * s[4]))
		cam.look_at_from_position(c + Vector3(sin(a) * flat, s[4], cos(a) * flat), c)
	if f == 11: root.get_texture().get_image().save_png("%s_%s_%03d.png" % [to, jobs[k][0], int(jobs[k][1])])
	return false
func extra():
	if opt("--head", "") == "": return
	var turn = Turn.new(); turn.want = deg_to_rad(float(opt("--head", "0"))); node.find_children("*", "Skeleton3D", true, false)[0].add_child(turn)

# --head 40: his head that many degrees to his left on his chest (negative: right), the neck sharing it as in the game
class Turn extends SkeletonModifier3D:
	var want := 0.0; const SHARE = {"neck01": .12, "neck02": .17, "neck03": .21, "head": .50}
	func ahead(s: Skeleton3D, bone: String) -> float:
		var i = s.find_bone(bone); var f = (s.get_bone_global_pose(i).basis * s.get_bone_global_rest(i).basis.inverse()) * Vector3.BACK; return atan2(f.x, f.z)
	func _process_modification() -> void:
		var s = get_skeleton(); var more = wrapf(want - (ahead(s, "head") - ahead(s, "spine01")), -PI, PI)
		for b in SHARE:
			var i = s.find_bone(b); var p = s.get_bone_global_pose(i); s.set_bone_global_pose(i, Transform3D(Basis(Vector3.UP, more * SHARE[b]) * p.basis, p.origin))
