class_name FightHud
extends Control
## Pikselowy HUD walki rysowany ręcznie (480x270).

const P := FightSim.P
var scene
var msgs: Array = []   # {text, col, t}
var overlay := ""      # "", "break", "result", "pause"
var lines: Array = []
var title := ""


func _ready() -> void:
	set_anchors_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_IGNORE


func msg(t: String, col := Pal.WHITE, dur := 70) -> void:
	msgs.append({"text": t, "col": col, "t": dur})
	if msgs.size() > 3:
		msgs.pop_front()


func on_events(evs: Array) -> void:
	var sim: FightSim = scene.sim
	for e in evs:
		match e.type:
			"knockdown":
				msg("NOKDAUN!", Pal.AMBER_L, 90)
			"takedown":
				msg("OBALENIE", Pal.TEAL_L)
			"sweep":
				msg("ODWRÓCENIE!", Pal.TEAL_L)
			"advance":
				msg(FightSim.GP_NAMES[e.pos].to_upper(), Pal.GREY_L, 50)
			"escape":
				msg("UCIECZKA", Pal.GREY_L, 50)
			"sub_start":
				msg(e.name.to_upper() + "!", Pal.PINK_L, 60)
			"sub_escape":
				msg("WYRWAŁ SIĘ!", Pal.TEAL_L, 60)
			"clinch":
				msg("KLINCZ", Pal.GREY_L, 40)
			"ref_standup", "ref_break":
				msg("SĘDZIA: DO STÓJKI", Pal.GREY, 60)
			"dodged":
				if e.who == 0:
					msg("UNIK — KONTRA!", Pal.TEAL_L, 30)
			"finish":
				var w: String = sim.f[e.winner].name if e.winner >= 0 else "REMIS"
				msg(e.method + "!", Pal.PINK_L, 400)


func show_break(adv: Array) -> void:
	overlay = "break"
	title = "PRZERWA — RUNDA %d/%d" % [scene.sim.round_no, scene.sim.rounds]
	lines = ["Trener:"] + adv.map(func(x): return "• " + x) + ["", "[E / Enter] kolejna runda"]


func show_result(r: Dictionary) -> void:
	overlay = "result"
	var sim: FightSim = scene.sim
	title = ("WYGRYWASZ!" if r.winner == 0 else ("PRZEGRANA" if r.winner == 1 else "REMIS"))
	var how: String = r.method + " (" + r.detail + ")"
	lines = [how, "Runda %d, %d:%02d" % [r.round, int(r.time) / 60, int(r.time) % 60]]
	if r.method == "DECYZJA":
		var c: Array = r.cards
		lines.append("Karty: %d-%d, %d-%d, %d-%d" % [c[0][0], c[0][1], c[1][0], c[1][1], c[2][0], c[2][1]])
	var s0: Dictionary = r.stats[0]
	var s1: Dictionary = r.stats[1]
	lines.append("Ciosy celne: %d / %d" % [s0.landed, s1.landed])
	lines.append("Obalenia: %d / %d   Nokdauny: %d / %d" % [s0.td, s1.td, s0.kd, s1.kd])
	lines.append("")
	lines.append("[E / Enter] dalej")


func show_pause() -> void:
	overlay = "pause"
	title = "PAUZA"
	lines = ["Ruch: A/D  Blok: Spacja  Unik: Shift", "Prosty: J (+W tylną)  Sierp: K (+W podbródkowy)",
		"Kopnięcie: L (+S niskie, +W na głowę)", "Klincz: I   Obalenie: O", "Parter: W przejście  S ucieczka",
		"Q wstań  E poddanie  J/K uderzenia", "Poddanie: J i K NA ZMIANĘ", "", "[Esc / Enter] wróć"]


func hide_overlay() -> void:
	overlay = ""


func _c(i: int) -> Color:
	return Pal.c(i)


func _txt(pos: Vector2, t: String, col: int, size := 10, align := HORIZONTAL_ALIGNMENT_LEFT, w := -1.0, outline := true) -> void:
	var f: Font = Game.font_big if size >= 20 else Game.font
	size = Game.FS_BIG if size >= 20 else Game.FS
	if outline:
		draw_string_outline(f, pos, t, align, w, size, 2, _c(Pal.BLACK))
	draw_string(f, pos, t, align, w, size, _c(col))


func _fighter_panel(fi: FightSim.Fighter, right: bool) -> void:
	var x := 6.0 if not right else 480.0 - 6.0 - 170.0
	draw_rect(Rect2(x, 4, 170, 30), _c(Pal.INK))
	draw_rect(Rect2(x, 4, 170, 30), _c(Pal.NAVY3), false, 1.0)
	_txt(Vector2(x + 4, 15), fi.name, Pal.WHITE if not right else Pal.AMBER_L, 10, HORIZONTAL_ALIGNMENT_LEFT, 130, false)
	# kondycja
	var bw := 128.0
	draw_rect(Rect2(x + 4, 20, bw, 5), _c(Pal.BLACK))
	var sw := bw * fi.stamina / 100.0
	var mw := bw * fi.max_stamina() / 100.0
	draw_rect(Rect2(x + 4 + mw, 20, bw - mw, 5), _c(Pal.PINK_D))
	draw_rect(Rect2(x + 4, 20, sw, 5), _c(Pal.TEAL if fi.stamina > 30 else Pal.AMBER))
	_txt(Vector2(x + 4, 32), "KONDYCJA", Pal.GREY, 8, HORIZONTAL_ALIGNMENT_LEFT, -1, false)
	# sylwetka obrażeń
	var bx := x + 146
	draw_rect(Rect2(bx + 4, 6, 8, 7), _dmg_col(fi.head))
	draw_rect(Rect2(bx + 2, 14, 12, 9), _dmg_col(fi.body))
	draw_rect(Rect2(bx + 2, 24, 5, 8), _dmg_col(fi.legs))
	draw_rect(Rect2(bx + 9, 24, 5, 8), _dmg_col(fi.legs))


func _dmg_col(d: float) -> Color:
	if d < 25:
		return _c(Pal.TEAL)
	if d < 50:
		return _c(Pal.AMBER_L)
	if d < 75:
		return _c(Pal.AMBER)
	return _c(Pal.RED)


func _draw() -> void:
	if scene == null:
		return
	var sim: FightSim = scene.sim
	_fighter_panel(sim.f[0], false)
	_fighter_panel(sim.f[1], true)
	# zegar
	var left := maxi(0, (sim.round_ticks - sim.round_t) / FightSim.TPS)
	draw_rect(Rect2(216, 4, 48, 24), _c(Pal.BLACK))
	draw_rect(Rect2(216, 4, 48, 24), _c(Pal.PINK), false, 1.0)
	_txt(Vector2(216, 14), "R%d/%d" % [sim.round_no, sim.rounds], Pal.PINK_L, 8, HORIZONTAL_ALIGNMENT_CENTER, 48, false)
	_txt(Vector2(216, 25), "%d:%02d" % [left / 60, left % 60], Pal.WHITE, 10, HORIZONTAL_ALIGNMENT_CENTER, 48, false)
	# podpowiedzi
	var hint := ""
	match sim.phase:
		P.STAND:
			hint = "J prosty  K sierp  L kopn.  Spacja blok  Shift unik  I klincz  O obalenie"
		P.CLINCH:
			hint = "J/K kolano, ciosy   O obalenie   Shift wyrwij się   Spacja blok"
		P.GROUND:
			var top: bool = sim.top == 0
			hint = ("GÓRA: " if top else "DÓŁ: ") + FightSim.GP_NAMES[sim.gpos] + "   " + ("J ciosy  W przejście  E poddanie  Q wstań" if top else "S ucieczka  Q wstań  E poddanie  Spacja obrona")
	if hint != "" and overlay == "":
		draw_rect(Rect2(0, 256, 480, 14), _c(Pal.BLACK))
		_txt(Vector2(0, 266), hint, Pal.GREY, 8, HORIZONTAL_ALIGNMENT_CENTER, 480, false)
	if sim.phase == P.SUB:
		_sub_bar(sim)
	# komunikaty
	var y := 70.0
	for m in msgs:
		m.t -= 1
		var big: bool = m.text.ends_with("!") and m.text.length() < 12
		_txt(Vector2(0, y), m.text, m.col, 20 if big else 10, HORIZONTAL_ALIGNMENT_CENTER, 480)
		y += 22 if big else 13
	msgs = msgs.filter(func(m): return m.t > 0)
	var note: String = scene.ai.note()
	if note != "" and sim.phase == P.STAND and overlay == "":
		_txt(Vector2(0, 46), note, Pal.PINK_L, 8, HORIZONTAL_ALIGNMENT_CENTER, 480)
	if overlay != "":
		_overlay()


func _sub_bar(sim: FightSim) -> void:
	var prog: float = sim.sub.get("prog", 0.0)
	var att: int = sim.sub.get("att", 0)
	var x := 140.0
	var y := 206.0
	draw_rect(Rect2(x - 4, y - 18, 208, 40), _c(Pal.INK))
	draw_rect(Rect2(x - 4, y - 18, 208, 40), _c(Pal.PINK), false, 1.0)
	var who := "ZAPINASZ: " if att == 0 else "BROŃ SIĘ: "
	_txt(Vector2(x, y - 8), who + String(sim.sub.get("name", "")).to_upper(), Pal.PINK_L, 8, HORIZONTAL_ALIGNMENT_LEFT, -1, false)
	draw_rect(Rect2(x, y, 200, 8), _c(Pal.BLACK))
	var w := 200.0 * clampf(prog, 0, 100) / 100.0
	draw_rect(Rect2(x, y, w, 8), _c(Pal.PINK if att == 1 else Pal.TEAL))
	draw_rect(Rect2(x + 198, y - 2, 2, 12), _c(Pal.WHITE))
	var blink := (Engine.get_frames_drawn() / 8) % 2 == 0
	_txt(Vector2(x, y + 19), "J / K NA ZMIANĘ!", Pal.AMBER_L if blink else Pal.WHITE, 8, HORIZONTAL_ALIGNMENT_CENTER, 200, false)


func _overlay() -> void:
	var h := 30 + lines.size() * 12
	var r := Rect2(90, 135 - h / 2, 300, h)
	draw_rect(r, _c(Pal.INK))
	draw_rect(r, _c(Pal.PINK if overlay == "result" else Pal.TEAL), false, 1.0)
	draw_rect(Rect2(r.position + Vector2(1, 1), Vector2(298, 16)), _c(Pal.NAVY1))
	_txt(r.position + Vector2(0, 13), title, Pal.AMBER_L if overlay != "pause" else Pal.WHITE, 10, HORIZONTAL_ALIGNMENT_CENTER, 300, false)
	var y := r.position.y + 32
	for l in lines:
		_txt(Vector2(r.position.x + 8, y), l, Pal.GREY_L, 8, HORIZONTAL_ALIGNMENT_LEFT, 284, false)
		y += 12
