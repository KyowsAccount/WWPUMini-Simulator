extends SceneTree
# Falha (exit 1) se alguma combinação do tema ficar abaixo do mínimo: texto 4,5:1 e borda de controle 3:1 (WCAG).
# Lê a paleta publicada no próprio tema (tipo "Palette"). Uso, depois de `dotnet build godot/Wwpu.Godot.csproj`:
#   godot --headless --path godot -s ../scripts/check_ui_contrast.gd

const TEXT_ON_SURFACE := 4.5
const BORDER_ON_SURFACE := 3.0
const SURFACES := ["bg_window", "bg_panel", "bg_inset", "bg_control", "bg_control_hover"]
const TEXTS := ["text_primary", "text_secondary", "text_muted", "accent", "written", "read", "warn", "error", "lamp"]
const BORDER_SURFACES := ["bg_window", "bg_panel", "bg_inset", "bg_control"]

var _failed := false

func _lum(c: Color) -> float:
	var lin := func(v: float) -> float: return v / 12.92 if v <= 0.03928 else pow((v + 0.055) / 1.055, 2.4)
	return 0.2126 * lin.call(c.r) + 0.7152 * lin.call(c.g) + 0.0722 * lin.call(c.b)

func _ratio(a: Color, b: Color) -> float:
	var la := _lum(a)
	var lb := _lum(b)
	return (maxf(la, lb) + 0.05) / (minf(la, lb) + 0.05)

func _report(what: String, worst: float, minimum: float) -> void:
	var ok := worst >= minimum
	_failed = _failed or not ok
	print("%s %s: pior caso %.2f:1 (mínimo %.1f:1)" % ["OK   " if ok else "FALHA", what, worst, minimum])

func _init() -> void:
	var scene: Node = load("res://Scenes/Main.tscn").instantiate()
	root.add_child(scene)
	await process_frame
	var theme: Theme = scene.theme
	var color := func(name: String) -> Color: return theme.get_color(name, "Palette")

	for text_name in TEXTS:
		var worst := 99.0
		for surface_name in SURFACES:
			worst = minf(worst, _ratio(color.call(text_name), color.call(surface_name)))
		_report("texto %s sobre as superfícies" % text_name, worst, TEXT_ON_SURFACE)

	_report("texto do botão principal sobre o acento", _ratio(color.call("on_accent"), color.call("accent")), TEXT_ON_SURFACE)

	var border_worst := 99.0
	for surface_name in BORDER_SURFACES:
		border_worst = minf(border_worst, _ratio(color.call("border_control"), color.call(surface_name)))
	_report("borda de controle sobre as superfícies", border_worst, BORDER_ON_SURFACE)

	# Campos editáveis e o trilho do slider: a borda do estilo "normal" precisa se destacar da superfície onde ficam.
	for item in [["CodeEdit", "normal"], ["LineEdit", "normal"], ["HSlider", "slider"]]:
		var box := theme.get_stylebox(item[1], item[0]) as StyleBoxFlat
		var worst := 99.0
		for surface_name in ["bg_panel", "bg_inset"]:
			worst = minf(worst, _ratio(box.border_color, color.call(surface_name)))
		_report("borda de %s (%s) sobre painel/inset" % [item[0], item[1]], worst, BORDER_ON_SURFACE)

	quit(1 if _failed else 0)
