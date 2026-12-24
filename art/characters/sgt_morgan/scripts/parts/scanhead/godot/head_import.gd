# Post-import script of morgan.glb: the hair, brows, lashes, stubble and eyes go on his head bone (head_parts.gd). Written by scripts/parts/scanhead/engine.py.
@tool
extends EditorScenePostImport


func _post_import(scene: Node) -> Object:
	if ResourceLoader.exists("res://characters/morgan/head/hair.res"):
		load("res://characters/morgan/head/head_parts.gd").hang(scene)
	else:
		push_error("res://characters/morgan/head is empty: run scripts/parts/scanhead/engine.py install")
	return scene
