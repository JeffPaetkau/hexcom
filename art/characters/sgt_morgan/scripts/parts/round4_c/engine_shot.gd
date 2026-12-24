# With --watch it stays up and does the jobs written to cache/scanhead/engine/job.json: {"n": 7, "out":, "views": [..], "parts": true, "keys": {..}, "turn": [yaw, pitch],
# "gaze": [yaw, pitch], "params": {"hair": {"min_px": 1}}, "off": [..], "only": [..]}; it answers in done.json. Shaders are read afresh for every job, meshes when "parts" is true.
# Pictures of the head in the live hangar scene from the cameras of engine_views.json (the same that engine_ref.py renders in Cycles).
#   "$GODOT" --path <game> --windowed --position 60,60 --disable-vsync -s <this file> -- --out <folder> [--views head,eyes] [--key blink=1] [--turn yaw,pitch]
#        [--size WxH for view 1080] [--off Key,Cool] [--only Key] [--sweep 8] [--frames 12]
extends SceneTree

var node: Node
var cam: Camera3D
var out := "."
var J: Dictionary
var queue: Array = []
var wait := -1
var frame := 0
var skel: Skeleton3D
var morgan: Node3D
var settle := 14
var keys := {}
var turn := Vector2.ZERO
var opts := {}


static func env(n: String, d: String) -> String: return OS.get_environment(n) if OS.get_environment(n) != "" else d
# HEAD_ENG, HEAD_SRC: a trial head elsewhere (the .bin files; the shaders with engine_look.json one folder up)
var ENG := env("HEAD_ENG", "E:/hexcom/art/characters/sgt_morgan/cache/scanhead/engine/")
var SHD := env("HEAD_SRC", "E:/hexcom/art/characters/sgt_morgan/scripts/parts/scanhead/godot/")
var watch := false
var last := -1
var meshes := {}
var mats := {}
var shaders := {}
var texs := {}
var job := {}
var HP: GDScript
var rest_pose := {}


func text(p: String) -> String: return FileAccess.get_file_as_string(p)


func tex(f: String, srgb_mips := true) -> Texture2D:
	var t := FileAccess.get_modified_time(ENG + f)
	if texs.has(f) and texs[f][0] == t: return texs[f][1]
	var im: Image
	if f.ends_with(".f32"):
		var b := FileAccess.get_file_as_bytes(ENG + f); var h := int(sqrt(b.size() / 36.0))
		im = Image.create_from_data(h * 3, h, false, Image.FORMAT_RGBF, b); im.convert(Image.FORMAT_RGBH)
	else:
		im = Image.load_from_file(ENG + f)
		im.generate_mipmaps()
		if im.get_width() > 1024: im.compress(Image.COMPRESS_S3TC, Image.COMPRESS_SOURCE_NORMAL if f.contains("normal") else Image.COMPRESS_SOURCE_GENERIC)
	texs[f] = [t, ImageTexture.create_from_image(im)]
	return texs[f][1]


func build_parts(all: bool) -> void:
	HP = GDScript.new(); HP.source_code = text(SHD + "head_parts.gd"); HP.reload()
	var M: Dictionary = JSON.parse_string(text(SHD + "../engine_look.json"))
	for name in M:
		var d: Dictionary = M[name]
		if not shaders.has(d.shader): shaders[d.shader] = Shader.new()
		var code := text(SHD + d.shader)
		if shaders[d.shader].code != code: shaders[d.shader].code = code
		if not mats.has(name): mats[name] = ShaderMaterial.new()
		var m: ShaderMaterial = mats[name]
		m.shader = shaders[d.shader]
		for k in d.get("textures", {}): m.set_shader_parameter(k, tex(d.textures[k]))
		for u in shaders[d.shader].get_shader_uniform_list():
			if not d.get("textures", {}).has(u.name) : m.set_shader_parameter(u.name, null)
		var over: Dictionary = job.get("params", {}).get(name, {})
		for src in [d.get("params", {}), over]:
			for k in src: m.set_shader_parameter(k, Vector3(src[k][0], src[k][1], src[k][2]) if src[k] is Array else src[k])
	if all or meshes.is_empty():
		for k in ["hair", "fuzz", "tear", "eye", "collar"]: meshes[k] = HP.mesh(ENG + k + ".bin")
		HP.attach(morgan, meshes, mats, HP.eye_places(ENG + "eyes.json"))
		for n in morgan.find_children("HeadParts", "", true, false)[0].get_children(): n.layers = 2 | 8
		morgan.find_children("Collar*", "MeshInstance3D", true, false)[0].layers = 2 | 8
	for mi in morgan.find_children("*", "MeshInstance3D", true, false):
		for i in mi.mesh.get_surface_count():
			var n := ""
			if mi.get_parent().name != "HeadParts" and not String(mi.name).begins_with("Collar"):
				var o: Material = mi.mesh.surface_get_material(i)
				var nm: String = "" if o == null else (o.resource_name if o.resource_name != "" else o.resource_path.get_file())
				if nm.contains("Head.Face"): n = "face"
				elif nm.contains("Head.Neck"): n = "neck"
				elif nm.contains("Head.Mouth"): n = "mouth"
				elif nm.contains("Head.Gums"): n = "gums"
				elif nm.contains("Head.Teeth"): n = "teeth"
			if mats.has(n): mi.set_surface_override_material(i, mats[n])
		if mi.get_parent().name == "HeadParts" and String(mi.name).begins_with("Eye_"):
			var g: Array = job.get("gaze", [0, 0]); mi.set_instance_shader_parameter("gaze", Vector2(g[0], g[1]))


func pose_and_lamps() -> void:
	keys = job.get("keys", {})
	RenderingServer.positional_soft_shadow_filter_set_quality(int(job.get("soft", 2)))      # 2 is the project's setting
	for i in rest_pose: skel.set_bone_pose(i, rest_pose[i])
	var t: Array = job.get("turn", [0, 0])
	for m in node.find_children("*", "MeshInstance3D", true, false):              # "hide": ["Shirt"] shows what is under the cloth
		if String(m.name).begins_with("Morgan") : m.visible = not job.get("hide", []).any(func(h): return String(m.name).contains(h))
	turn_head(Vector2(t[0], t[1]))
	set_keys()
	for l in node.find_children("*", "Light3D", true, false):
		var n := String(l.name)
		if n == "Cool": l.shadow_blur = float(job.get("cool_blur", 1.0))
		l.visible = (job.get("only", []).is_empty() or n in job.get("only", [])) and not n in job.get("off", [])
	root.msaa_3d = {0: Viewport.MSAA_DISABLED, 2: Viewport.MSAA_2X, 4: Viewport.MSAA_4X}[int(job.get("msaa", 4))]


func opt(name: String, d := "") -> String:
	var a := OS.get_cmdline_user_args()
	var i := a.find(name)
	return a[i + 1] if i >= 0 and i + 1 < a.size() else d


func _initialize() -> void:
	J = JSON.parse_string(FileAccess.get_file_as_string((get_script() as Script).resource_path.get_base_dir().path_join("engine_views.json")))
	if J == null or J.is_empty():
		push_error("no views"); quit(1); return
	out = opt("--out", "."); DirAccess.make_dir_recursive_absolute(out)
	settle = int(opt("--frames", "14"))
	for v in opt("--views", "head").split(","):
		queue.append(v)
	for kv in opt("--key").split(",", false):
		keys[kv.get_slice("=", 0)] = float(kv.get_slice("=", 1))
	if opt("--turn") != "":
		turn = Vector2(float(opt("--turn").get_slice(",", 0)), float(opt("--turn").get_slice(",", 1)))
	node = load(opt("--scene", "res://scenes/Hangar.tscn")).instantiate()
	root.add_child(node)


func b2g(a) -> Vector3:
	return Vector3(a[0], a[2], -a[1])


func place(v: String) -> void:
	var mt := morgan.global_transform
	if v == "1080":
		root.size = Vector2i(1920, 1080)
		cam.projection = Camera3D.PROJECTION_PERSPECTIVE
		cam.fov = 24.84; cam.position = Vector3(0, .6, 4.5); cam.rotation_degrees = Vector3(3.9, 0, 0)
		cam.attributes = node.get("_heroLens"); return
	root.scaling_3d_scale = 0.5 if v == "4k" else 1.0; root.scaling_3d_mode = Viewport.SCALING_3D_MODE_FSR if v == "4k" else Viewport.SCALING_3D_MODE_BILINEAR
	if v == "4k":                     # a quarter of a 4K picture about his head, drawn at half size and scaled up as the live game does it
		var hh := .05 * tan(deg_to_rad(24.84) / 2.0) / 1080.0; var sh: Array = job.get("shift", [0, 0])
		root.size = Vector2i(1920, 1080); cam.attributes = null; cam.projection = Camera3D.PROJECTION_FRUSTUM
		cam.set_frustum(1080.0 * hh, Vector2((-120.0 + float(sh[0])) * hh, (540.0 + float(sh[1])) * hh), .05, 200.0)
		cam.position = Vector3(0, .6, 4.5); cam.rotation_degrees = Vector3(3.9, 0, 0); return
	if v == "1080f":                  # the same without the lens, moved by job.shift pixels: what the edges do as things move
		var n := .05; var h := 2.0 * n * tan(deg_to_rad(24.84) / 2.0) / 1080.0; var s: Array = job.get("shift", [0, 0])
		root.size = Vector2i(1920, 1080); cam.attributes = null; cam.projection = Camera3D.PROJECTION_FRUSTUM
		cam.set_frustum(1080.0 * h, Vector2(float(s[0]) * h, float(s[1]) * h), n, 200.0)
		cam.position = Vector3(0, .6, 4.5); cam.rotation_degrees = Vector3(3.9, 0, 0); return
	var d: Dictionary = J.views[v]
	root.size = Vector2i(d.size[0], d.size[1])
	cam.attributes = null
	if d.has("hero"):
		var n := .05
		var h := 2.0 * n * tan(deg_to_rad(24.84) / 2.0) / 941.0
		var b: Array = d.hero
		cam.projection = Camera3D.PROJECTION_FRUSTUM
		cam.set_frustum((b[3] - b[1]) * h, Vector2(((b[0] + b[2]) / 2.0 - 836.0) * h, (470.5 - (b[1] + b[3]) / 2.0) * h), n, 200.0)
		cam.position = Vector3(0, .6, 4.5); cam.rotation_degrees = Vector3(3.9, 0, 0)
	else:
		var az := deg_to_rad(d.turn); var el := deg_to_rad(d.el)
		var n := b2g([sin(az) * cos(el), -cos(az) * cos(el), sin(el)])
		var at := b2g(d.get("at", J.eyes_mid))
		cam.projection = Camera3D.PROJECTION_PERSPECTIVE
		# Blender's lens is across the longer side
		var w := float(d.size[0]); var hh := float(d.size[1])
		cam.fov = rad_to_deg(2.0 * atan(36.0 / 85.0 / 2.0 * hh / maxf(w, hh)))
		cam.look_at_from_position(mt * (at + n * float(d.dist)), mt * at, Vector3.UP)


func setup() -> void:
	node.set_process(false)
	skel = node.find_children("*", "Skeleton3D", true, false)[0]
	for m in node.find_children("*", "SkeletonModifier3D", true, false): m.active = false      # the standing motion would pose him over what is asked for here
	morgan = skel.get_parent()
	while morgan.get_parent() != node:
		morgan = morgan.get_parent()
	var p: AnimationPlayer = node.find_child("AnimationPlayer", true, false)
	p.play("Hero"); p.advance(0); p.pause()
	for b in ["neck01", "neck02", "neck03", "head"]: rest_pose[skel.find_bone(b)] = skel.get_bone_pose(skel.find_bone(b))
	turn_head(turn)
	set_keys()
	for l in node.find_children("*", "Light3D", true, false):
		if opt("--only") != "" and not (String(l.name) in opt("--only").split(",")): l.visible = false
		if String(l.name) in opt("--off").split(","): l.visible = false
	cam = Camera3D.new(); cam.near = .05; cam.far = 200; root.add_child(cam); cam.make_current()
	root.mode = Window.MODE_WINDOWED


func turn_head(turn: Vector2) -> void:
	if turn != Vector2.ZERO:
		var bones := ["neck01", "neck02", "neck03", "head"]
		for b in bones:
			var i := skel.find_bone(b)
			var g := skel.get_bone_global_pose(i)
			var k: float = {"neck01": .12, "neck02": .17, "neck03": .21, "head": .50}[b]      # as his motion spreads a turn: .12 .29 .50 1
			var r := Basis(Vector3.UP, deg_to_rad(turn.x * k)) * Basis(Vector3.RIGHT, deg_to_rad(-turn.y * k))
			g.basis = r * g.basis
			skel.set_bone_global_pose(i, g)

func set_keys() -> void:
	for m in node.find_children("*", "MeshInstance3D", true, false):
		if m.mesh is ArrayMesh:
			for i in m.mesh.get_blend_shape_count():
				m.set_blend_shape_value(i, keys.get(String(m.mesh.get_blend_shape_name(i)), 0.0))


# {"perf": 80}: GPU milliseconds (median of that many frames) of each view as it is and without one piece at a time; written to <out>/perf.txt
var pf := []; var pk := 0; var pt := []; var plog := ""
func perf() -> void:
	var rid := root.get_viewport_rid()
	var sets := ["all", "no hair", "no fuzz", "no eyes", "no head skin", "all again"]
	if pf.is_empty() and pt.is_empty(): RenderingServer.viewport_set_measure_render_time(rid, true); pk = 0
	var hp := morgan.find_children("HeadParts", "", true, false)[0]
	var want: String = sets[pk]
	for n in hp.get_children():
		n.visible = not ((want == "no hair" and n.name == "Hair") or (want == "no fuzz" and n.name == "Fuzz") or (want == "no eyes" and (String(n.name).begins_with("Eye") or n.name == "Tear")))
	for n in morgan.find_children("*Head*", "MeshInstance3D", true, false): n.visible = want != "no head skin"
	pt.append(RenderingServer.viewport_get_measured_render_time_gpu(rid))
	if pt.size() < int(job.perf) + 12: return
	var s := pt.slice(12); s.sort(); pf.append(s[s.size() / 2])
	plog += "%s  %-13s %.2f ms   (fastest tenth %.2f)  primitives %d\n" % [queue[0], want, s[s.size() / 2], s[s.size() / 10], RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_TOTAL_PRIMITIVES_IN_FRAME)]
	pt = []; pk += 1
	if pk < sets.size(): return
	pk = 0; pf = []; queue.pop_front()
	if not queue.is_empty(): place(queue[0]); return
	var f := FileAccess.open(out.path_join("perf.txt"), FileAccess.WRITE); f.store_string(plog); f.close(); print(plog); plog = ""
	f = FileAccess.open(ENG + "done.json", FileAccess.WRITE); f.store_string(str(last)); f.close()
	root.disable_3d = true; Engine.max_fps = 10


func next_job() -> bool:
	var s := text(ENG + "job.json")
	if s == "": return false
	var j = JSON.parse_string(s)
	if j == null or int(j.n) == last: return false
	last = int(j.n); job = j; out = j.out; DirAccess.make_dir_recursive_absolute(out)
	if job.get("quit", false):
		OS.kill(OS.get_process_id()); return false
	root.disable_3d = false; Engine.max_fps = 0
	build_parts(job.get("parts", false)); pose_and_lamps()
	queue = Array(j.views); place(queue[0]); wait = settle
	return true


func _process(_d: float) -> bool:
	frame += 1
	if watch and frame > 3 and queue.is_empty():
		if frame % 3 == 0: next_job()
		return false
	if frame < 3:
		return false
	if frame == 3:
		setup()
		watch = OS.get_cmdline_user_args().has("--watch")
		if watch: queue.clear(); root.disable_3d = true; Engine.max_fps = 10; print("[shot] watching"); return false
		if FileAccess.file_exists(SHD + "../engine_look.json") and not OS.get_cmdline_user_args().has("--as-is"): build_parts(true)
		place(queue[0]); wait = settle + 10; return false
	cam.make_current()
	wait -= 1
	if wait > 0:
		return false
	if job.has("perf"):
		perf(); return false
	var v: String = queue.pop_front()
	var img := root.get_texture().get_image()
	img.save_png(out.path_join(v + ".png"))
	print("[shot] ", v, " ", img.get_size())
	if watch and queue.is_empty():
		var f := FileAccess.open(ENG + "done.json", FileAccess.WRITE); f.store_string(str(last)); f.close()
		print("[shot] job ", last, " done"); root.disable_3d = true; Engine.max_fps = 10; return false
	if queue.is_empty():
		OS.kill(OS.get_process_id()); return true
	place(queue[0]); wait = settle
	return false
