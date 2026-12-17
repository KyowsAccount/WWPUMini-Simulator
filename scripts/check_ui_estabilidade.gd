extends SceneTree
# Regressão: com um programa rodando, nenhum controle da interface pode mudar de tamanho ou de lugar ("tremer"),
# em nenhuma aba do inspetor, com o log recolhido e expandido, em 1280×720 e 1536×864.
#   godot --headless --path godot -s ../scripts/check_ui_estabilidade.gd
# As preferências salvas mudam o layout (log aberto, escala): rode com HOME (Linux) ou APPDATA (Windows) temporário.

const TAMANHOS := [Vector2i(1280, 720), Vector2i(1536, 864)]
const QUADROS := 75

var _falhas := 0

func _all(n: Node, out: Array = []) -> Array:
	out.append(n)
	for c in n.get_children():
		_all(c, out)
	return out

func _botao(cena: Node, comeca: String) -> Button:
	for n in _all(cena):
		if n is Button and n.text.begins_with(comeca):
			return n
	return null

func _por_nome(cena: Node, nome: String) -> Control:
	for n in _all(cena):
		if n is Control and n.accessibility_name == nome:
			return n
	return null

func _descreve(c: Control) -> String:
	var texto := ""
	if c is Label or c is Button or c is RichTextLabel:
		texto = " \"%s\"" % str(c.text).left(56).replace("\n", " ")
	return c.get_class() + texto

# Controles visíveis da janela principal (janelas, diálogos e barras de rolagem ficam de fora).
func _controles(n: Node, out: Array) -> Array:
	if n is Window or n is ScrollBar:
		return out
	if n is Control:
		if not n.is_visible_in_tree():
			return out
		out.append(n)
	for c in n.get_children(true):
		_controles(c, out)
	return out

func _fotografa(cena: Node) -> Dictionary:
	var foto := {}
	for c in _controles(cena, []):
		foto[c.get_instance_id()] = c.get_global_rect()
	return foto

func _observa(cena: Node, antes: Dictionary, caso: String) -> void:
	var quadros_ruins := 0
	var primeiro := ""
	var maior := 0.0
	for i in range(QUADROS):
		await process_frame
		var agora := _fotografa(cena)
		var mexeu := false
		for id in agora:
			if not antes.has(id):
				continue
			var a: Rect2 = antes[id]
			var b: Rect2 = agora[id]
			if a.is_equal_approx(b):
				continue
			var d: float = max(abs(b.position.x - a.position.x), abs(b.position.y - a.position.y), abs(b.size.x - a.size.x), abs(b.size.y - a.size.y))
			if d < 0.5:
				continue
			mexeu = true
			maior = max(maior, d)
			if primeiro == "":
				primeiro = "%s  %s -> %s" % [_descreve(instance_from_id(id)), a, b]
		if mexeu:
			quadros_ruins += 1
		antes = agora
	if quadros_ruins == 0:
		print("OK    ", caso)
	else:
		_falhas += 1
		print("FALHA %s: mexeu em %d de %d quadros (maior salto %d px)" % [caso, quadros_ruins, QUADROS, int(maior)])
		print("        primeiro: ", primeiro)

func _init() -> void:
	Engine.max_fps = 60
	var demo := ProjectSettings.globalize_path("res://").path_join("../examples/demos/05_pong.c").simplify_path()
	for tamanho in TAMANHOS:
		var vp := SubViewport.new()
		vp.size = tamanho
		root.add_child(vp)
		var cena: Node = load("res://Scenes/Main.tscn").instantiate()
		vp.add_child(cena)
		await create_timer(1.0).timeout

		var variante := _por_nome(cena, "Variante da CPU") as OptionButton
		variante.select(1)
		variante.item_selected.emit(1)
		for n in _all(cena):
			if n is FileDialog and n.file_mode != FileDialog.FILE_MODE_SAVE_FILE:
				n.file_selected.emit(demo)
				break
		await create_timer(1.0).timeout
		(_por_nome(cena, "Clock (Hz)") as HSlider).value = 0.93
		await create_timer(0.3).timeout

		var rotulo := "%dx%d " % [tamanho.x, tamanho.y]
		var antes := _fotografa(cena)
		_botao(cena, "Executar (Esp").pressed.emit()
		await _observa(cena, antes, rotulo + "ao apertar Executar, aba CPU")

		var abas: TabContainer = null
		for n in _all(cena):
			if n is TabContainer:
				abas = n
				break
		for expandido in [false, true]:
			if expandido:
				var expandir := _botao(cena, "Expandir")
				if expandir == null:
					_falhas += 1
					print("FALHA ", rotulo, "não achei o botão Expandir do log")
					break
				expandir.pressed.emit()
			for i in range(abas.get_tab_count()):
				abas.current_tab = i
				await create_timer(0.35).timeout
				var caso := rotulo + "rodando, aba %s%s" % [abas.get_tab_title(i), ", log aberto" if expandido else ""]
				await _observa(cena, _fotografa(cena), caso)
			abas.current_tab = 0
		var recolher := _botao(cena, "Recolher")
		if recolher != null:
			recolher.pressed.emit()
		vp.queue_free()
		await create_timer(0.5).timeout
	print("\n%d falha(s)" % _falhas)
	quit(1 if _falhas > 0 else 0)
