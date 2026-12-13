extends SceneTree
# Falha (exit 1) se o tamanho mínimo da UI passar da base 1280x720 em qualquer aba do inspetor.
# Uso (depois de `dotnet build godot/Wwpu.Godot.csproj`):
#   godot --headless --path godot -s ../scripts/check_ui_min_size.gd

const BASE := Vector2(1280, 720)

func _find(n: Node, cls: String) -> Node:
	if n.is_class(cls):
		return n
	for c in n.get_children():
		var r := _find(c, cls)
		if r != null:
			return r
	return null

func _init() -> void:
	var scene: Node = load("res://Scenes/Main.tscn").instantiate()
	root.size = Vector2i(BASE)
	root.add_child(scene)
	await process_frame
	await process_frame
	var margin := _find(scene, "MarginContainer") as Control
	var tabs := _find(scene, "TabContainer") as TabContainer
	var failed := false
	for i in tabs.get_tab_count():
		tabs.current_tab = i
		await process_frame
		await process_frame
		var m := margin.get_combined_minimum_size()
		var ok := m.x <= BASE.x and m.y <= BASE.y
		failed = failed or not ok
		print("%s aba '%s': mínimo da UI = %s (base %s)" % ["OK  " if ok else "FALHA", tabs.get_tab_control(i).name, m, BASE])
	quit(1 if failed else 0)
