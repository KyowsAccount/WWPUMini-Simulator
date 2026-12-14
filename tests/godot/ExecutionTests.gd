extends SceneTree

# Testa a cena compilada com Godot .NET, inclusive os sinais dos controles C#.
var simulator: Node
var failures := 0

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	if FileAccess.file_exists("user://settings.cfg"):
		printerr("Use um diretório de dados temporário para preservar suas preferências.")
		quit(1)
		return
	simulator = load("res://Scenes/Main.tscn").instantiate()
	root.add_child(simulator)
	await process_frame
	var editor := simulator.find_children("*", "CodeEdit", true, false)[0] as CodeEdit
	var cycles := simulator.find_children("*", "SpinBox", true, false)[0] as SpinBox
	cycles.set_value_no_signal(5)
	editor.text = "CFG Debug, 1\nLDI R1, 42\nCFG Debug, 0\nADI R1, 1\nHLT"
	for action in ["Executar N", "Até HLT/BP"]:
		_press("Montar + Carregar (F5)")
		_press(action)
		_check_cycles(1, action + " ao ativar Debug")
		_press(action)
		_check_cycles(1, action + " com Debug ativo")
		_key(KEY_F10)
		_check_cycles(2, "passo em Debug")
		_press("Passo (F10)")
		_check_cycles(3, "passo que desativa Debug")
		_press(action)
		_check_cycles(5, action + " após sair de Debug")
		_press("Passo (F10)")
		_check_cycles(5, "passo após HLT")
	_check_ignored_indirect(editor)
	_check_unsupported_file(editor)
	_check_hex_mapping(editor)
	await _check_program_tab(editor)
	_check_network_inputs(editor)
	print("Falhas na execução pelo Godot: ", failures)
	quit(0 if failures == 0 else 1)

func _check_ignored_indirect(editor: CodeEdit) -> void:
	editor.text = "STRX R3, [R2]\nLODX R5, [R2]\nHLT"
	_press("Montar + Carregar (F5)")
	for operation in ["STRX", "LODX"]:
		_press("Passo (F10)")
		for label in simulator.find_children("*", "Label", true, false):
			if label.text.begins_with("[R"):
				_fail(operation + " ignorado indicou uso de registrador: " + label.text)

func _check_unsupported_file(editor: CodeEdit) -> void:
	var original := editor.text
	var file := _drop_file("txt", "Outro documento")
	if editor.text != original:
		_fail("Um arquivo incompatível substituiu o programa")
	editor.text = "HLT"
	_key(KEY_F5)
	if FileAccess.get_file_as_string(file.get_path_absolute()) != "Outro documento":
		_fail("F5 sobrescreveu o arquivo incompatível")

func _check_hex_mapping(editor: CodeEdit) -> void:
	_drop_file("hex", "; 2 palavras\n892A\n\n9800")
	if editor.text != "LDI R1, 42\nHLT":
		_fail("Falha ao abrir o programa hexadecimal")
		return
	_drop_file("hex", "ZZZZ")
	for line in 2:
		if editor.get_line_background_color(line).a == 0:
			_fail("PC sem destaque na linha %d do programa desmontado" % (line + 1))
		_press("Passo (F10)")

func _check_program_tab(editor: CodeEdit) -> void:
	root.size = Vector2i(1280, 720)
	root.content_scale_factor = 1
	var tabs := simulator.find_children("*", "TabContainer", true, false)[0] as TabContainer
	var pm := tabs.get_node("Programa (PM)").find_children("*", "Tree", true, false)[0] as Tree
	for tab in tabs.get_tab_count():
		tabs.current_tab = tab
		for i in 4:
			await process_frame
		if not root.get_visible_rect().encloses(editor.get_global_rect()):
			_fail("A aba %s empurrou o editor para fora da janela" % tabs.get_tab_title(tab))
	tabs.current_tab = pm.get_parent().get_index()
	_select("Base numérica global", "Binário")
	if pm.get_root().get_child(255).get_text(1) != "0b11111111":
		_fail("A PM não seguiu a base binária")
	_select("Base numérica global", "Hexadecimal")
	var second := pm.get_root().get_child(1)
	if second.get_text(3) != "L2":
		_fail("A PM não aponta para a linha desmontada")
	pm.grab_focus()
	second.select(0)
	_key(KEY_ENTER)
	if second.get_text(0).is_empty():
		_fail("Enter na coluna BP não ativou o breakpoint")
	_press("Reiniciar (Ctrl+R)")
	_press("Até HLT/BP")
	_check_cycles(1, "parada no breakpoint antes de HLT")
	second.select(3)
	_key(KEY_ENTER)
	if not editor.has_focus() or editor.get_caret_line() != 1:
		_fail("Enter na coluna Linha não levou à segunda instrução")
	root.size = Vector2i(960, 600)
	for i in 6:
		_key(KEY_EQUAL, true)
	for i in 6:
		await process_frame
	if not is_equal_approx(root.content_scale_factor, 1.6) or not root.get_visible_rect().encloses(editor.get_global_rect()):
		_fail("O foco do editor ficou fora da área visível ao ampliar para 160%")
	_key(KEY_0, true)
	editor.release_focus()

func _check_network_inputs(editor: CodeEdit) -> void:
	_select("Variante da CPU", "Network")
	editor.text = "IN R1, 2\nIN R2, 1\nHLT"
	_press("Montar + Carregar (F5)")
	var inputs := {}
	for edit in simulator.find_children("*", "LineEdit", true, false):
		inputs[edit.accessibility_name] = edit
	var rx := inputs["Valor de IN 1"] as LineEdit
	var status := inputs["Valor de IN 2"] as LineEdit
	for box in simulator.find_children("*", "CheckBox", true, false):
		if box.text.begins_with("Teclado") or box.text.begins_with("Switch virtual"):
			box.button_pressed = true
	_press("Enviar pacote")
	_key(KEY_W)
	if status.text != "0x13" or status.editable or rx.editable:
		_fail("Teclado ou edição manual interferiu na fila RX do switch: " + status.text)
	_select("Variante da CPU", "Normal")
	rx.text_submitted.emit("99")
	if not rx.editable or rx.text != "0x63":
		_fail("A entrada manual deve permanecer disponível em Normal")
	_select("Variante da CPU", "Network")
	if rx.text != "0x2A" or status.text != "0x13":
		_fail("A fila RX não voltou ao retornar a Network: " + rx.text + " / " + status.text)
	_key(KEY_F10)
	_key(KEY_F10)
	if rx.text != "0x00" or status.text != "0x00":
		_fail("IN 1 não consumiu o pacote")
	_select("Variante da CPU", "Normal")
	var tabs := simulator.find_children("*", "TabContainer", true, false)[0] as TabContainer
	tabs.current_tab = tabs.get_node("Portas & Perif_").get_index()
	rx.text_submitted.emit("99")
	rx.grab_focus()
	_key(KEY_R, true)
	rx.release_focus()
	if rx.text != "0x00":
		_fail("Ao sair do campo, IN 1 restaurou um valor anterior ao Reset: " + rx.text)

func _drop_file(extension: String, content: String) -> FileAccess:
	var file := FileAccess.create_temp(FileAccess.READ_WRITE, "wwpu", extension)
	file.store_string(content)
	file.flush()
	root.files_dropped.emit(PackedStringArray([file.get_path_absolute()]))
	return file

func _select(caption: String, item: String) -> void:
	for option in simulator.find_children("*", "OptionButton", true, false):
		if option.accessibility_name == caption:
			for index in option.item_count:
				if option.get_item_text(index) == item:
					option.select(index)
					option.item_selected.emit(index)
					return
	_fail("Opção ausente: " + item)

func _key(code: Key, ctrl := false) -> void:
	var key := InputEventKey.new()
	key.keycode = code
	key.ctrl_pressed = ctrl
	key.pressed = true
	root.push_input(key)
	key.pressed = false
	root.push_input(key)

func _press(caption: String) -> void:
	for button in simulator.find_children("*", "Button", true, false):
		if button.text == caption:
			if not button.disabled:
				button.pressed.emit()
			return
	_fail("Controle ausente: " + caption)

func _check_cycles(expected: int, context: String) -> void:
	for label in simulator.find_children("*", "Label", true, false):
		if label.text.begins_with("Ciclos: "):
			var actual := int(label.text.get_slice(" ", 1))
			if actual != expected:
				_fail("%s: esperados %d ciclos, obtidos %d" % [context, expected, actual])
			return
	_fail("Contador de ciclos ausente")

func _fail(message: String) -> void:
	failures += 1
	printerr(message)
