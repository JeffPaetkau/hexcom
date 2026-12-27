# The baked figures and weapons as Godot meshes with levels of detail.  godot --headless --path game --script <this> -- <cache folder>
extends SceneTree

# The size a pixel has on him (m) when each coarser level takes over, and how much of him is left. The engine's own measure of the error is so strict
# that it would hardly ever change over: from the usual height a pixel is 10 to 20 mm.
const SIZES := [0.0040, 0.0095]
const SHARES := [0.42, 0.17]

func _init() -> void:
	var from: String = OS.get_cmdline_user_args()[0]
	var dir := DirAccess.open(from)
	for f in dir.get_files():
		if f.ends_with(".bin") and (f.begins_with("man_") or f.begins_with("gun_")):
			make(from.path_join(f), "res://assets/soldiers/%s.res" % f.get_basename())
	quit()

func make(path: String, to: String) -> void:
	var file := FileAccess.open(path, FileAccess.READ)
	var head: Dictionary = JSON.parse_string(file.get_buffer(file.get_32()).get_string_from_utf8())
	var n := int(head.vertices)
	var row := file.get_buffer(n * 12 * 4).to_float32_array()
	var skinned: bool = path.get_file().begins_with("man_")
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
	if skinned:
		arrays[Mesh.ARRAY_BONES] = file.get_buffer(n * 16).to_int32_array()
		arrays[Mesh.ARRAY_WEIGHTS] = file.get_buffer(n * 16).to_float32_array()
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
	if skinned:   # raised arms and a man lying down stay inside the box he is culled by
		mesh.custom_aabb = AABB(Vector3(-1.3, -0.4, -1.5), Vector3(2.6, 2.9, 3.0))
	var err := ResourceSaver.save(mesh, to, ResourceSaver.FLAG_COMPRESS)
	print("[make] ", to, " ", head.triangles, " triangles, levels ", levels, " ", error_string(err))
