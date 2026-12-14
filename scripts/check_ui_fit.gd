extends SceneTree
# Confere, numa tela de verdade (Xvfb), que nenhuma parte da interface fica cortada ou inalcançável:
# - se o conteúdo cabe na janela, todo controle visível precisa estar dentro dela;
# - se não cabe, a rolagem da janela precisa estar disponível nos eixos em que falta espaço.
# Uso (veja scripts/check_ui_resolutions.sh, que repete isto em várias resoluções e escalas):
#   DISPLAY=:99 godot --path godot --rendering-driver opengl3 -s ../scripts/check_ui_fit.gd -- <passos de Ctrl+ para a escala>
# Saída: uma linha "OK" ou "FALHA" com o tamanho da tela, da janela, do conteúdo e os controles fora da área.

var _failed := false

func _all(n: Node, cls: String, out: Array) -> Array:
	if n.is_class(cls):
		out.append(n)
	for c in n.get_children():
		_all(c, cls, out)
	return out

func _key(code: int, ctrl := false) -> void:
	var ev := InputEventKey.new()
	ev.keycode = code
	ev.ctrl_pressed = ctrl
	ev.pressed = true
	Input.parse_input_event(ev)
	await create_timer(0.25).timeout

# Controles visíveis cuja área sai de 'area' (sem entrar em ScrollContainer aninhado, que rola por conta própria).
func _outside(n: Node, area: Rect2, out: Array) -> void:
	for c in n.get_children():
		if c is Window or c is CanvasLayer:
			continue
		if c is Control:
			var ctrl := c as Control
			if not ctrl.visible:
				continue
			var r := ctrl.get_global_rect()
			if r.size.x > 1.0 and r.size.y > 1.0:
				if r.position.x < area.position.x - 1.0 or r.position.y < area.position.y - 1.0 \
						or r.end.x > area.end.x + 1.0 or r.end.y > area.end.y + 1.0:
					out.append("%s %s %s" % [ctrl.get_class(), ctrl.name, r])
			if ctrl is ScrollContainer:
				continue
		_outside(c, area, out)

func _init() -> void:
	var args := OS.get_cmdline_user_args()
	var scale_steps := int(args[0]) if args.size() > 0 else 0
	var scene: Node = load("res://Scenes/Main.tscn").instantiate()
	root.add_child(scene)
	await create_timer(2.0).timeout
	for i in range(abs(scale_steps)):
		await _key(KEY_EQUAL if scale_steps > 0 else KEY_MINUS, true)
	await create_timer(0.6).timeout

	var screen := DisplayServer.screen_get_size()
	var scroll: ScrollContainer = null
	for s in _all(scene, "ScrollContainer", []):
		if (s as ScrollContainer).get_parent() == scene:
			scroll = s
	var tag := "tela %dx%d janela %dx%d escala+%d" % [screen.x, screen.y, root.size.x, root.size.y, scale_steps]
	if scroll == null:
		print("FALHA %s: não achei a rolagem principal" % tag)
		quit(1)
		return
	var content := scroll.get_child(0) as Control
	var need := content.get_combined_minimum_size()
	var have := scroll.size
	var fits_x := need.x <= have.x + 1.0
	var fits_y := need.y <= have.y + 1.0
	var detail := "conteúdo mínimo %dx%d, área %dx%d" % [need.x, need.y, have.x, have.y]

	var problems: Array = []
	if not fits_x and not scroll.get_h_scroll_bar().visible:
		problems.append("faltam %d px na largura e a barra horizontal não aparece" % (need.x - have.x))
	if not fits_y and not scroll.get_v_scroll_bar().visible:
		problems.append("faltam %d px na altura e a barra vertical não aparece" % (need.y - have.y))
	if fits_x and fits_y:
		var out: Array = []
		_outside(content, Rect2(scroll.get_global_position(), scroll.size), out)
		for o in out:
			problems.append("fora da área: " + o)

	var mode := "cabe" if (fits_x and fits_y) else "rola"
	if problems.is_empty():
		print("OK    %s (%s; %s)" % [tag, mode, detail])
	else:
		_failed = true
		print("FALHA %s (%s; %s)" % [tag, mode, detail])
		for p in problems.slice(0, 8):
			print("      " + p)
	quit(1 if _failed else 0)
