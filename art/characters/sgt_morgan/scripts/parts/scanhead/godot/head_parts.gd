# Hangs hair, brows, lashes, stubble and the eyes on Sgt. Morgan's head bone. Used by the post-import script of morgan.glb (head_import.gd),
# by engine_build.gd, which makes the meshes from cache/scanhead/engine/*.bin, and by the look loop (engine_shot.gd).
extends RefCounted

const DIR := "res://characters/morgan/head/"


static func read(path: String) -> Dictionary:
	var f := FileAccess.open(path, FileAccess.READ)
	var line := f.get_line()
	var base := line.to_utf8_buffer().size() + 1
	var head: Dictionary = JSON.parse_string(line)
	for s in head.surfaces:
		for k in s:
			if s[k] is Dictionary and s[k].has("offset"):
				f.seek(base + int(s[k].offset))
				var b := f.get_buffer(int(s[k].bytes))
				s[k] = {"shape": s[k].shape, "data": b if s[k].type == "uint8" else (b.to_int32_array() if s[k].type == "int32" else b.to_float32_array())}
	return head


static func v3(a: PackedFloat32Array) -> PackedVector3Array:
	var o := PackedVector3Array(); o.resize(a.size() / 3)
	for i in o.size(): o[i] = Vector3(a[3 * i], a[3 * i + 1], a[3 * i + 2])
	return o


static func v2(a: PackedFloat32Array) -> PackedVector2Array:
	var o := PackedVector2Array(); o.resize(a.size() / 2)
	for i in o.size(): o[i] = Vector2(a[2 * i], a[2 * i + 1])
	return o


static func mesh(path: String) -> ArrayMesh:
	var m := ArrayMesh.new()
	var keyed := false
	for s in read(path).surfaces:
		var a := []; a.resize(Mesh.ARRAY_MAX)
		a[Mesh.ARRAY_VERTEX] = v3(s.vertex.data)
		a[Mesh.ARRAY_NORMAL] = v3(s.normal.data)
		if s.has("tangent"): a[Mesh.ARRAY_TANGENT] = s.tangent.data
		a[Mesh.ARRAY_TEX_UV] = v2(s.uv.data)
		if s.has("uv2"): a[Mesh.ARRAY_TEX_UV2] = v2(s.uv2.data)
		if s.has("color"):
			var c: PackedByteArray = s.color.data
			var col := PackedColorArray(); col.resize(c.size() / 4)
			for i in col.size(): col[i] = Color8(c[4 * i], c[4 * i + 1], c[4 * i + 2], c[4 * i + 3])
			a[Mesh.ARRAY_COLOR] = col
		var flags := 0
		if s.has("custom0"):
			a[Mesh.ARRAY_CUSTOM0] = s.custom0.data; flags |= Mesh.ARRAY_CUSTOM_RGBA_HALF << Mesh.ARRAY_FORMAT_CUSTOM0_SHIFT
			a[Mesh.ARRAY_CUSTOM1] = s.custom1.data; flags |= Mesh.ARRAY_CUSTOM_RGBA_HALF << Mesh.ARRAY_FORMAT_CUSTOM1_SHIFT
		if s.has("bones"):
			a[Mesh.ARRAY_BONES] = s.bones.data; a[Mesh.ARRAY_WEIGHTS] = s.weights.data; m.set_meta("bones", s.bone_names)
		a[Mesh.ARRAY_INDEX] = s.index.data
		var shapes: Array[Array] = []
		if s.has("delta"):
			var n: int = a[Mesh.ARRAY_VERTEX].size()
			var d := v3(s.delta.data)
			for k in s.keys.size():
				if not keyed: m.add_blend_shape(s.keys[k])
				var b := []; b.resize(Mesh.ARRAY_MAX)
				var moved := PackedVector3Array(); moved.resize(n)
				for i in n: moved[i] = a[Mesh.ARRAY_VERTEX][i] + d[k * n + i]
				b[Mesh.ARRAY_VERTEX] = moved; b[Mesh.ARRAY_NORMAL] = a[Mesh.ARRAY_NORMAL]
				if s.has("tangent"): b[Mesh.ARRAY_TANGENT] = a[Mesh.ARRAY_TANGENT]
				shapes.append(b)
			keyed = true
			m.blend_shape_mode = Mesh.BLEND_SHAPE_MODE_NORMALIZED
		# Ribbons are stored in the order of their rank and the shader drops the high ranks first, so a level of detail is the first part of the list.
		# Its "edge length" is the size of a pixel (m) from which on the shader draws no more than that.
		var lods := {}
		if s.has("lod_px"):
			for i in s.lod_px.size(): lods[s.lod_px[i]] = (s.index.data as PackedInt32Array).slice(0, int(s.lod_count[i]))
		m.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, a, shapes, lods, flags)
		m.surface_set_name(m.get_surface_count() - 1, s.name)
	return m


const PARTS := {"hair": ["long", "short"], "fuzz": ["fuzz", "lash"], "tear": ["tear"]}


static func eye_places(path: String) -> Dictionary:
	var e: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(path)); var out := {}
	for s in ["R", "L"]:
		var c: Array = e[s][0]; var b: Array = e[s][1]
		out[s] = Transform3D(Basis(Vector3(b[0][0], b[1][0], b[2][0]), Vector3(b[0][1], b[1][1], b[2][1]), Vector3(b[0][2], b[1][2], b[2][2])), Vector3(c[0], c[1], c[2]) / 1000.0)
	return out


# meshes: hair, fuzz, tear, eye; mats: long, short, fuzz, lash, tear, eye_R, eye_L; eyes: where each ball sits in the skeleton's rest space
static func attach(root: Node, meshes: Dictionary, mats: Dictionary, eyes: Dictionary) -> Node3D:
	var skel: Skeleton3D = root.find_children("*", "Skeleton3D", true, false)[0]
	var old := skel.get_node_or_null("HeadParts")
	if old:
		skel.remove_child(old); old.free()
	var at := BoneAttachment3D.new(); at.name = "HeadParts"
	skel.add_child(at)
	at.bone_name = "head"
	var back := skel.get_bone_global_rest(skel.find_bone("head")).affine_inverse()
	for k in PARTS:
		var mi := MeshInstance3D.new(); mi.name = k.capitalize(); mi.mesh = meshes[k]; mi.transform = back
		for i in PARTS[k].size(): mi.set_surface_override_material(i, mats[PARTS[k][i]])
		at.add_child(mi)
	for e in eyes:
		var mi := MeshInstance3D.new(); mi.name = "Eye_" + e; mi.mesh = meshes.eye; mi.transform = back * eyes[e]
		mi.set_surface_override_material(0, mats["eye_" + e])
		at.add_child(mi)
	for n in at.get_children():
		n.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF      # their shade on the skin and on each other is baked (vis0, vis1; CUSTOM0, CUSTOM1)
	var c := skel.get_node_or_null("CollarPart")
	if c:
		skel.remove_child(c); c.free()
	if meshes.has("collar"):                                               # the skin goes on under the scarf; its top turns with the edge it continues
		var mi := MeshInstance3D.new(); mi.name = "CollarPart"; mi.mesh = meshes.collar; skel.add_child(mi)
		var sk := Skin.new()
		for b in meshes.collar.get_meta("bones"): sk.add_named_bind(b, skel.get_bone_global_rest(skel.find_bone(b)).affine_inverse())
		mi.skin = sk; mi.skeleton = NodePath("..")
		mi.set_surface_override_material(0, mats.neck); mi.set_surface_override_material(1, mats.face); mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	return at


# from the installed files, for the post-import script
static func hang(root: Node) -> void:
	var meshes := {}; var mats := {}
	for k in ["hair", "fuzz", "tear", "eye", "collar"]: meshes[k] = load(DIR + k + ".res")
	for k in ["long", "short", "fuzz", "lash", "tear", "eye_R", "eye_L"]: mats[k] = load(DIR + k + ".tres")
	mats.neck = load("res://characters/morgan/materials/Morgan.Head.Neck.tres"); mats.face = load("res://characters/morgan/materials/Morgan.Head.Face.tres")
	var at := attach(root, meshes, mats, eye_places(DIR + "eyes.json"))
	for a in [at, at.get_parent().get_node("CollarPart")]:
		a.owner = root
		for n in a.get_children(): n.owner = root
