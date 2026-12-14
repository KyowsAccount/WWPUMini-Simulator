extends SceneTree
# Teste de fumaça da interface (sai com 1 se algo falhar). Depois de `dotnet build godot/Wwpu.Godot.csproj`:
#   godot --headless --path godot -s ../scripts/ui_smoke.gd
# Cobre: erro do montador com coluna e cursor, breakpoint na margem do editor, Ctrl+S sem arquivo,
# tela de lâmpadas inteira visível e "Até HLT/BP" sem congelar num laço infinito.

var _failed := false

func _check(ok: bool, what: String) -> void:
	print("%s %s" % ["OK   " if ok else "FALHA", what])
	_failed = _failed or not ok

func _all(n: Node, cls: String, out: Array) -> Array:
	if n.is_class(cls):
		out.append(n)
	for c in n.get_children():
		_all(c, cls, out)
	return out

func _button(scene: Node, text_start: String) -> Button:
	for b in _all(scene, "Button", []):
		if (b as Button).text.begins_with(text_start):
			return b
	return null

func _label_with(scene: Node, text_part: String) -> bool:
	for l in _all(scene, "Label", []):
		if (l as Label).text.contains(text_part):
			return true
	return false

func _tree_has(scene: Node, text_part: String) -> bool:
	for t in _all(scene, "Tree", []):
		var item: TreeItem = (t as Tree).get_root()
		if item == null:
			continue
		item = item.get_first_child()
		while item != null:
			for col in range((t as Tree).columns):
				if item.get_text(col).contains(text_part):
					return true
			item = item.get_next()
	return false

func _key(code: int, ctrl := false) -> void:
	var ev := InputEventKey.new()
	ev.keycode = code
	ev.ctrl_pressed = ctrl
	ev.pressed = true
	Input.parse_input_event(ev)
	await create_timer(0.3).timeout

func _click_gutter(code: CodeEdit, line: int) -> void:
	var rect := code.get_rect_at_line_column(line, 0)
	var canvas_pos := code.get_global_position() + Vector2(10, rect.position.y + rect.size.y / 2.0)
	var window_pos: Vector2 = root.get_final_transform() * canvas_pos
	for pressed in [true, false]:
		var ev := InputEventMouseButton.new()
		ev.button_index = MOUSE_BUTTON_LEFT
		ev.pressed = pressed
		ev.position = window_pos
		ev.global_position = window_pos
		root.push_input(ev)
		await create_timer(0.15).timeout

func _init() -> void:
	var scene: Node = load("res://Scenes/Main.tscn").instantiate()
	root.add_child(scene)
	await create_timer(1.5).timeout
	var code := _all(scene, "CodeEdit", [])[0] as CodeEdit

	# 1) erro do montador: linha, coluna e sugestão; selecionar leva o cursor ao trecho
	code.text = "    LDI R1, 5\n    ADDD R1, R2, R3\n    HLT\n"
	await _key(KEY_F5)
	var diag: ItemList = null
	for l in _all(scene, "ItemList", []):
		if (l as ItemList).item_count > 0 and (l as ItemList).get_item_text(0).begins_with("[Erro"):
			diag = l
	_check(diag != null and diag.get_item_text(0).begins_with("[Erro L2:C5]"), "erro mostra linha e coluna (L2:C5)")
	_check(diag != null and diag.get_item_text(0).contains("Quis dizer 'ADD'?"), "erro sugere 'ADD'")
	if diag != null:
		diag.select(0)
		diag.item_selected.emit(0)
		_check(code.get_caret_line() == 1 and code.get_caret_column() == 4, "selecionar o erro leva o cursor à linha 2, coluna 5")

	# 2) breakpoint na margem do editor
	code.text = "    LDI R1, 0\nloop:\n    ADI R1, 1\n    OUT 1, R1\n    BRC NF, loop\n    HLT\n"
	await _key(KEY_F5)
	await _click_gutter(code, 3)
	_check(code.get_breakpointed_lines() == PackedInt32Array([3]), "clique na margem marca a linha 4")
	_check(_label_with(scene, "1 breakpoint(s)"), "aba PM mostra 1 breakpoint")
	await _click_gutter(code, 1)
	_check(code.get_breakpointed_lines() == PackedInt32Array([3]), "linha sem instrução (rótulo) não vira breakpoint")

	# 2b) F9 liga/desliga o breakpoint na linha do cursor (alternativa ao clique, só com teclado)
	code.set_caret_line(2)
	await _key(KEY_F9)
	_check(code.get_breakpointed_lines() == PackedInt32Array([2, 3]), "F9 marca a linha do cursor")
	await _key(KEY_F9)
	_check(code.get_breakpointed_lines() == PackedInt32Array([3]), "F9 de novo desmarca")
	code.set_caret_line(1)
	await _key(KEY_F9)
	_check(code.get_breakpointed_lines() == PackedInt32Array([3]), "F9 numa linha sem instrução não marca")

	# 3) Ctrl+S sem arquivo abre o diálogo de salvar
	await _key(KEY_S, true)
	var dialog_open := false
	for d in _all(scene, "FileDialog", []):
		if (d as FileDialog).visible:
			dialog_open = true
			(d as FileDialog).hide()
	_check(dialog_open, "Ctrl+S sem arquivo abre o diálogo de salvar")

	# 3b) salvar: depois de escolher o arquivo, Ctrl+S grava direto; abrir carrega o texto
	var path := ProjectSettings.globalize_path("user://ui_smoke.asm")
	var save_dialog: FileDialog = null
	var open_dialog: FileDialog = null
	for d in _all(scene, "FileDialog", []):
		if (d as FileDialog).file_mode == FileDialog.FILE_MODE_SAVE_FILE:
			save_dialog = d
		else:
			open_dialog = d
	code.text = "    LDI R1, 1\n    HLT\n"
	await _key(KEY_S, true)
	save_dialog.file_selected.emit(path)
	save_dialog.hide()  # o diálogo é modal: na interface real ele fecha sozinho ao escolher o arquivo
	await create_timer(0.3).timeout
	_check(FileAccess.get_file_as_string(path) == code.text, "salvar grava o texto do editor no arquivo escolhido")
	code.text = "    LDI R1, 2\n    HLT\n"
	await _key(KEY_S, true)
	_check(FileAccess.get_file_as_string(path) == code.text, "Ctrl+S com arquivo definido regrava sem perguntar")
	code.text = ""
	open_dialog.file_selected.emit(path)
	await create_timer(0.3).timeout
	_check(code.text == "    LDI R1, 2\n    HLT\n", "abrir carrega o arquivo no editor")
	DirAccess.remove_absolute(path)

	# 3c) arquivo inexistente: avisa no log em vez de falhar em silêncio
	open_dialog.file_selected.emit("/nao/existe/programa.asm")
	await create_timer(0.3).timeout
	_check(_tree_has(scene, "não encontrado"), "abrir arquivo inexistente avisa no log")

	# 4) a tela de lâmpadas cabe inteira no espaço disponível
	var matrix: Control = _all(scene, "Control", []).filter(func(c): return c.get_script() != null and c.get_script().resource_path.ends_with("LampMatrixControl.cs"))[0]
	var scroll := matrix.get_parent().get_parent() as ScrollContainer
	_check(matrix.custom_minimum_size.x <= scroll.size.x and matrix.custom_minimum_size.y <= scroll.size.y,
		"matriz %s cabe na área %s" % [matrix.custom_minimum_size, scroll.size])

	# 5) laço infinito: "Até HLT/BP" volta rápido (com o log aberto, o pior caso: ele cria as linhas de UI)
	var expand := _button(scene, "Expandir")
	if expand != null:
		expand.pressed.emit()
		await create_timer(0.3).timeout
	code.text = "loop:\n    JMP loop\n"
	await _key(KEY_F5)
	var t0 := Time.get_ticks_msec()
	_button(scene, "Até HLT").pressed.emit()
	var ms := Time.get_ticks_msec() - t0
	_check(ms < 1500, "'Até HLT/BP' em laço infinito volta em %d ms (< 1500)" % ms)

	# 6) referência das instruções: F1 abre, lista as 25 instruções, a busca filtra, Esc fecha
	await _key(KEY_F1)
	var reference: Window = null
	for w in _all(scene, "Window", []):
		if (w as Window).title.begins_with("Instruções") and (w as Window).visible:
			reference = w
	_check(reference != null, "F1 abre a janela de instruções")
	if reference != null:
		var table: Tree = null
		var search: LineEdit = null
		for t in _all(reference, "Tree", []):
			table = t
		for l in _all(reference, "LineEdit", []):
			search = l
		_check(table.get_root().get_child_count() == 25, "lista tem as 25 instruções (%d)" % table.get_root().get_child_count())
		search.text = "add"
		search.text_changed.emit("add")
		_check(table.get_root().get_child_count() == 1 and table.get_root().get_first_child().get_text(0) == "ADD", "busca 'add' filtra para ADD")
		var esc := InputEventKey.new()
		esc.keycode = KEY_ESCAPE
		esc.pressed = true
		reference.push_input(esc)
		await create_timer(0.2).timeout
		_check(not reference.visible, "Esc fecha a janela")

	# 6b) C e Python: seletor de linguagem, F5 compila, assembly gerado, erros, abrir .py
	var lang_option: OptionButton = null
	for o in _all(scene, "OptionButton", []):
		if (o as OptionButton).accessibility_name == "Linguagem do programa":
			lang_option = o
	_check(lang_option != null and lang_option.item_count == 3, "seletor de linguagem tem Assembly, C e Python")
	if lang_option != null:
		code.text = ""  # só um editor vazio (ou com um exemplo) recebe o exemplo da nova linguagem
		lang_option.select(1)
		lang_option.item_selected.emit(1)
		await create_timer(0.2).timeout
		_check(code.text.contains("void main"), "trocar para C traz o exemplo em C")
		_check(_button(scene, "Compilar + Carregar") != null, "o botão passa a dizer Compilar + Carregar")
		var view_asm := _button(scene, "Ver assembly gerado")
		_check(view_asm != null, "existe o botão Ver assembly gerado")
		await _key(KEY_F5)
		_check(_label_with(scene, "Compilado: "), "F5 compila o programa em C")
		_check(not view_asm.disabled, "Ver assembly gerado fica habilitado depois de compilar")
		# breakpoint na linha do código em C (a do out(1, soma(5)))
		var out_line := 0
		for i in range(code.get_line_count()):
			if code.get_line(i).contains("out(1, soma(5))"):
				out_line = i
		code.set_caret_line(out_line)
		await _key(KEY_F9)
		_check(code.get_breakpointed_lines() == PackedInt32Array([out_line]), "F9 marca breakpoint na linha do código em C")
		view_asm.pressed.emit()
		await create_timer(0.3).timeout
		var gen_text := ""
		var gen_window: Window = null
		for w in _all(scene, "Window", []):
			if (w as Window).title.begins_with("Assembly gerado") and (w as Window).visible:
				gen_text = (_all(w, "CodeEdit", [])[0] as CodeEdit).text
				gen_window = w
		_check(gen_text.contains("HLT") and gen_text.contains("OUT 1"), "a janela mostra o assembly gerado")
		if gen_window != null:
			var esc_gen := InputEventKey.new()
			esc_gen.keycode = KEY_ESCAPE
			esc_gen.pressed = true
			gen_window.push_input(esc_gen)
			await create_timer(0.2).timeout
			_check(not gen_window.visible, "Esc fecha a janela do assembly gerado")
		_button(scene, "Até HLT").pressed.emit()
		await create_timer(0.3).timeout
		_check(_label_with(scene, "Pausada") or _label_with(scene, "HLT"), "o programa compilado roda até o fim ou o breakpoint")

		# erro de compilação: linha e coluna do código-fonte
		code.text = "void main() {\n    x = 1;\n}\n"
		await _key(KEY_F5)
		var cdiag: ItemList = null
		for l in _all(scene, "ItemList", []):
			if (l as ItemList).item_count > 0 and (l as ItemList).get_item_text(0).begins_with("[Erro"):
				cdiag = l
		_check(cdiag != null and cdiag.get_item_text(0).begins_with("[Erro L2:C5]"), "erro de compilação mostra a linha e a coluna do código-fonte")
		_check(_label_with(scene, "erro(s) na compilação"), "o status fala em compilação, não em montagem")

		# modos do CFG que o compilador não suporta ligados: erro com o nome do modo e o caminho para o assembly
		code.text = "void main() {\n    cfg(RomMode);\n}\n"
		await _key(KEY_F5)
		var cfg_diag: ItemList = null
		for l in _all(scene, "ItemList", []):
			if (l as ItemList).item_count > 0 and (l as ItemList).get_item_text(0).begins_with("[Erro"):
				cfg_diag = l
		_check(cfg_diag != null and cfg_diag.get_item_text(0).contains("RomMode") and cfg_diag.get_item_text(0).contains("assembly"),
			"cfg(RomMode) em C é erro e diz que o modo só vale em assembly")

		# Python
		lang_option.select(2)
		lang_option.item_selected.emit(2)
		await create_timer(0.2).timeout
		code.text = "for i in range(3):\n    out(1, i)\n"
		await _key(KEY_F5)
		_check(_label_with(scene, "Compilado: "), "F5 compila o programa em Python")

		# abrir um .py escolhe a linguagem sozinho
		var py_path := ProjectSettings.globalize_path("user://ui_smoke.py")
		var f := FileAccess.open(py_path, FileAccess.WRITE)
		f.store_string("out(1, 7)\n")
		f.close()
		lang_option.select(0)
		lang_option.item_selected.emit(0)
		open_dialog.file_selected.emit(py_path)
		await create_timer(0.3).timeout
		_check(lang_option.selected == 2 and code.text == "out(1, 7)\n", "abrir um arquivo .py seleciona Python e carrega o texto")
		DirAccess.remove_absolute(py_path)

		# voltar para Assembly deixa o resto dos testes como antes
		lang_option.select(0)
		lang_option.item_selected.emit(0)
		await create_timer(0.2).timeout
		_check(_button(scene, "Montar + Carregar") != null, "voltar para Assembly restaura o botão Montar + Carregar")

	# 6c) CFG no modo bancada: os 8 bits (o bit 7 inclusive) podem ser ligados à mão com a CPU pausada
	var bench: CheckBox = null
	var bit7: CheckBox = null
	for cb in _all(scene, "CheckBox", []):
		if (cb as CheckBox).text.begins_with("Modo bancada"):
			bench = cb
		if (cb as CheckBox).text.begins_with("7: Bit7"):
			bit7 = cb
	_check(bench != null and bit7 != null, "o painel do CFG mostra o modo bancada e o bit 7")
	if bench != null and bit7 != null:
		bench.button_pressed = true
		await create_timer(0.2).timeout
		_check(not bit7.disabled, "no modo bancada o bit 7 do CFG também pode ser ligado")
		bench.button_pressed = false

	# 7) controles sem rótulo próprio têm nome acessível e dica (leitor de tela, mouse parado)
	for pair in [["SpinBox", "Executar N"], ["HSlider", "Clock"], ["OptionButton", "Variante"]]:
		var unnamed := 0
		for c in _all(scene, pair[0], []):
			var ctrl := c as Control
			if ctrl.accessibility_name == "" or ctrl.tooltip_text == "":
				unnamed += 1
		_check(unnamed == 0, "todo %s tem nome acessível e dica (sem nome: %d)" % [pair[0], unnamed])
	_check(_button(scene, "Tempo real").tooltip_text != "", "botão 'Tempo real' tem dica")
	_check(_button(scene, "Executar N").tooltip_text != "", "botão 'Executar N' tem dica")

	quit(1 if _failed else 0)
