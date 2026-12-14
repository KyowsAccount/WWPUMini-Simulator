extends SceneTree
# Abre uma demo na janela real do simulador e salva um PNG por lote de ciclos (para montar um GIF).
# Janela real (Xvfb), variante GPU e HOME isolado. Variáveis: DEMO (caminho absoluto), OUT (pasta), FRAMES, CYCLES.
#   DISPLAY=:99 HOME=$(mktemp -d) DEMO=/abs/x.asm OUT=/tmp/q FRAMES=60 CYCLES=40 godot --path godot --rendering-driver opengl3 -s /abs/scripts/capturar_demo.gd

func _all(n: Node, cls: String, out: Array = []) -> Array:
	if n.is_class(cls):
		out.append(n)
	for c in n.get_children():
		_all(c, cls, out)
	return out

func _button(scene: Node, text_start: String) -> Button:
	for b in _all(scene, "Button"):
		if (b as Button).text.begins_with(text_start):
			return b
	return null

func _init() -> void:
	var demo := OS.get_environment("DEMO")
	var out_dir := OS.get_environment("OUT")
	var frames := int(OS.get_environment("FRAMES"))
	var cycles := int(OS.get_environment("CYCLES"))
	DirAccess.make_dir_recursive_absolute(out_dir)
	var scene: Node = load("res://Scenes/Main.tscn").instantiate()
	root.add_child(scene)
	await create_timer(1.5).timeout
	var open_dialog: FileDialog = null
	for d in _all(scene, "FileDialog"):
		if (d as FileDialog).file_mode != FileDialog.FILE_MODE_SAVE_FILE:
			open_dialog = d
	open_dialog.file_selected.emit(demo)
	await create_timer(0.5).timeout
	var spin := _all(scene, "SpinBox")[0] as SpinBox
	spin.value = cycles
	var run_n := _button(scene, "Executar N")
	for i in range(frames):
		await process_frame
		await process_frame
		var img := root.get_texture().get_image()
		img.save_png("%s/q%03d.png" % [out_dir, i])
		run_n.pressed.emit()
	await process_frame
	quit(0)
