# Once round him and up to his face as a player would, full-screen as the game opens: every frame that stutters, and where.
#   "$GODOT" --path <game> -s <this file>
extends SceneTree
var node; var cam; var t := -1.0; var last := 0; var slow := []; var all := []; var n := 0; var grab := [1.0, 5.0, 9.0, 13.0, 17.0, 19.5]; var g := 0
func _initialize():
	node = load("res://scenes/Hangar.tscn").instantiate(); root.add_child(node); last = Time.get_ticks_usec()
func _process(d):
	n += 1; var now = Time.get_ticks_usec(); var ms = (now - last) / 1000.0; last = now
	if t < 0:
		if n > 5 and not root.find_child("Cover", true, false):
			cam = Camera3D.new(); cam.near = .05; cam.fov = 40; root.add_child(cam); cam.make_current(); t = 0
		return false
	t += d; all.append(ms)
	if ms > 42: slow.append("%.1f s: %.0f ms" % [t, ms])
	var a = TAU * minf(t, 14.0) / 14.0; var z = clampf((t - 14.0) / 5.0, 0, 1); var r = lerpf(3.4, .62, z)
	cam.look_at_from_position(Vector3(sin(a) * r, lerpf(1.5, 1.72, z), cos(a) * r), Vector3(0, lerpf(1.0, 1.7, z), 0))
	if g < grab.size() and t >= grab[g] and OS.get_cmdline_user_args().has("--pictures"):
		root.get_texture().get_image().save_png("E:/hexcom/art/characters/sgt_morgan/renders/godot/orb_%d.png" % g); g += 1; last = Time.get_ticks_usec()
	if t < 20.0: return false
	all.sort(); var s = 0.0
	for x in all: s += x
	print("[orbit] ", DisplayServer.window_get_size(), " cap ", Engine.max_fps, "  average %.1f ms, worst %.0f ms, over 42 ms: " % [s / all.size(), all[-1]], slow); OS.kill(OS.get_process_id()); return true
