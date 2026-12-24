# Honest frame times of the hangar at 1920x1080, then again with one thing off at a time. Nothing else may use the card.
#   "$GODOT" --path <game> -s <this file> -- --view hero|close [--costs] [--full] [--film]      (--full: as the game opens, full-screen on screen 0)
extends SceneTree
var node; var env; var costs := false; var view := ""
var tests := []; var k := -1; var t := 0.0; var dt := []; var gpu := 0.0; var cpu := 0.0; var warm := 0.0; var base := 0.0
var L := {}; var head := []; var body := []; var saved := []

func _initialize():
	var a = OS.get_cmdline_user_args(); costs = a.has("--costs"); view = a[a.find("--view") + 1] if a.has("--view") else "plain"
	node = load("res://scenes/Hangar.tscn").instantiate(); root.add_child(node)

func hide(list): return func(b): for m in list: m.visible = b

func shadows(names): return func(b): for l in names: L[l].shadow_enabled = b

func setup():
	if OS.get_cmdline_user_args().has("--full"):
		root.current_screen = 0; root.mode = Window.MODE_FULLSCREEN
	else: windowed()
	msaa = root.msaa_3d; scale = root.scaling_3d_scale; mode = root.scaling_3d_mode
	DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED); Engine.max_fps = 0
	measure()

var msaa; var scale; var mode

func windowed():
	root.mode = Window.MODE_WINDOWED; root.borderless = true; root.content_scale_mode = Window.CONTENT_SCALE_MODE_DISABLED; root.size = Vector2i(1920, 1080); root.position = DisplayServer.screen_get_position(root.current_screen)

func measure():
	RenderingServer.viewport_set_measure_render_time(root.get_viewport_rid(), true)
	env = node.find_child("HangarAir", true, false).environment
	for l in node.find_children("*", "Light3D", true, false): L[String(l.name)] = l
	for m in node.find_children("*", "MeshInstance3D", true, false):
		var p = String(m.get_path())
		if "Socket_" in p or "Rifle" in p: body.append(m)
		elif "Skeleton3D" in p:
			if "BoneAttachment" in p or "Head" in p or "Hair" in p or "head" in p.get_file().to_lower() or "Attachment" in p: head.append(m)
			else: body.append(m)
	print("[bench] window ", DisplayServer.window_get_size(), " screens ", range(DisplayServer.get_screen_count()).map(func(i): return [DisplayServer.screen_get_size(i), DisplayServer.screen_get_scale(i), DisplayServer.screen_get_refresh_rate(i)]), " viewport ", root.get_texture().get_size(), " msaa ", root.msaa_3d, " scale ", root.scaling_3d_scale)
	print("[bench] head: ", head.map(func(m): return String(m.name)), " body: ", body.map(func(m): return String(m.name)))
	var on = L.keys().filter(func(n): return L[n].shadow_enabled); var his = on.filter(func(n): return n in ["Key", "KeyHigh", "KeyLow", "Cool", "CheekCool", "RimCool", "SleeveWarm"])
	var area = L.keys().filter(func(n): return L[n] is AreaLight3D); var mirrors = area.filter(func(n): return n.begins_with("Sheen") or n.begins_with("Streak"))
	print("[bench] lamps ", L.size(), ", area ", area, ", with shadow ", on)
	tests = [["everything", func(_b): pass, 20.0]]
	if costs:
		tests += [["no head and hair", hide(head), 5.0], ["no body", hide(body), 5.0], ["no reflections (SSR)", func(b): env.ssr_enabled = b, 5.0], ["no SSAO", func(b): env.ssao_enabled = b, 5.0], ["no SSIL", func(b): env.ssil_enabled = b, 5.0],
			["no glow", func(b): env.glow_enabled = b, 5.0], ["no lens blur", func(b): if root.get_camera_3d().attributes: root.get_camera_3d().attributes.dof_blur_far_enabled = b, 5.0],
			["MSAA 2x", func(b): root.msaa_3d = msaa if b else Viewport.MSAA_2X, 5.0], ["MSAA off", func(b): root.msaa_3d = msaa if b else Viewport.MSAA_DISABLED, 5.0],
			["no SMAA", func(b): root.screen_space_aa = Viewport.SCREEN_SPACE_AA_SMAA if b else Viewport.SCREEN_SPACE_AA_DISABLED, 5.0], ["no shadows on him", shadows(his), 5.0], ["no shadows on the set", shadows(on.filter(func(n): return not his.has(n))), 5.0],
			["no floor streak lamps", func(b): for n in mirrors: L[n].visible = b, 5.0], ["no area lamps", func(b): for n in area: L[n].visible = b, 5.0], ["no set spots", func(b): for n in L: if L[n] is SpotLight3D and (L[n].light_cull_mask & 1): L[n].visible = b, 5.0],
			["3D at 77 % (FSR)", func(b): root.scaling_3d_mode = mode if b else Viewport.SCALING_3D_MODE_FSR; root.scaling_3d_scale = scale if b else scale * .77, 5.0], ["everything again", func(_b): pass, 5.0]]

func _process(d):
	t += d
	if k < 0:
		if t < 3.0: return false
		if tests.is_empty(): setup(); t = 3.0; warm = 0; return false
		warm += d
		if warm < 8.0: return false
		k = 0; begin()
		return false
	if t < 1.2: return false
	dt.append(d); gpu += RenderingServer.viewport_get_measured_render_time_gpu(root.get_viewport_rid()); cpu += RenderingServer.viewport_get_measured_render_time_cpu(root.get_viewport_rid())
	if t < 1.2 + tests[k][2]: return false
	var n = dt.size(); var s = 0.0
	for x in dt: s += x
	dt.sort(); var low = 0.0; var m = maxi(1, n / 100)
	for i in m: low += dt[n - 1 - i]
	var ms = s / n * 1000
	if k == 0: base = ms
	print("[bench] %-6s %-24s %6.2f ms (%5.1f fps)  1%% low %6.2f ms   gpu %6.2f  render cpu %5.2f   saves %+.2f   draws %d  tris %.2f M  vram %d MB" % [view, tests[k][0], ms, 1000 / ms, low / m * 1000, gpu / n, cpu / n, base - ms,
		RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_TOTAL_DRAW_CALLS_IN_FRAME), RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_TOTAL_PRIMITIVES_IN_FRAME) / 1e6, RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_VIDEO_MEM_USED) / 1048576])
	tests[k][1].call(true); k += 1
	if k >= tests.size():
		print("[bench] drawn at ", root.size, " ", root.get_texture().get_size()); OS.kill(OS.get_process_id()); return true
	begin()
	return false

func begin():
	t = 0.0; dt = []; gpu = 0.0; cpu = 0.0; tests[k][1].call(false)
