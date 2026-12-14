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
