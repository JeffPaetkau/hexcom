# The .bin files of engine.py as engine meshes (.res), with their levels of detail.
#   "$GODOT" --headless --path <any project> -s <this file> -- <folder of the .bin files> <folder for the .res files>
extends SceneTree


func _initialize() -> void:
	var a := OS.get_cmdline_user_args()
	var hp := GDScript.new()
	var src := OS.get_environment("HEAD_SRC")                               # a trial's own folder of shaders and scripts
	if src == "": src = (get_script() as Script).resource_path.get_base_dir().path_join("godot")
	hp.source_code = FileAccess.get_file_as_string(src.path_join("head_parts.gd")); hp.reload()
	DirAccess.make_dir_recursive_absolute(a[1])
	for k in ["hair", "fuzz", "tear", "eye", "collar"]:
		var m: ArrayMesh = hp.mesh(a[0].path_join(k + ".bin"))
		print("[build] ", k, " ", m.get_surface_count(), " surfaces, ", m.get_blend_shape_count(), " keys, ", ResourceSaver.save(m, a[1].path_join(k + ".res"), ResourceSaver.FLAG_COMPRESS))
	for s in ["R", "L"]:
		var b := FileAccess.get_file_as_bytes(a[0].path_join("eye_seen_" + s + ".f32")); var h := int(sqrt(b.size() / 36.0))
		var im := Image.create_from_data(h * 3, h, false, Image.FORMAT_RGBF, b); im.convert(Image.FORMAT_RGBH)
		ResourceSaver.save(ImageTexture.create_from_image(im), a[1].path_join("eye_seen_" + s + ".res"))
	quit()
