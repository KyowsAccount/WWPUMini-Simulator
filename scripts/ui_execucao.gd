extends SceneTree
# Execução pela cena real (sai com 1 se algo falhar). Depois de `dotnet build godot/Wwpu.Godot.csproj`:
#   HOME=$(mktemp -d) godot --headless --path godot -s ../scripts/ui_execucao.gd
# Parte dos cenários reproduzidos na revisão do Codex (docs/REVISAO_EXECUCAO.md), adaptados à base atual
# (CFG de 8 bits, sem switch de rede, C e Python).

var _failed := false
var _scene: Node
var _code: CodeEdit

func _check(ok: bool, what: String) -> void:
	print("%s %s" % ["OK   " if ok else "FALHA", what])
	_failed = _failed or not ok

func _all(n: Node, cls: String, out: Array = []) -> Array:
	if n.is_class(cls):
		out.append(n)
	for c in n.get_children():
		_all(c, cls, out)
	return out

func _button(text_start: String) -> Button:
	for b in _all(_scene, "Button"):
		if (b as Button).text.begins_with(text_start):
			return b
	return null

func _press(text_start: String) -> void:
	var b := _button(text_start)
	if b == null:
		_check(false, "botão ausente: " + text_start)
	elif not b.disabled:
		b.pressed.emit()
	await create_timer(0.1).timeout

func _key(code: int, ctrl := false) -> void:
	for pressed in [true, false]:
		var ev := InputEventKey.new()
		ev.keycode = code
		ev.ctrl_pressed = ctrl
		ev.pressed = pressed
		root.push_input(ev)
	await create_timer(0.15).timeout

func _cycles() -> int:
	for l in _all(_scene, "Label"):
		if (l as Label).text.begins_with("Ciclos: "):
			return int((l as Label).text.get_slice(" ", 1))
	return -1

func _check_cycles(expected: int, what: String) -> void:
	var actual := _cycles()
	_check(actual == expected, "%s (ciclos: %d, esperado %d)" % [what, actual, expected])

func _init() -> void:
	_scene = load("res://Scenes/Main.tscn").instantiate()
	root.add_child(_scene)
	await create_timer(1.5).timeout
	_code = _all(_scene, "CodeEdit")[0] as CodeEdit
	await _debug_em_lotes()
	await _hex_mapeado()
	await _pm_segue_a_base()
	_nomes_acessiveis()
	await _entrada_com_foco_apos_reset()
	await _arquivo_incompativel()
	await _pm_pelo_teclado()
	await _tela_cheia()
	quit(1 if _failed else 0)

# SPEC §4: Debug pausa o clock automático; a CPU avança apenas por Step.
# CFG 4 liga o Debug (bit 2) e CFG 0 desliga; N = 5 ciclos.
func _debug_em_lotes() -> void:
	var spin := _all(_scene, "SpinBox")[0] as SpinBox
	spin.value = 5
	for action in ["Executar N", "Até HLT/BP"]:
		_code.text = "CFG 4\nLDI R1, 42\nCFG 0\nADI R1, 1\nHLT"
		await _press("Montar + Carregar")
		await _press(action)
		_check_cycles(1, action + " para ao ligar o Debug")
		await _press(action)
		_check_cycles(1, action + " com Debug ligado não executa nada")
		await _key(KEY_F10)
		_check_cycles(2, "F10 avança com Debug ligado")
		await _press("Passo")
		_check_cycles(3, "o passo que desliga o Debug")
		await _press(action)
		_check_cycles(5, action + " depois de desligar o Debug vai até o HLT")
		await _press("Passo")
		_check_cycles(5, "passo depois do HLT não avança")

func _drop_file(extension: String, content: String) -> FileAccess:
	var file := FileAccess.create_temp(FileAccess.READ_WRITE, "wwpu", extension)
	file.store_string(content)
	file.flush()
	root.files_dropped.emit(PackedStringArray([file.get_path_absolute()]))
	return file

func _line_has_highlight(line: int) -> bool:
	return _code.get_line_background_color(line).a > 0.0

# Um .hex aberto aparece como desmontagem (uma linha por palavra): PC, breakpoint e a coluna Linha da PM seguem o mapa.
# 2A31 = LDI R1, 42 ; 0013 = HLT
func _hex_mapeado() -> void:
	var file := _drop_file("hex", "; 2 palavras\n2A31\n\n0013")
	await create_timer(0.3).timeout
	_check(_code.text == "LDI R1, 42\nHLT", "abrir .hex mostra a desmontagem no editor")
	_check(_line_has_highlight(0), "PC realçado na linha 1 da desmontagem")
	await _key(KEY_F10)
	_check(_line_has_highlight(1), "PC realçado na linha 2 depois de um passo")
	_code.set_caret_line(1)
	await _key(KEY_F9)
	_check(_code.get_breakpointed_lines() == PackedInt32Array([1]), "F9 marca breakpoint numa linha da desmontagem")
	var bad := _drop_file("hex", "ZZZZ")
	await create_timer(0.3).timeout
	_check(_code.text == "LDI R1, 42\nHLT", "um .hex inválido não troca o programa")
	await _press("Reiniciar")
	await _press("Até HLT/BP")
	_check_cycles(1, "Até HLT/BP para no breakpoint antes do HLT (o .hex inválido não desfez o mapa)")
	_code.set_caret_line(1)
	await _key(KEY_F9)
	_check(_code.get_breakpointed_lines().is_empty(), "F9 de novo desmarca")

func _select(caption: String, item: String) -> void:
	for option in _all(_scene, "OptionButton"):
		if (option as OptionButton).accessibility_name == caption:
			for index in (option as OptionButton).item_count:
				if (option as OptionButton).get_item_text(index) == item:
					(option as OptionButton).select(index)
					(option as OptionButton).item_selected.emit(index)
					await create_timer(0.2).timeout
					return
	_check(false, "opção ausente: " + item)

func _pm_tree() -> Tree:
	var tabs := _all(_scene, "TabContainer")[0] as TabContainer
	var pm := tabs.get_node("Programa (PM)")
	tabs.current_tab = pm.get_index()
	return _all(pm, "Tree")[0] as Tree

# A coluna de endereço da PM segue a base global; "Com sinal" nunca mostra endereço negativo.
func _pm_segue_a_base() -> void:
	var pm := _pm_tree()
	await _select("Base numérica global", "Binário")
	_check(pm.get_root().get_child(255).get_text(1) == "0b11111111", "PM em binário mostra o endereço 255 como 0b11111111")
	await _select("Base numérica global", "Com sinal")
	_check(pm.get_root().get_child(255).get_text(1) == "255", "PM em 'Com sinal' mostra o endereço 255, não -1")
	await _select("Base numérica global", "Decimal")
	_check(pm.get_root().get_child(255).get_text(1) == "255", "PM em decimal mostra 255")
	await _select("Base numérica global", "Hexadecimal")
	_check(pm.get_root().get_child(255).get_text(1) == "0xFF", "PM em hexadecimal mostra 0xFF")

# Campos de texto, árvores e botões-bit sem rótulo próprio precisam de nome acessível (leitor de tela).
func _nomes_acessiveis() -> void:
	var sem_nome: Array = []
	for cls in ["LineEdit", "CodeEdit", "Tree", "SpinBox", "HSlider", "OptionButton"]:
		for c in _all(_scene, cls):
			var ctrl := c as Control
			if ctrl.accessibility_name == "" and not (ctrl.get_parent() is SpinBox):
				sem_nome.append("%s em %s" % [cls, ctrl.get_path()])
	for b in _all(_scene, "Button"):
		var btn := b as Button
		if btn.toggle_mode and (btn.text == "0" or btn.text == "1") and btn.accessibility_name == "":
			sem_nome.append("botão de bit em %s" % btn.get_path())
	_check(sem_nome.is_empty(), "todo campo, árvore e botão-bit tem nome acessível (sem nome: %d)" % sem_nome.size())
	for item in sem_nome.slice(0, 12):
		print("      sem nome: ", item)

func _line_edit(accessible_name: String) -> LineEdit:
	for c in _all(_scene, "LineEdit"):
		if (c as LineEdit).accessibility_name == accessible_name:
			return c
	return null

# IN 1 editado e ainda com foco: o Reset zera a entrada, e sair do campo não pode regravar o valor antigo.
func _entrada_com_foco_apos_reset() -> void:
	var tabs := _all(_scene, "TabContainer")[0] as TabContainer
	tabs.current_tab = tabs.get_node("Portas & Perif_").get_index()
	await create_timer(0.2).timeout
	var rx := _line_edit("Valor de IN 1")
	_check(rx != null, "o campo 'Valor de IN 1' existe")
	if rx == null:
		return
	rx.text_submitted.emit("99")
	await create_timer(0.1).timeout
	_check(rx.text == "0x63", "IN 1 recebe 99 (0x63): %s" % rx.text)
	rx.grab_focus()
	await _key(KEY_R, true)
	_check(rx.text == "0x00", "Reset com o campo em foco mostra a entrada zerada (campo: %s)" % rx.text)
	rx.release_focus()
	await create_timer(0.2).timeout
	_check(rx.text == "0x00", "sair do campo não restaura o valor anterior ao Reset (campo: %s)" % rx.text)

# Só .asm, .as, .c, .h, .py e .hex abrem como programa. Um arquivo de outro tipo (aqui .txt) não pode virar o
# arquivo corrente: senão Ctrl+S regravaria o texto do editor por cima dele.
func _arquivo_incompativel() -> void:
	var tabs := _all(_scene, "TabContainer")[0] as TabContainer
	tabs.current_tab = 0
	_code.text = "LDI R1, 7\nHLT"
	await _press("Montar + Carregar")
	var file := _drop_file("txt", "Outro documento")
	await create_timer(0.3).timeout
	_check(_code.text == "LDI R1, 7\nHLT", "um .txt arrastado não substitui o programa")
	_code.text = "HLT"
	await _key(KEY_S, true)
	for d in _all(_scene, "FileDialog"):
		(d as FileDialog).hide()
	_check(FileAccess.get_file_as_string(file.get_path_absolute()) == "Outro documento", "Ctrl+S não sobrescreve o .txt arrastado")

# Aba PM só com o teclado: Enter na coluna BP alterna o breakpoint; nas outras leva o foco à linha do editor.
func _pm_pelo_teclado() -> void:
	var file := _drop_file("hex", "2A31\n0013")  # LDI R1, 42 ; HLT
	await create_timer(0.3).timeout
	var pm := _pm_tree()
	await create_timer(0.2).timeout
	var second := pm.get_root().get_child(1)
	_check(second.get_text(3) == "L2", "a PM aponta o endereço 1 para a linha L2 da desmontagem (%s)" % second.get_text(3))
	pm.grab_focus()
	second.select(0)
	await _key(KEY_ENTER)
	_check(not second.get_text(0).is_empty(), "Enter na coluna BP liga o breakpoint")
	await _press("Reiniciar")
	await _press("Até HLT/BP")
	_check_cycles(1, "Até HLT/BP para no breakpoint do endereço 1, antes do HLT")
	_code.release_focus()
	second.select(3)
	await _key(KEY_ENTER)
	_check(_code.has_focus() and _code.get_caret_line() == 1, "Enter na coluna Linha leva o foco à segunda linha do editor")
	_code.release_focus()
	pm.grab_focus()
	second.select(3)
	pm.item_mouse_selected.emit(Vector2.ZERO, MOUSE_BUTTON_LEFT)
	_check(not _code.has_focus(), "o clique do mouse na PM não rouba o foco do editor (Espaço continua executando)")
	second.select(0)
	await _key(KEY_ENTER)
	_check(second.get_text(0).is_empty(), "Enter de novo na coluna BP desliga o breakpoint")

func _checkbox(text_start: String) -> CheckBox:
	for c in _all(_scene, "CheckBox"):
		if (c as CheckBox).text.begins_with(text_start):
			return c
	return null

func _salvo_em_settings(chave: String) -> Variant:
	var cfg := ConfigFile.new()
	cfg.load("user://settings.cfg")
	return cfg.get_value("ui", chave, null)

# Modo janela x tela cheia: caixa "Tela cheia (F11)" e a tecla F11 fazem a mesma coisa, e a escolha é lembrada.
func _tela_cheia() -> void:
	var box := _checkbox("Tela cheia")
	_check(box != null, "existe a caixa 'Tela cheia (F11)'")
	if box == null:
		return
	_check(box.accessibility_name != "" and box.tooltip_text != "", "a caixa de tela cheia tem nome acessível e dica")
	var real := DisplayServer.get_name() != "headless"
	_check(not box.button_pressed, "começa em modo janela")
	await _key(KEY_F11)
	_check(box.button_pressed, "F11 liga a tela cheia e marca a caixa")
	_check(_salvo_em_settings("fullscreen") == true, "a tela cheia fica salva nas preferências")
	if real:
		_check(root.mode == Window.MODE_FULLSCREEN, "a janela entra em tela cheia")
	await _key(KEY_F11)
	_check(not box.button_pressed, "F11 de novo volta ao modo janela e desmarca a caixa")
	_check(_salvo_em_settings("fullscreen") == false, "o modo janela fica salvo")
	if real:
		_check(root.mode == Window.MODE_WINDOWED, "a janela volta ao modo janela")
	box.button_pressed = true
	await create_timer(0.2).timeout
	_check(_salvo_em_settings("fullscreen") == true, "marcar a caixa também liga a tela cheia")
	if real:
		_check(root.mode == Window.MODE_FULLSCREEN, "a caixa coloca a janela em tela cheia")
	box.button_pressed = false
	await create_timer(0.2).timeout
	_check(not box.button_pressed and _salvo_em_settings("fullscreen") == false, "desmarcar a caixa volta ao modo janela")
