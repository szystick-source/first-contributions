extends Node
## Autoload: sterowanie, filtr palety, motyw UI, przełączanie scen, ustawienia, zapis/odczyt, tryby testowe.

const SAVE_PATH := "user://kariera.json"
var font: FontFile
var font_big: FontFile
const FS := 11      # Micro 5: 1 jednostka = 1 piksel przy 11 px
const FS_BIG := 27  # Jersey 15: 1 jednostka = 1 piksel przy 27 px
var theme: Theme
var settings := {"difficulty": 1}
var fight_params := {}
var last_result := {}
var career = null              # Career (scripts/career/career.gd)
var args := {}
var post_rect: ColorRect
var _shot_frames := -1
var _frames := 0
var fps_log: Array = []
var _quitting := false


func _ready() -> void:
	process_mode = Node.PROCESS_MODE_ALWAYS
	for a in OS.get_cmdline_user_args():
		var kv := a.trim_prefix("--").split("=", true, 1)
		args[kv[0]] = kv[1] if kv.size() > 1 else "1"
	_setup_inputs()
	_setup_theme()
	_setup_post()
	_setup_fps()
	if args.has("fps"):
		fps_label.visible = true
	if args.has("shot"):
		_shot_frames = int(args.get("frames", "90"))
	get_tree().root.theme = theme
	# CanvasLayer przerywa dziedziczenie motywu — nadaj go każdemu Controlowi bez rodzica-Controla
	get_tree().node_added.connect(_on_node_added)
	var cl := OS.get_cmdline_args()
	if not ("-s" in cl or "--script" in cl):
		call_deferred("_boot")


func _on_node_added(n: Node) -> void:
	if n is Control and n.theme == null and not (n.get_parent() is Control):
		n.theme = theme


func _boot() -> void:
	var sc: String = args.get("scene", "menu")
	match sc:
		"fight":
			fight_params = quick_fight_params(int(args.get("tier", "3")))
			fight_params.auto = args.has("auto")
			goto("res://scripts/fight/fight_scene.gd")
		"autocareer":
			goto("res://scripts/ui/autopilot.gd")
		"weightest":
			add_child(load("res://tests/weigh_in_test.gd").new())
		"soundtest":
			goto("res://tests/sound_test.gd")
		"hub":
			career = Career.new()
			career.create("Kacper Nowak", "Żbik", 2, "muay thai", {"skin": Pal.SKIN3, "hair": 2, "hair_col": Pal.PINK, "beard": 1, "tattoo": 3, "shorts": Pal.TEAL, "shorts2": Pal.BLACK}, 5)
			career.d.pending = ""
			for i in 3:
				career.do_activity("t_boks")
			career.end_week()
			career.d.pending = ""
			goto("res://scripts/ui/hub.gd")
		"latency":
			goto("res://tests/latency.gd")
		"perf":
			fight_params = quick_fight_params(3)
			fight_params.auto = true
			goto("res://scripts/fight/fight_scene.gd")
		_:
			goto("res://scripts/ui/main_menu.gd")


func goto(script_path: String) -> void:
	var tree := get_tree()
	if tree.current_scene:
		tree.current_scene.queue_free()
	var scr: Script = load(script_path)
	var n: Node = scr.new()
	tree.root.add_child.call_deferred(n)
	tree.set_deferred("current_scene", n)


func _exit_tree() -> void:
	Outline._m = null


func _process(_d: float) -> void:
	_update_fps()
	_frames += 1
	if args.get("scene", "") == "perf" and _frames > 60 and not _quitting:
		fps_log.append(_d)
		if fps_log.size() >= int(args.get("n", "1200")):
			var mx := 0.0
			var tot := 0.0
			for x in fps_log:
				mx = maxf(mx, x)
				tot += x
			var fs = load("res://scripts/fight/fight_scene.gd")
			var sorted_ := fps_log.duplicate()
			sorted_.sort()
			var p99: float = sorted_[int(sorted_.size() * 0.99)]
			_quitting = true
			print("PERF frames=%d avg_ms=%.2f avg_fps=%.1f p99_ms=%.2f worst_ms=%.2f cpu_logika_widok_ms=%.3f" % [fps_log.size(), tot / fps_log.size() * 1000.0, fps_log.size() / tot, p99 * 1000.0, mx * 1000.0, fs.cpu_us / 1000.0 / maxf(1, fs.cpu_frames)])
			quit_game()
	if _shot_frames >= 0 and _frames == _shot_frames:
		await RenderingServer.frame_post_draw
		var img := get_viewport().get_texture().get_image()
		var out: String = args.get("shot")
		img.save_png(out)
		print("SHOT ", out, " ", img.get_size())
		var win := DisplayServer.screen_get_image(0)
		if win:
			win.save_png(out.replace(".png", "_win.png"))
		if not args.has("keep"):
			quit_game()


# ------------------------------------------------------------------ sterowanie
func _key(action: String, keys: Array, buttons: Array = [], axes: Array = []) -> void:
	if not InputMap.has_action(action):
		InputMap.add_action(action, 0.35)
	for k in keys:
		var e := InputEventKey.new()
		e.physical_keycode = k
		InputMap.action_add_event(action, e)
	for b in buttons:
		var e := InputEventJoypadButton.new()
		e.button_index = b
		InputMap.action_add_event(action, e)
	for ax in axes:
		var e := InputEventJoypadMotion.new()
		e.axis = ax[0]
		e.axis_value = ax[1]
		InputMap.action_add_event(action, e)


func _setup_inputs() -> void:
	_key("lewo", [KEY_A, KEY_LEFT], [JOY_BUTTON_DPAD_LEFT], [[JOY_AXIS_LEFT_X, -1.0]])
	_key("prawo", [KEY_D, KEY_RIGHT], [JOY_BUTTON_DPAD_RIGHT], [[JOY_AXIS_LEFT_X, 1.0]])
	_key("gora", [KEY_W, KEY_UP], [JOY_BUTTON_DPAD_UP], [[JOY_AXIS_LEFT_Y, -1.0]])
	_key("dol", [KEY_S, KEY_DOWN], [JOY_BUTTON_DPAD_DOWN], [[JOY_AXIS_LEFT_Y, 1.0]])
	_key("prosty", [KEY_J], [JOY_BUTTON_X])
	_key("sierp", [KEY_K], [JOY_BUTTON_Y])
	_key("podbrodkowy", [KEY_U], [])
	_key("kopniecie", [KEY_L], [JOY_BUTTON_B])
	_key("blok", [KEY_SPACE], [JOY_BUTTON_RIGHT_SHOULDER])
	_key("unik", [KEY_SHIFT], [JOY_BUTTON_LEFT_SHOULDER])
	_key("klincz", [KEY_I], [], [[JOY_AXIS_TRIGGER_RIGHT, 1.0]])
	_key("obalenie", [KEY_O], [], [[JOY_AXIS_TRIGGER_LEFT, 1.0]])
	_key("wstan", [KEY_Q], [JOY_BUTTON_BACK])
	_key("poddanie", [KEY_E], [JOY_BUTTON_A])
	_key("pauza", [KEY_ESCAPE], [JOY_BUTTON_START])


# ------------------------------------------------------------------ wygląd
func _setup_theme() -> void:
	font = _pixel_font("res://assets/fonts/Micro5-Regular.ttf")
	font_big = _pixel_font("res://assets/fonts/Jersey15-Regular.ttf")
	theme = Theme.new()
	theme.default_font = font
	theme.default_font_size = FS
	var panel := _sb(Pal.c(Pal.INK), Pal.c(Pal.NAVY3))
	theme.set_stylebox("panel", "PanelContainer", panel)
	theme.set_stylebox("panel", "Panel", panel)
	theme.set_stylebox("normal", "Button", _sb(Pal.c(Pal.NAVY1), Pal.c(Pal.NAVY3)))
	theme.set_stylebox("hover", "Button", _sb(Pal.c(Pal.NAVY2), Pal.c(Pal.TEAL)))
	theme.set_stylebox("focus", "Button", _sb(Pal.c(Pal.PINK_D), Pal.c(Pal.PINK)))
	theme.set_stylebox("pressed", "Button", _sb(Pal.c(Pal.PINK_M), Pal.c(Pal.PINK_L)))
	theme.set_stylebox("disabled", "Button", _sb(Pal.c(Pal.BLACK), Pal.c(Pal.NAVY1)))
	theme.set_color("font_color", "Button", Pal.c(Pal.GREY_L))
	theme.set_color("font_focus_color", "Button", Pal.c(Pal.WHITE))
	theme.set_color("font_hover_color", "Button", Pal.c(Pal.TEAL_L))
	theme.set_color("font_disabled_color", "Button", Pal.c(Pal.NAVY3))
	theme.set_color("font_color", "Label", Pal.c(Pal.GREY_L))
	theme.set_constant("separation", "VBoxContainer", 1)
	theme.set_constant("line_spacing", "Label", 0)
	theme.set_constant("line_spacing", "Button", 0)
	theme.set_constant("separation", "HBoxContainer", 3)
	theme.set_stylebox("background", "ProgressBar", _sb(Pal.c(Pal.BLACK), Pal.c(Pal.NAVY2)))
	theme.set_stylebox("fill", "ProgressBar", _sb(Pal.c(Pal.TEAL), Pal.c(Pal.TEAL)))
	theme.set_stylebox("normal", "LineEdit", _sb(Pal.c(Pal.BLACK), Pal.c(Pal.NAVY3)))
	theme.set_stylebox("focus", "LineEdit", _sb(Pal.c(Pal.BLACK), Pal.c(Pal.PINK)))
	theme.set_color("font_color", "LineEdit", Pal.c(Pal.WHITE))
	theme.set_color("caret_color", "LineEdit", Pal.c(Pal.PINK_L))


func _pixel_font(path: String) -> FontFile:
	var f: FontFile = load(path)
	f.antialiasing = TextServer.FONT_ANTIALIASING_NONE
	f.hinting = TextServer.HINTING_NONE
	f.subpixel_positioning = TextServer.SUBPIXEL_POSITIONING_DISABLED
	f.force_autohinter = false
	f.oversampling = 1.0
	return f


func _sb(bg: Color, border: Color) -> StyleBoxFlat:
	var s := StyleBoxFlat.new()
	s.bg_color = bg
	s.border_color = border
	s.set_border_width_all(1)
	s.content_margin_left = 3
	s.content_margin_right = 3
	s.content_margin_top = 0
	s.content_margin_bottom = 1
	s.anti_aliasing = false
	return s


func _setup_post() -> void:
	var layer := CanvasLayer.new()
	layer.layer = 100
	add_child(layer)
	post_rect = ColorRect.new()
	post_rect.set_anchors_preset(Control.PRESET_FULL_RECT)
	post_rect.mouse_filter = Control.MOUSE_FILTER_IGNORE
	var m := ShaderMaterial.new()
	m.shader = load("res://shaders/post.gdshader")
	var arr := PackedVector3Array()
	for c in Pal.colors():
		arr.append(Vector3(c.r, c.g, c.b))
	m.set_shader_parameter("pal", arr)
	m.set_shader_parameter("lut", load("res://assets/pal_lut.png"))
	post_rect.material = m
	layer.add_child(post_rect)


# ------------------------------------------------------------------ walki
func quick_fight_params(tier := 3) -> Dictionary:
	var rng := RandomNumberGenerator.new()
	rng.seed = int(args.get("seed", "5"))
	var st0 := SimRunner.style_bias(SimRunner.random_stats(rng, 62, 4), "muay thai")
	var st1 := SimRunner.style_bias(SimRunner.random_stats(rng, 60, 4), "zapasy")
	return {"stats0": st0, "stats1": st1, "name0": "Ty", "name1": "Bartosz \"Młot\" Zawada",
		"look0": {"skin": Pal.SKIN3, "hair": 2, "hair_col": Pal.PINK, "beard": 1, "tattoo": 3, "shorts": Pal.TEAL, "shorts2": Pal.BLACK},
		"look1": {"skin": Pal.SKIN1, "hair": 6, "hair_col": Pal.BLACK, "beard": 2, "tattoo": 0, "shorts": Pal.AMBER, "shorts2": Pal.RED, "bulk": 1.12},
		"style0": "muay thai", "style1": "zapasy", "diff": settings.difficulty, "rounds": 3, "tier": tier, "auto": false, "career": false}


func fight_finished(r: Dictionary) -> void:
	last_result = r
	if fight_params.get("career", false) and career != null:
		goto("res://scripts/ui/post_fight.gd")
	elif args.has("scene") and args.scene == "fight" and args.has("auto"):
		print("FIGHT_RESULT ", r.method, " ", r.winner)
		quit_game()
	else:
		goto("res://scripts/ui/main_menu.gd")


# ------------------------------------------------------------------ kariera
var autopilot := false

func new_career(name: String, nick: String, weight_i: int, style: String, look: Dictionary) -> void:
	career = Career.new()
	career.create(name, nick, weight_i, style, look, int(args.get("seed", "0")))
	save_career()
	goto("res://scripts/ui/hub.gd")


func save_career() -> bool:
	return career != null and career.save(SAVE_PATH)


func has_save() -> bool:
	return FileAccess.file_exists(SAVE_PATH)


func load_career() -> bool:
	career = Career.new()
	if career.load_file(SAVE_PATH):
		goto("res://scripts/ui/hub.gd")
		return true
	career = null
	return false


func start_career_fight() -> void:
	fight_params = career.fight_params(settings.difficulty)
	if autopilot:
		fight_params.auto = true
		fight_params.round_seconds = 25
	goto("res://scripts/fight/fight_scene.gd")


func quit_game(code := 0) -> void:
	## Zatrzymuje dźwięk i zwalnia scenę przed wyjściem (bez wycieków w konsoli).
	Sfx.shutdown()
	if get_tree().current_scene:
		get_tree().current_scene.queue_free()
	await get_tree().process_frame
	# wątek audio zwalnia odtwarzanie asynchronicznie — chwila oddechu przed wyjściem
	await get_tree().create_timer(0.25, true, false, true).timeout
	get_tree().quit(code)


# ------------------------------------------------------------------ licznik FPS (F3)
var fps_label: Label

func _setup_fps() -> void:
	var layer := CanvasLayer.new()
	layer.layer = 99  # pod filtrem palety, więc też w pikselach i palecie
	add_child(layer)
	fps_label = Label.new()
	fps_label.theme = theme
	fps_label.position = Vector2(2, 258)
	fps_label.add_theme_color_override("font_color", Pal.c(Pal.TEAL_L))
	fps_label.visible = false
	layer.add_child(fps_label)


func _unhandled_key_input(e: InputEvent) -> void:
	if e is InputEventKey and e.pressed and not e.echo and e.keycode == KEY_F3:
		fps_label.visible = not fps_label.visible


func _update_fps() -> void:
	if fps_label and fps_label.visible:
		fps_label.text = "%d FPS" % Engine.get_frames_per_second()
