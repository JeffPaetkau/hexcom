# The hangar's lamps on him one by one, linear, from the hero camera: cache/godot/lamps/g_<lamp>.raw. Compared with Cycles by lamps_fit.py.
#   "$GODOT" --path <game> --resolution 1672x941 -s <this file> -- --view hero --at 4 --out <folder>
extends SceneTree
var node
var n := 0
var names := []
var lamps := {}
var env: Environment
var ambient := 0.0
var out := ""
const WAIT := 6

func _initialize():
	var a = OS.get_cmdline_user_args(); out = a[a.find("--out") + 1]
	node = load("res://scenes/Hangar.tscn").instantiate(); root.add_child(node)
	root.use_hdr_2d = true

func _process(_d):
	n += 1
	if n < 20: return false
	if n == 20:
		root.mode = Window.MODE_WINDOWED; root.size = Vector2i(1672, 941)
		node.set_process(false)
		for l in node.find_children("*", "Light3D", true, false): lamps[String(l.name)] = l
		env = node.find_child("HangarAir", true, false).environment
		env.tonemap_mode = Environment.TONE_MAPPER_LINEAR; env.tonemap_exposure = 1.0; env.fog_enabled = false; env.glow_enabled = false
		ambient = env.ambient_light_energy
		var his = ["Key", "KeyHigh", "KeyLow", "Cool", "CheekCool", "Fill", "RimCool", "RimWarm", "SleeveWarm", "ShinCool", "FloorBounce"]
		names = ["All"] + (["Key", "Cool", "Fill"] if a_short() else his + ["Rest", "Ambient"])
		return false
	var k = (n - 21) / WAIT; var f = (n - 21) % WAIT
	if k >= names.size():
		OS.kill(OS.get_process_id()); return true
	var w = names[k]
	if f == 0:
		for x in lamps: lamps[x].visible = w == "All" or w == x or (w == "Rest" and not names.has(x))
		env.ambient_light_energy = ambient if w in ["All", "Ambient"] else 0.0
	if f == WAIT - 1:
		var i = root.get_texture().get_image(); i.convert(Image.FORMAT_RGBF)
		var h = FileAccess.open(out + "/g_%s.raw" % w, FileAccess.WRITE); h.store_32(i.get_width()); h.store_32(i.get_height()); h.store_buffer(i.get_data()); h.close()
	return false

func a_short(): return OS.get_cmdline_user_args().has("--short")
