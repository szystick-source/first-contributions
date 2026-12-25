extends Node
## Ekran tygodnia: plan energii, status, oferty walk, wiadomości, drzewko, klub, ranking, wydarzenia fabularne.

var c: Career
var root: Control
var mode := "plan"
var last_msg := ""
var sel_rival := -1
var bd: Backdrop
var _auto_t := 0.0


func _ready() -> void:
	c = Game.career
	bd = Backdrop.new()
	add_child(bd)
	bd.setup(0, [c.d.look], [-3.3], 0.0)
	Sfx.music("hub")
	root = U.layer(self)
	refresh()


func refresh() -> void:
	U.clear(root)
	var d := c.d
	if d.ending != "":
		if not is_processing():
			return
		set_process(false)
		Game.save_career()
		Game.goto("res://scripts/ui/ending.gd")
		return
	if d.pending != "":
		mode = "event"
	elif c.fight_due() and mode != "cut":
		mode = "fight"
	# górny pasek
	var top := ColorRect.new()
	top.color = Pal.c(Pal.BLACK)
	top.size = Vector2(480, 15)
	root.add_child(top)
	var t: Dictionary = CData.TIERS[mini(d.tier, 3)]
	var hl := U.label(root, "Tydz. %d   Wiek %d   %s zł   %s — %s   Rekord %d-%d-%d   Ranking #%d" % [d.week, d.age, _money(d.money), t.name, t.org, d.record[0], d.record[1], d.record[2], c.player_rank()], Pal.AMBER_L)
	hl.position = Vector2(4, 1)
	hl.size = Vector2(472, 12)
	hl.autowrap_mode = TextServer.AUTOWRAP_OFF
	_status()
	match mode:
		"event":
			_event()
		"fight", "cut":
			_fight_week()
		"perks":
			_perks()
		"club":
			_clubs()
		"rank":
			_ranking()
		_:
			_plan()
	_right()
	_bottom()
	var center := root.get_node_or_null("center")
	if center:
		U.focus_first(center)


func _money(m: int) -> String:
	var s := str(absi(m))
	var out := ""
	while s.length() > 3:
		out = " " + s.substr(s.length() - 3) + out
		s = s.substr(0, s.length() - 3)
	return ("-" if m < 0 else "") + s + out


func _status() -> void:
	var d := c.d
	var v := U.panel(root, Rect2(4, 18, 148, 226))
	U.label(v, "%s \"%s\"" % [d.name, d.nick], Pal.WHITE)
	U.label(v, "%s, %s" % [CData.STYLE_NAMES[d.style], CData.WEIGHTS[d.weight_i][0]], Pal.GREY)
	U.bar(v, "Energia", d.energy, 100, Pal.AMBER)
	U.bar(v, "Forma", d.form, 100, Pal.TEAL)
	U.bar(v, "Psychika", d.psyche, 100, Pal.PINK)
	U.bar(v, "Zdrowie", d.health, 100, Pal.RED_L)
	U.bar(v, "Popular.", d.pop, 100, Pal.AMBER_L)
	U.bar(v, "Rodzina", d.family, 100, Pal.TEAL_L)
	var gap := c.weight_gap()
	U.label(v, "Waga: %.1f / %d kg" % [d.walk, CData.WEIGHTS[d.weight_i][1]], Pal.AMBER if gap > 3 else Pal.GREY_L)
	var s := c.total_stats()
	var line := ""
	var n := 0
	for k in CData.STATS:
		line += "%s %d  " % [CData.STAT_NAMES[k].substr(0, 7), int(s[k])]
		n += 1
		if n % 2 == 0:
			U.label(v, line, Pal.BLUE_L)
			line = ""
	if line != "":
		U.label(v, line, Pal.BLUE_L)
	for inj in d.injuries:
		U.label(v, "! %s (%d tyg.)" % [inj.name, inj.weeks], Pal.RED_L)


func _center(title: String, border := Pal.TEAL) -> VBoxContainer:
	var v := U.panel(root, Rect2(156, 18, 168, 226), border)
	v.get_parent().name = "center"
	U.label(v, title, Pal.AMBER_L)
	return v


func _plan() -> void:
	var v := _center("Plan tygodnia (energia: %d)" % c.d.energy)
	for id in ["t_boks", "t_kopn", "t_zap", "t_bjj", "t_kond", "sparing", "dieta", "praca", "media", "rodzina", "odpoczynek"]:
		var a: Dictionary = CData.ACTIVITIES[id]
		var why := c.activity_available(id)
		U.button(v, "%s  [%d]" % [a.name, a.en], func():
			last_msg = c.do_activity(id)
			Sfx.play("train")
			refresh(), why == "")
	if last_msg != "":
		U.label(v, last_msg, Pal.TEAL_L)


func _event() -> void:
	var ev := Story.current(c)
	var v := U.panel(root, Rect2(70, 40, 340, 190), Pal.PINK)
	v.get_parent().name = "center"
	U.title(v, ev.title, Pal.PINK_L)
	U.label(v, ev.text, Pal.GREY_L)
	for i in ev.choices.size():
		U.button(v, "> " + ev.choices[i].text, func():
			last_msg = Story.choose(c, i)
			mode = "plan"
			refresh())


func _fight_week() -> void:
	var d := c.d
	var opp := c.rival(d.fight.opp)
	var v := U.panel(root, Rect2(70, 30, 340, 210), Pal.PINK)
	v.get_parent().name = "center"
	U.title(v, "TYDZIEŃ WALKI" if not d.fight.get("title", false) else "WALKA O PAS!", Pal.PINK_L)
	U.label(v, "Rywal: %s \"%s\" (%d-%d-%d), styl: %s" % [opp.name, opp.nick, opp.rec[0], opp.rec[1], opp.rec[2], CData.STYLE_NAMES[opp.style]], Pal.WHITE)
	U.label(v, "Organizacja: " + CData.TIERS[d.fight.tier].org, Pal.GREY)
	if opp.hist.size() > 0:
		U.label(v, "Ostatnio: " + opp.hist[0], Pal.GREY)
	var gap := c.weight_gap()
	U.label(v, "Ważenie: masz %.1f kg, limit %d kg (nadwaga %.1f kg)" % [d.walk, CData.WEIGHTS[d.weight_i][1], maxf(0, gap)], Pal.AMBER_L if gap > 2 else Pal.TEAL_L)
	if mode == "cut":
		U.label(v, last_msg, Pal.TEAL_L)
		U.button(v, ">> WCHODZĘ DO KLATKI", func():
			mode = "plan"
			Game.save_career()
			Game.start_career_fight())
		return
	U.button(v, "Zbijaj wagę normalnie", func(): _cut("normal"))
	if gap > 2:
		U.button(v, "Sauna i odwodnienie (ryzyko)", func(): _cut("ostre"))
		U.button(v, "Nie zbijaj — zapłać karę", func(): _cut("nie"))


func _cut(m: String) -> void:
	last_msg = c.cut_weight(m)
	mode = "cut"
	refresh()


func _perks() -> void:
	var v := _center("Umiejętności (punkty: %d)" % c.d.sp, Pal.AMBER)
	for id in CData.PERKS:
		var p: Dictionary = CData.PERKS[id]
		var have: bool = id in c.d.perks
		var pre := "[x] " if have else ("  > " if p.req != "" else "")
		var b := U.button(v, "%s%s (%d)" % [pre, p.name, p.cost], func():
			last_msg = c.buy_perk(id)
			refresh(), not have)
		b.tooltip_text = p.desc
	U.label(v, last_msg if last_msg != "" else "Perki z „>” wymagają poprzedniego.", Pal.TEAL_L)


func _clubs() -> void:
	var v := _center("Klub i trener", Pal.AMBER)
	for cl in CData.CLUBS:
		var cur: bool = cl.id == c.d.club
		U.button(v, ("[x] " if cur else "") + "%s — %d zł/tydz." % [cl.name, cl.fee], func():
			last_msg = c.change_club(cl.id)
			refresh(), not cur)
		U.label(v, "  trener: " + cl.coach, Pal.GREY)
	U.label(v, "Lojalność wobec Zbycha: %d" % int(c.d.loyalty), Pal.PINK_L)
	if last_msg != "":
		U.label(v, last_msg, Pal.TEAL_L)


func _ranking() -> void:
	var v := _center("Ranking: " + CData.TIERS[mini(c.d.tier, 2)].org, Pal.AMBER)
	var rk := c.ranking(mini(c.d.tier, 2))
	for i in mini(rk.size(), 9):
		var e: Dictionary = rk[i]
		var me: bool = e.id == -1
		var champ: bool = e.id >= 0 and c.rival(e.id).get("champ", false)
		var txt := "%s%d. %s %d-%d" % ["(C) " if champ else "", i + 1, e.name.substr(0, 24), e.rec[0], e.rec[1]]
		if me:
			U.label(v, txt, Pal.PINK_L)
		else:
			var rid: int = e.id
			U.button(v, txt, func():
				sel_rival = rid
				refresh())
	if sel_rival >= 0:
		var r := c.rival(sel_rival)
		U.label(v, "%s: %s, %d lat" % [r.nick, CData.STYLE_NAMES[r.style], r.age], Pal.AMBER_L)
		for h in r.hist.slice(0, 3):
			U.label(v, h, Pal.GREY)


func _right() -> void:
	var d := c.d
	var v := U.panel(root, Rect2(328, 18, 148, 226))
	if d.fight.has("opp"):
		var o := c.rival(d.fight.opp)
		U.label(v, "Następna walka za %d tyg.:" % d.fight.weeks, Pal.AMBER_L)
		U.label(v, "%s \"%s\" (%d-%d)" % [o.name, o.nick, o.rec[0], o.rec[1]], Pal.WHITE)
	elif d.offers.size() > 0:
		U.label(v, "Oferty walk:", Pal.AMBER_L)
		for i in d.offers.size():
			var o := c.rival(d.offers[i].opp)
			U.button(v, "%s \"%s\" %d-%d, za %d tyg." % [o.name.get_slice(" ", 1), o.nick, o.rec[0], o.rec[1], d.offers[i].weeks], func():
				c.accept_offer(i)
				refresh())
	elif d.weeks_banned > 0:
		U.label(v, "Zawieszenie: %d tyg." % d.weeks_banned, Pal.RED_L)
	else:
		U.label(v, "Brak ofert w tym tygodniu.", Pal.GREY)
	U.label(v, "— Wiadomości —", Pal.TEAL)
	for n in d.news.slice(0, 7):
		U.label(v, n, Pal.GREY)


func _bottom() -> void:
	var h := HBoxContainer.new()
	h.position = Vector2(4, 248)
	h.add_theme_constant_override("separation", 2)
	root.add_child(h)
	var busy: bool = mode in ["event", "fight", "cut"]
	U.button(h, "Koniec tygodnia", func():
		var m := c.end_week()
		last_msg = " ".join(m)
		mode = "plan"
		Game.save_career()
		Sfx.play("week")
		refresh(), not busy)
	for pair in [["Plan", "plan"], ["Drzewko", "perks"], ["Klub", "club"], ["Ranking", "rank"]]:
		var md: String = pair[1]
		U.button(h, pair[0], func():
			mode = md
			last_msg = ""
			refresh(), not busy)
	U.button(h, "Zapisz", func():
		last_msg = "Zapisano." if Game.save_career() else "Błąd zapisu!"
		refresh())
	U.button(h, "Emerytura", func():
		c.retire()
		refresh(), not busy and c.d.week > 4)
	U.button(h, "Menu", func(): Game.goto("res://scripts/ui/main_menu.gd"))


func _process(delta: float) -> void:
	if not Game.autopilot:
		return
	_auto_t += delta
	if _auto_t < 0.03:
		return
	_auto_t = 0.0
	var d := c.d
	if d.ending != "":
		refresh()
		return
	if d.pending != "":
		Story.choose(c, 0 if randf() < 0.6 else 1)
		mode = "plan"
	elif c.fight_due():
		c.cut_weight("normal")
		Game.save_career()
		Game.start_career_fight()
		set_process(false)
		return
	else:
		AutoPlayer.plan_week(c, c.rng)
		if d.ending == "" and d.pending == "" and not c.fight_due():
			c.end_week()
	refresh()
