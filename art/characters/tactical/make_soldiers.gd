# The baked figures and weapons as Godot meshes with levels of detail.  godot --headless --path game --script <this> -- <cache folder>
extends SceneTree

# The size a pixel has on him (m) when each coarser level takes over, and how much of him is left. The engine's own measure of the error is so strict
# that it would hardly ever change over: from the usual height a pixel is 10 to 20 mm.
const SIZES := [0.0028, 0.0090]
const SHARES := [0.42, 0.17]

func _init() -> void:
	var from: String = OS.get_cmdline_user_args()[0]
	var dir := DirAccess.open(from)
	for f in dir.get_files():
		var to := "res://assets/soldiers/%s.res" % f.get_basename()
		if f.ends_with(".bin") and f.begins_with("gun_"): make(from.path_join(f), to)
		if f.ends_with(".bin") and f.begins_with("man_"): dress(from.path_join(f), to)
	quit()

func make(path: String, to: String) -> void:
	var file := FileAccess.open(path, FileAccess.READ)
	var head: Dictionary = JSON.parse_string(file.get_buffer(file.get_32()).get_string_from_utf8())
	var n := int(head.vertices)
	var row := file.get_buffer(n * 12 * 4).to_float32_array()
	var arrays := []
	arrays.resize(Mesh.ARRAY_MAX)
	var v := PackedVector3Array(); var no := PackedVector3Array(); var ta := PackedFloat32Array(); var uv := PackedVector2Array()
	v.resize(n); no.resize(n); ta.resize(n * 4); uv.resize(n)
	for i in n:
		var k := i * 12
		v[i] = Vector3(row[k], row[k + 1], row[k + 2]); no[i] = Vector3(row[k + 3], row[k + 4], row[k + 5])
		for j in 4: ta[i * 4 + j] = row[k + 6 + j]
		uv[i] = Vector2(row[k + 10], row[k + 11])
	arrays[Mesh.ARRAY_VERTEX] = v; arrays[Mesh.ARRAY_NORMAL] = no; arrays[Mesh.ARRAY_TANGENT] = ta; arrays[Mesh.ARRAY_TEX_UV] = uv
	arrays[Mesh.ARRAY_INDEX] = file.get_buffer(int(head.triangles) * 12).to_int32_array()
	var im := ImporterMesh.new()
	im.add_surface(Mesh.PRIMITIVE_TRIANGLES, arrays, [], {}, null, "s")
	im.generate_lods(60.0, 25.0, [])
	var lods := {}; var levels := []
	for k in SIZES.size():
		var best := PackedInt32Array(); var want: float = head.triangles * SHARES[k]
		for i in im.get_surface_lod_count(0):
			var l := im.get_surface_lod_indices(0, i)
			if best.is_empty() or absf(log(l.size() / 3.0 / want)) < absf(log(best.size() / 3.0 / want)): best = l
		if best.size() > 0 and (levels.is_empty() or best.size() / 3 < levels[-1]):
			lods[SIZES[k]] = best; levels.append(best.size() / 3)
	var mesh := ArrayMesh.new()
	mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays, [], lods)
	mesh.surface_set_name(0, "s")
	var err := ResourceSaver.save(mesh, to, ResourceSaver.FLAG_COMPRESS)
	print("[make] ", to, " ", head.triangles, " triangles, levels ", levels, " ", error_string(err))


# A man is put together of parts (wear.py) that come at three levels of detail, each a mesh of its own; the levels lie one behind the other in one list of points.
func dress(path: String, to: String) -> void:
	var file := FileAccess.open(path, FileAccess.READ)
	var head: Dictionary = JSON.parse_string(file.get_buffer(file.get_32()).get_string_from_utf8())
	var mesh := ArrayMesh.new(); var told := []
	var sides := [[], []]
	for b in head.blocks: sides[int(b.surface)].append(block(file, b))
	for s in sides.size():
		var all := []; var near := PackedInt32Array(); var far := PackedInt32Array(); var least := PackedInt32Array(); var n := 0
		for p in sides[s]:
			var level: PackedInt32Array = [near, far, least][p.level]
			for i in p.near: level.append(i + n)
			match p.level:
				0: near = level
				1: far = level
				2: least = level
			n += p.a[Mesh.ARRAY_VERTEX].size()
			if all.is_empty(): all = p.a.duplicate()
			else:
				for c in [Mesh.ARRAY_VERTEX, Mesh.ARRAY_NORMAL, Mesh.ARRAY_TANGENT, Mesh.ARRAY_TEX_UV, Mesh.ARRAY_TEX_UV2, Mesh.ARRAY_COLOR, Mesh.ARRAY_CUSTOM0, Mesh.ARRAY_BONES, Mesh.ARRAY_WEIGHTS]: all[c] = all[c] + p.a[c]
		var whole := picked(all, [near, far, least]); var back: PackedInt32Array = whole[1][2]
		var arrays: Array = whole[0]; arrays[Mesh.ARRAY_INDEX] = whole[1][0]
		mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays, [], {SIZES[0]: whole[1][1], SIZES[1]: back}, Mesh.ARRAY_CUSTOM_RG_FLOAT << Mesh.ARRAY_FORMAT_CUSTOM0_SHIFT)
		mesh.surface_set_name(s, ["worn", "kit"][s]); told.append([whole[1][0].size() / 3, whole[1][1].size() / 3, back.size() / 3])
	mesh.custom_aabb = AABB(Vector3(-1.3, -0.4, -1.5), Vector3(2.6, 2.9, 3.0))   # raised arms and a man lying down stay inside the box he is culled by
	print("[make] ", to, " triangles ", told, " ", error_string(ResourceSaver.save(mesh, to, ResourceSaver.FLAG_COMPRESS)))

func block(file: FileAccess, b: Dictionary) -> Dictionary:
	var n := int(b.vertices); var row := file.get_buffer(n * 20 * 4).to_float32_array(); var a := []; a.resize(Mesh.ARRAY_MAX)
	var v := PackedVector3Array(); var no := PackedVector3Array(); var ta := PackedFloat32Array(); var uv := PackedVector2Array(); var bolt := PackedVector2Array(); var cloth := PackedFloat32Array(); var life := PackedColorArray()
	v.resize(n); no.resize(n); ta.resize(n * 4); uv.resize(n); bolt.resize(n); cloth.resize(n * 2); life.resize(n)
	for i in n:
		var k := i * 20
		v[i] = Vector3(row[k], row[k + 1], row[k + 2]); no[i] = Vector3(row[k + 3], row[k + 4], row[k + 5])
		for j in 4: ta[i * 4 + j] = row[k + 6 + j]
		uv[i] = Vector2(row[k + 10], row[k + 11]); bolt[i] = Vector2(row[k + 12], row[k + 13]); life[i] = Color(row[k + 14], row[k + 15], row[k + 16], row[k + 17]); cloth[i * 2] = row[k + 18]; cloth[i * 2 + 1] = row[k + 19]
	a[Mesh.ARRAY_VERTEX] = v; a[Mesh.ARRAY_NORMAL] = no; a[Mesh.ARRAY_TANGENT] = ta; a[Mesh.ARRAY_TEX_UV] = uv; a[Mesh.ARRAY_TEX_UV2] = bolt; a[Mesh.ARRAY_COLOR] = life; a[Mesh.ARRAY_CUSTOM0] = cloth
	a[Mesh.ARRAY_BONES] = file.get_buffer(n * 16).to_int32_array(); a[Mesh.ARRAY_WEIGHTS] = file.get_buffer(n * 16).to_float32_array()
	var all := file.get_buffer(int(b.triangles) * 12).to_int32_array(); var steps := [all]
	if b.near < b.triangles: steps = levels(a, all); steps.push_front(all)
	return {"a": a, "level": int(b.level), "near": nearest(steps, b.near, a, 0.15)}

func levels(a: Array, index: PackedInt32Array) -> Array:
	var whole := a.duplicate(); whole[Mesh.ARRAY_INDEX] = index
	var im := ImporterMesh.new(); im.add_surface(Mesh.PRIMITIVE_TRIANGLES, whole, [], {}, null, "s", Mesh.ARRAY_CUSTOM_RG_FLOAT << Mesh.ARRAY_FORMAT_CUSTOM0_SHIFT); im.generate_lods(60.0, 25.0, []); var out := []
	for i in im.get_surface_lod_count(0): out.append(im.get_surface_lod_indices(0, i))
	return out if out.size() > 0 else [index]

# The level nearest to so many triangles, of those that are still as large as the whole: steps[0] is the whole.
func nearest(steps: Array, want: float, a: Array, slack: float) -> PackedInt32Array:
	var best: PackedInt32Array = steps[0]; var full := box(a, best)
	for l in steps:
		var b := box(a, l)
		if (b.position - full.position).abs()[(b.position - full.position).abs().max_axis_index()] > slack or (b.end - full.end).abs()[(b.end - full.end).abs().max_axis_index()] > slack: continue
		if absf(log(l.size() / 3.0 / want)) < absf(log(best.size() / 3.0 / want)): best = l
	return best

func box(a: Array, l: PackedInt32Array) -> AABB:
	var v: PackedVector3Array = a[Mesh.ARRAY_VERTEX]; var b := AABB(v[l[0]], Vector3.ZERO)
	for i in l: b = b.expand(v[i])
	return b

# Only the points that some list of triangles uses, those lists renumbered, and which each point was.
func picked(a: Array, lists: Array) -> Array:
	var n: int = a[Mesh.ARRAY_VERTEX].size(); var to := PackedInt32Array(); to.resize(n); to.fill(-1); var kept := PackedInt32Array(); var out := []
	for l in lists:
		var m := PackedInt32Array(); m.resize(l.size())
		for k in l.size():
			var i: int = l[k]
			if to[i] < 0: to[i] = kept.size(); kept.append(i)
			m[k] = to[i]
		out.append(m)
	var b := []; b.resize(Mesh.ARRAY_MAX)
	for c in Mesh.ARRAY_MAX:
		if a[c] == null or c == Mesh.ARRAY_INDEX: continue
		var from = a[c]; var size: int = from.size() / n; var one = from.slice(0, 0); one.resize(kept.size() * size)
		for k in kept.size():
			for j in size: one[k * size + j] = from[kept[k] * size + j]
		b[c] = one
	return [b, out, kept]
