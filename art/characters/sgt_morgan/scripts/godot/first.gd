# The first minute as the player gets it: the plain scene, the project's own window, vsync on. Lists every hitch.
#   "$GODOT" --path <game> -s <this file>
extends SceneTree
var last := 0; var start := 0; var slow := []; var all := []; var tail := []; var n := 0; var shown := 0.0
func _initialize():
	start = Time.get_ticks_usec()
	root.add_child(load("res://scenes/Hangar.tscn").instantiate()); print("[first] scene ready after %.2f s" % ((Time.get_ticks_usec() - start) / 1e6)); last = Time.get_ticks_usec()
func _process(_d):
	n += 1
	if n == 1: print("[first] first frame after %.2f s" % ((Time.get_ticks_usec() - start) / 1e6))
	if n > 2 and shown == 0.0 and not root.find_child("Cover", true, false): shown = (Time.get_ticks_usec() - start) / 1e6; print("[first] cover gone at %.2f s" % shown)
	var now = Time.get_ticks_usec(); var ms = (now - last) / 1000.0; last = now; var t = (now - start) / 1e6
	if n > 1: all.append(ms); tail.append(ms)
	if ms > 34.0 and n > 1: slow.append("%.1f s: %.0f ms" % [t, ms])
	if t < 62.0: return false
	all.sort(); var s = 0.0
	for x in all: s += x
	var low = all.slice(all.size() - maxi(1, all.size() / 100)); var l = 0.0
	for x in low: l += x
	print("[first] window ", DisplayServer.window_get_size(), " mode ", root.mode, " vsync ", DisplayServer.window_get_vsync_mode(), " 3D scale ", root.scaling_3d_scale, "  average %.2f ms (%.1f fps)  1%% low %.1f ms  worst %.0f ms" % [s / all.size(), 1000 * all.size() / s, l / low.size(), all[-1]])
	var steps = {}
	for i in range(120, tail.size()): var c = int(round(tail[i] / 16.667)); steps[c] = steps.get(c, 0) + 1
	var changes = 0
	for i in range(121, tail.size()): if int(round(tail[i] / 16.667)) != int(round(tail[i - 1] / 16.667)): changes += 1
	print("[first] frames by screen refreshes they lasted: ", steps, "  changes of length from one frame to the next: ", changes, " of ", tail.size() - 120)
	print("[first] frames over 34 ms: ", slow.size(), "  ", slow.slice(0, 40)); OS.kill(OS.get_process_id()); return true
