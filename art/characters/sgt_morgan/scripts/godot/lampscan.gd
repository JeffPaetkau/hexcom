# What each lamp gives the picture and what it costs: switched off alone, from the hero camera and from behind the bench.
#   "$GODOT" --path <game> --resolution 1600x900 -s <this file> -- --view hero --at 4
extends SceneTree
var node; var n := 0; var env; var names := []; var L := {}; var ref: Image; var acc := []; var rows := []
const W := 8

func gpu() -> float:
	return RenderingServer.viewport_get_measured_render_time_gpu(root.get_viewport_rid())

func _initialize():
	node = load("res://scenes/Hangar.tscn").instantiate(); root.add_child(node)

func _process(_d):
	n += 1
	if n == 40:
		root.mode = Window.MODE_WINDOWED; root.size = Vector2i(1600, 900); DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED); node.set_process(false)
		RenderingServer.viewport_set_measure_render_time(root.get_viewport_rid(), true)
		for l in node.find_children("*", "Light3D", true, false): L[String(l.name)] = l; names.append(String(l.name))
		names.push_front("")
	if n <= 40: return false
	var k = (n - 41) / W; var f = (n - 41) % W
	if k >= names.size():
		rows.sort_custom(func(a, b): return a[1] > b[1])
		for r in rows: print("[lamp] %-12s picture %.4f  worst %.2f   gpu %+.2f ms   %s mask %d range %s shadow %s" % r)
		OS.kill(OS.get_process_id()); return true
	if f == 0:
		acc = []
		if names[k] != "": L[names[k]].visible = false
	if f > 3: acc.append(gpu())
	if f == W - 1:
		acc.sort(); var ms = acc[acc.size() / 4]
		var i: Image = root.get_texture().get_image(); i.resize(320, 180, Image.INTERPOLATE_BILINEAR); i.convert(Image.FORMAT_RGBF)
		if names[k] == "":
			print("[lamp] everything on: %.2f ms" % ms); ref = i if ref == null else ref
			if rows.is_empty(): rows = []; base = ms
		else:
			var a = ref.get_data().to_float32_array(); var b = i.get_data().to_float32_array(); var s := 0.0; var m := 0.0
			for j in a.size(): var d = absf(a[j] - b[j]); s += d; m = maxf(m, d)
			var l = L[names[k]]
			rows.append([names[k], s / a.size(), m, ms - base, "area" if l is AreaLight3D else "spot", l.light_cull_mask, l.area_range if l is AreaLight3D else l.spot_range, l.shadow_enabled])
			l.visible = true
	return false
var base := 0.0
