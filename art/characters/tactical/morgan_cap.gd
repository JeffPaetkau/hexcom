# Takes away the hair that is under Sgt. Morgan's helmet, or it would grow through it, his scalp with it, and holds his neck inside his collar.  godot --headless --path game --script <this>   (after morgan_mesh.gd)
extends SceneTree

const HOME := "res://assets/soldiers/morgan/"
# The helmet's lower edge from the side (z, y), as `edge_` in hood() of gear.py, two millimetres lower.
const EDGE := [Vector2(-0.30, 1.8125), Vector2(-0.150, 1.8105), Vector2(-0.106, 1.806), Vector2(-0.092, 1.789), Vector2(-0.088, 1.741), Vector2(-0.066, 1.714), Vector2(-0.010, 1.698), Vector2(0.10, 1.692), Vector2(0.10, 2.1), Vector2(-0.30, 2.1)]

func _init() -> void:
	var sole: float = JSON.parse_string(FileAccess.get_file_as_string(HOME + "rig.json")).sole
	for name in ["hair", "fuzz"]:
		var from: ArrayMesh = load(HOME + name + ".res"); var to := ArrayMesh.new()
		for s in from.get_surface_count():
			var a := from.surface_get_arrays(s); var v: PackedVector3Array = a[Mesh.ARRAY_VERTEX]; var index: PackedInt32Array = a[Mesh.ARRAY_INDEX]; var kept := PackedInt32Array(); var free := PackedByteArray(); free.resize(v.size())
			for i in v.size(): free[i] = 0 if Geometry2D.is_point_in_polygon(Vector2(-v[i].z, v[i].y + sole), PackedVector2Array(EDGE)) else 1       # he was made looking the other way
			for t in range(0, index.size(), 3):
				if free[index[t]] and free[index[t + 1]] and free[index[t + 2]]: kept.append_array(index.slice(t, t + 3))
			print("[morgan] ", name, " ", from.surface_get_name(s), " ", index.size() / 3, " -> ", kept.size() / 3)
			if kept.is_empty(): continue                                          # the long hair is all under it
			var to_ := PackedInt32Array(); to_.resize(v.size()); to_.fill(-1); var used := PackedInt32Array()
			for k in kept.size():
				if to_[kept[k]] < 0: to_[kept[k]] = used.size(); used.append(kept[k])
				kept[k] = to_[kept[k]]
			var b := []; b.resize(Mesh.ARRAY_MAX)
			for c in Mesh.ARRAY_MAX:
				if a[c] == null or c == Mesh.ARRAY_INDEX: continue
				var each: int = a[c].size() / v.size(); var one = a[c].slice(0, 0); one.resize(used.size() * each)
				for k in used.size():
					for j in each: one[k * each + j] = a[c][used[k] * each + j]
				b[c] = one
			b[Mesh.ARRAY_INDEX] = kept; var n := kept.size() / 6; var lods := {0.0006: kept.slice(0, n * 3), 0.0015: kept.slice(0, n / 2 * 3), 0.004: kept.slice(0, n / 5 * 3), 0.009: kept.slice(0, n / 15 * 3)}
			to.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, b, [], lods, (Mesh.ARRAY_CUSTOM_RGBA_HALF << Mesh.ARRAY_FORMAT_CUSTOM0_SHIFT) | (Mesh.ARRAY_CUSTOM_RGBA_HALF << Mesh.ARRAY_FORMAT_CUSTOM1_SHIFT)); to.surface_set_name(to.get_surface_count() - 1, from.surface_get_name(s))
		print("[morgan] ", error_string(ResourceSaver.save(to, HOME + name + ".res", ResourceSaver.FLAG_COMPRESS)))
	var seam := {}
	for p: Vector3 in (load(HOME + "face.res") as ArrayMesh).surface_get_arrays(0)[Mesh.ARRAY_VERTEX]: seam[Vector3i(p * 1000)] = true
	for name in ["face", "neck"]: skin(name, seam)
	quit()

# His skin: the scalp under the helmet is taken away (a centimetre inside the edge, so that no gap is seen from below), the throat drawn into the collar's ring, which is that of collar() in
# gear.py less its own thickness. His levels of detail stay as they are. Face and neck lie
# the game's way round, unlike his hair.
func skin(name: String, seam: Dictionary) -> void:
	var from: ArrayMesh = load(HOME + name + ".res"); var to := ArrayMesh.new(); var edge := PackedVector2Array()
	for e in EDGE: edge.append(e + Vector2(0, 0.012))
	for s in from.get_surface_count():
		var a := from.surface_get_arrays(s); var v: PackedVector3Array = a[Mesh.ARRAY_VERTEX]; var hidden := PackedByteArray(); hidden.resize(v.size()); var n := 0
		for i in v.size():
			var y := v[i].y; var z := v[i].z; hidden[i] = 1 if Geometry2D.is_point_in_polygon(Vector2(z, y), edge) else 0
			if name == "neck" and y < 1.632 and not seam.has(Vector3i(v[i] * 1000)): y -= 0.070 * clampf((1.632 - y) / 0.028, 0, 1); v[i].y = y     # it is open at the sides as high as that
			if y > 1.608: continue                                                  # his chin begins at 1.62
			y -= 0.065 * clampf((1.604 - y) / 0.040, 0, 1)                           # the torn lower edge goes down into the collar
			var k := clampf((y - 1.50) / 0.10, 0, 1); var r := (lerpf(0.106, 0.080, k / 0.35) if k < 0.35 else lerpf(0.080, 0.0745, (k - 0.35) / 0.65)) - lerpf(0.022, 0.010, clampf((y - 1.575) / 0.033, 0, 1)); var mid := -0.004 - 0.030 * k; var c := Vector2(v[i].x / 1.02, (z - mid) / 1.10)
			if c.length() > r: c *= r / c.length(); v[i] = Vector3(c.x * 1.02, y, c.y * 1.10 + mid); n += 1
		var seen := func(index: PackedInt32Array) -> PackedInt32Array:
			var kept := PackedInt32Array()
			for t in range(0, index.size(), 3):
				if not (hidden[index[t]] and hidden[index[t + 1]] and hidden[index[t + 2]]): kept.append_array(index.slice(t, t + 3))
			return kept
		var info := RenderingServer.mesh_get_surface(from.get_rid(), s); var lods := {}
		for l in info.lods:
			var b: PackedByteArray = l.index_data; var index := PackedInt32Array(); var wide := 4 if v.size() > 65535 else 2; index.resize(b.size() / wide)
			for i in index.size(): index[i] = b.decode_u32(i * 4) if wide == 4 else b.decode_u16(i * 2)
			lods[l.edge_length] = seen.call(index)
		var was: int = a[Mesh.ARRAY_INDEX].size() / 3; a[Mesh.ARRAY_VERTEX] = v; a[Mesh.ARRAY_INDEX] = seen.call(a[Mesh.ARRAY_INDEX])
		to.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, a, [], lods, from.surface_get_format(s) & ~((1 << Mesh.ARRAY_FORMAT_CUSTOM_BASE) - 1)); to.surface_set_name(s, from.surface_get_name(s))
		print("[morgan] ", name, " ", was, " -> ", a[Mesh.ARRAY_INDEX].size() / 3, " triangles, ", n, " points drawn in")
	to.custom_aabb = from.custom_aabb; print("[morgan] ", error_string(ResourceSaver.save(to, HOME + name + ".res", ResourceSaver.FLAG_COMPRESS)))
