# Morgan's meshes from morgan.py's files: each part thinned to its share, joined, and given levels of detail; and his hair thinned.
# godot --headless --path game --script <this> -- <cache folder> <characters/morgan folder>
extends SceneTree

const TO := "res://assets/soldiers/morgan/"
const SIZES := [0.0045, 0.009]            # any coarser and he loses his vest
const BOX := AABB(Vector3(-1.3, -0.4, -1.5), Vector3(2.6, 2.9, 3.0))   # raised arms and a man lying down stay inside the box he is culled by


func _init() -> void:
	var a := OS.get_cmdline_user_args()
	var from: String = a[0]; var home: String = a[1]
	join(from, ["body_Carrier", "body_Armour", "body_Belt", "body_Boots", "body_Gloves", "body_Shirt", "body_Trousers"], "body", true)
	join(from, ["head_Face"], "face", true)
	join(from, ["head_Neck"], "neck", true)
	join(from, ["gun_rifle"], "rifle", false)
	hair(home + "/head/hair.res", "hair", [0.20, 0.25], [2.0, 1.8])
	hair(home + "/head/fuzz.res", "fuzz", [0.35, 1.0], [1.7, 1.0])
	for k in ["eye", "tear", "eye_seen_L", "eye_seen_R", "collar"]:
		ResourceSaver.save(load_raw(home + "/head/" + k + ".res"), TO + k + ".res", ResourceSaver.FLAG_COMPRESS)
	quit()


func load_raw(path: String) -> Resource:
	return ResourceLoader.load(path, "", ResourceLoader.CACHE_MODE_IGNORE)


func read(path: String) -> Dictionary:
	var f := FileAccess.open(path, FileAccess.READ)
	var h: Dictionary = JSON.parse_string(f.get_buffer(f.get_32()).get_string_from_utf8())
	var n := int(h.vertices); var row := f.get_buffer(n * 48).to_float32_array()
	var v := PackedVector3Array(); var no := PackedVector3Array(); var t := PackedFloat32Array(); var u := PackedVector2Array()
	v.resize(n); no.resize(n); t.resize(n * 4); u.resize(n)
	for i in n:
		var k := i * 12
		v[i] = Vector3(row[k], row[k + 1], row[k + 2]); no[i] = Vector3(row[k + 3], row[k + 4], row[k + 5]).normalized(); u[i] = Vector2(row[k + 10], row[k + 11])
		for j in 4: t[i * 4 + j] = row[k + 6 + j]
	var o := {"keep": int(h.keep), "far": int(h.far), "skinned": h.skinned, "v": v, "n": no, "t": t, "u": u, "b": PackedInt32Array(), "w": PackedFloat32Array()}
	if h.skinned:
		o.b = f.get_buffer(n * 16).to_int32_array(); o.w = f.get_buffer(n * 16).to_float32_array()
	o.i = f.get_buffer(int(h.triangles) * 12).to_int32_array()
	return o


func arrays(o: Dictionary) -> Array:
	var a := []; a.resize(Mesh.ARRAY_MAX)
	a[Mesh.ARRAY_VERTEX] = o.v; a[Mesh.ARRAY_NORMAL] = o.n; a[Mesh.ARRAY_TANGENT] = o.t; a[Mesh.ARRAY_TEX_UV] = o.u; a[Mesh.ARRAY_INDEX] = o.i
	if o.skinned:
		a[Mesh.ARRAY_BONES] = o.b; a[Mesh.ARRAY_WEIGHTS] = o.w
	return a


# The engine's own thinning: [size of the error (m), triangles] of every level it finds.
func levels(o: Dictionary, index: PackedInt32Array) -> Array:
	var a := arrays(o); a[Mesh.ARRAY_INDEX] = index
	var im := ImporterMesh.new()
	im.add_surface(Mesh.PRIMITIVE_TRIANGLES, a, [], {}, null, "s")
	im.generate_lods(60.0, 25.0, [])
	var out := []
	for l in im.get_surface_lod_count(0): out.append([im.get_surface_lod_size(0, l), im.get_surface_lod_indices(0, l)])
	return out


func nearest(all: Array, want: int) -> Array:
	var best: Array = all[0]
	for l in all:
		if absf(log(l[1].size() / 3.0 / want)) < absf(log(best[1].size() / 3.0 / want)): best = l
	return best


func moved(index: PackedInt32Array, by: int) -> PackedInt32Array:
	var out := index.duplicate()
	for k in out.size(): out[k] += by
	return out


# The same with only the points these triangles use, and which they were.
func compact(o: Dictionary, index: PackedInt32Array) -> Array:
	var to := {}; var kept := PackedInt32Array(); var out := index.duplicate()
	for k in index.size():
		if not to.has(index[k]):
			to[index[k]] = kept.size(); kept.append(index[k])
		out[k] = to[index[k]]
	var r := {"skinned": o.skinned, "v": PackedVector3Array(), "n": PackedVector3Array(), "t": PackedFloat32Array(), "u": PackedVector2Array(), "b": PackedInt32Array(), "w": PackedFloat32Array(), "i": out}
	for i in kept:
		r.v.append(o.v[i]); r.n.append(o.n[i]); r.u.append(o.u[i])
		for j in 4:
			r.t.append(o.t[i * 4 + j])
			if o.skinned:
				r.b.append(o.b[i * 4 + j]); r.w.append(o.w[i * 4 + j])
	return [r, kept]


# Each part is thinned to its share and all are joined; a second, coarser choice of each is the first level of detail, and that is thinned on as one.
func join(from: String, parts: Array, name: String, skinned: bool) -> void:
	var all := {"skinned": skinned, "v": PackedVector3Array(), "n": PackedVector3Array(), "t": PackedFloat32Array(), "u": PackedVector2Array(), "b": PackedInt32Array(), "w": PackedFloat32Array()}
	var near := PackedInt32Array(); var far := PackedInt32Array()
	for p in parts:
		var r := read(from.path_join(p + ".bin"))
		var found := [[0.0, r.i]] + levels(r, r.i)
		var a := nearest(found, r.keep); var b := nearest(found, r.far)
		print("[morgan] ", p, " had ", r.i.size() / 3, " takes ", a[1].size() / 3, ", far off ", b[1].size() / 3)
		near += moved(a[1], all.v.size()); far += moved(b[1], all.v.size())
		all.v += r.v; all.n += r.n; all.t += r.t; all.u += r.u; all.b += r.b; all.w += r.w
	# The engine's own measure of the error is so strict that it would never change over; these are pixel sizes (m) at which it cannot be seen.
	var steps := [[SIZES[0], far]]
	while steps.size() < SIZES.size():
		var small := compact(all, steps[-1][1])
		var more := levels(small[0], small[0].i)
		if more.is_empty(): break
		var pick: Array = more[0]
		for l in more:
			if l[1].size() * 2.6 > steps[-1][1].size(): pick = l
		var back := PackedInt32Array()
		for i in pick[1]: back.append(small[1][i])
		if back.size() / 3 < 300: break
		steps.append([SIZES[steps.size()], back])
	# only the points that are used
	var to := {}; var kept := PackedInt32Array(); var every := [near]
	for s in steps: every.append(s[1])
	for e in every.size():
		var index: PackedInt32Array = every[e]
		for k in index.size():
			if not to.has(index[k]):
				to[index[k]] = kept.size(); kept.append(index[k])
			index[k] = to[index[k]]
		every[e] = index
	var o := {"skinned": skinned, "v": PackedVector3Array(), "n": PackedVector3Array(), "t": PackedFloat32Array(), "u": PackedVector2Array(), "b": PackedInt32Array(), "w": PackedFloat32Array(), "i": every[0]}
	for i in kept:
		o.v.append(all.v[i]); o.n.append(all.n[i]); o.u.append(all.u[i])
		for j in 4:
			o.t.append(all.t[i * 4 + j])
			if skinned:
				o.b.append(all.b[i * 4 + j]); o.w.append(all.w[i * 4 + j])
	var lods := {}; var told := []
	for k in steps.size():
		lods[steps[k][0]] = every[k + 1]; told.append("%.4f m: %d" % [steps[k][0], every[k + 1].size() / 3])
	var m := ArrayMesh.new()
	m.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays(o), [], lods)
	m.surface_set_name(0, name)
	if skinned: m.custom_aabb = BOX
	print("[morgan] == ", name, " ", near.size() / 3, " triangles, then ", told, " ", error_string(ResourceSaver.save(m, TO + name + ".res", ResourceSaver.FLAG_COMPRESS)))


# Ribbons come in the order of their rank: the first part of the list is a whole, thinner head of hair. Those that stay are wider for it.
func hair(path: String, name: String, share: Array, wider: Array) -> void:
	var src: ArrayMesh = load_raw(path)
	var m := ArrayMesh.new()
	for s in src.get_surface_count():
		var a := src.surface_get_arrays(s)
		var whole: PackedInt32Array = a[Mesh.ARRAY_INDEX]
		var n: int = a[Mesh.ARRAY_VERTEX].size()
		var to := {}; var kept := PackedInt32Array(); var index := PackedInt32Array()
		for k in int(whole.size() / 3 * share[s]) * 3:
			var i := whole[k]
			if not to.has(i):
				to[i] = kept.size(); kept.append(i)
			index.append(to[i])
		var b := []; b.resize(Mesh.ARRAY_MAX)
		for c in Mesh.ARRAY_MAX:
			if a[c] == null or c == Mesh.ARRAY_INDEX: continue
			var from = a[c]; var size: int = from.size() / n
			var one = from.slice(0, 0)
			one.resize(kept.size() * size)
			for k in kept.size():
				for j in size: one[k * size + j] = from[kept[k] * size + j]
			b[c] = one
		var uv: PackedVector2Array = b[Mesh.ARRAY_TEX_UV]; var rank: PackedVector2Array = b[Mesh.ARRAY_TEX_UV2]
		for k in kept.size():
			uv[k].x *= wider[s]; rank[k].x = minf(1.0, rank[k].x / share[s])
		b[Mesh.ARRAY_TEX_UV] = uv; b[Mesh.ARRAY_TEX_UV2] = rank; b[Mesh.ARRAY_INDEX] = index
		var lods := {0.0006: index.slice(0, index.size() / 6 * 3), 0.0015: index.slice(0, index.size() / 12 * 3), 0.004: index.slice(0, index.size() / 30 * 3), 0.009: index.slice(0, index.size() / 90 * 3)}
		var custom := (Mesh.ARRAY_CUSTOM_RGBA_HALF << Mesh.ARRAY_FORMAT_CUSTOM0_SHIFT) | (Mesh.ARRAY_CUSTOM_RGBA_HALF << Mesh.ARRAY_FORMAT_CUSTOM1_SHIFT)
		m.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, b, [], lods, custom)
		m.surface_set_name(s, src.surface_get_name(s))
		print("[morgan] ", name, " ", src.surface_get_name(s), " had ", whole.size() / 3, " keeps ", index.size() / 3)
	print("[morgan] == ", name, " ", error_string(ResourceSaver.save(m, TO + name + ".res", ResourceSaver.FLAG_COMPRESS)))
