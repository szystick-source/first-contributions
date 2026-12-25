class_name Career
extends RefCounted
## Logika kariery (bez UI). Cały stan w jednym słowniku `d` — łatwy zapis do JSON.

var d := {}
var rng := RandomNumberGenerator.new()


# ------------------------------------------------------------------ tworzenie
func create(name: String, nick: String, weight_i: int, style: String, look: Dictionary, seed_ := 0) -> void:
	rng.seed = seed_ if seed_ != 0 else randi()
	var stats := {}
	for k in CData.STATS:
		stats[k] = 30.0 + rng.randf_range(-2, 2)
	stats = SimRunner.style_bias(stats, style)
	var limit: int = CData.WEIGHTS[weight_i][1]
	d = {
		"name": name, "nick": nick, "weight_i": weight_i, "style": style, "look": look, "stats": stats,
		"week": 1, "age": 22, "money": 1500, "energy": 100, "form": 50.0, "psyche": 60.0, "pop": 3.0,
		"health": 100.0, "walk": float(limit) + 6.0, "injuries": [], "sp": 1, "perks": [], "club": "garaz",
		"sponsors": [], "record": [0, 0, 0], "history": [], "tier": 0, "tier_wins": 0, "tier_streak": 0,
		"loss_streak": 0, "fight": {}, "offers": [], "flags": {}, "family": 60.0, "loyalty": 60.0,
		"rivalry": 0.0, "train_week": 0, "train_count": {}, "news": [], "pending": "", "ending": "",
		"earned": 0, "title_losses": 0, "seed": rng.seed, "belt": false, "ko_wins": 0, "sub_wins": 0, "dec_wins": 0,
		"weeks_banned": 0, "log": [],
	}
	d.rivals = _make_rivals()
	_make_offers()
	d.pending = "zbych_start"


func _make_rivals() -> Array:
	var out := []
	var used_names := {}
	var counts := [8, 10, 12]
	var idx := 0
	for tier in 3:
		for k in counts[tier]:
			var nm := ""
			while nm == "" or used_names.has(nm):
				nm = CData.FIRST[rng.randi() % CData.FIRST.size()] + " " + CData.LAST[rng.randi() % CData.LAST.size()]
			used_names[nm] = true
			var style: String = CData.STYLES[rng.randi() % 4]
			var base: float = CData.TIERS[tier].base + rng.randf_range(-6, 6)
			var st := SimRunner.style_bias(SimRunner.random_stats(rng, base, 5), style)
			var w := rng.randi_range(tier * 2, tier * 3 + 4)
			var l := rng.randi_range(0, tier + 3)
			var r := {"id": idx, "name": nm, "nick": CData.NICKS[idx % CData.NICKS.size()], "style": style, "tier": tier,
				"stats": st, "rec": [w, l, 0], "hist": [], "look": _rand_look(), "age": rng.randi_range(20, 34), "active": true}
			out.append(r)
			idx += 1
	# główny rywal: Damian "Kruk" Wolski — mistrz Ligi Koloseum
	var kruk: Dictionary = out[out.size() - 1]
	kruk.name = "Damian Wolski"
	kruk.nick = "Kruk"
	kruk.style = "muay thai"
	kruk.tier = 2
	kruk.champ = true
	kruk.rec = [17, 1, 0]
	kruk.stats = SimRunner.style_bias(SimRunner.random_stats(rng, 76, 3), "muay thai")
	kruk.look = {"skin": Pal.SKIN4, "hair": 3, "hair_col": Pal.BLACK, "beard": 3, "tattoo": 3, "shorts": Pal.BLACK, "shorts2": Pal.PINK, "bulk": 1.05}
	d.kruk = kruk.id
	return out


func _rand_look() -> Dictionary:
	var skins := [Pal.SKIN1, Pal.SKIN2, Pal.SKIN3, Pal.SKIN4, Pal.SKIN0]
	var hair_cols := [Pal.BLACK, Pal.INK, Pal.BROWN_D, Pal.BROWN, Pal.AMBER, Pal.CREAM, Pal.PINK, Pal.TEAL, Pal.RED]
	var shorts := [Pal.RED, Pal.PINK, Pal.TEAL, Pal.AMBER, Pal.BLUE, Pal.WHITE, Pal.BLACK, Pal.TEAL_D, Pal.PINK_M, Pal.CREAM]
	return {"skin": skins[rng.randi() % skins.size()], "hair": rng.randi() % 7, "hair_col": hair_cols[rng.randi() % hair_cols.size()],
		"beard": rng.randi() % 4, "tattoo": rng.randi() % 4, "shorts": shorts[rng.randi() % shorts.size()],
		"shorts2": shorts[rng.randi() % shorts.size()], "bulk": rng.randf_range(0.92, 1.12), "height": rng.randf_range(0.95, 1.05)}


# ------------------------------------------------------------------ pomocnicze
func club() -> Dictionary:
	for c in CData.CLUBS:
		if c.id == d.club:
			return c
	return CData.CLUBS[0]


func rival(id: int) -> Dictionary:
	return d.rivals[id]


func news(t: String) -> void:
	d.news.push_front("Tydz. %d: %s" % [d.week, t])
	if d.news.size() > 30:
		d.news.pop_back()


func injured(area := "") -> bool:
	for inj in d.injuries:
		if area == "" or inj.area == area:
			return true
	return false


func total_stats() -> Dictionary:
	var s: Dictionary = d.stats.duplicate()
	for p in d.perks:
		var b: Dictionary = CData.PERKS[p].bonus
		for k in b:
			s[k] = s[k] + b[k]
	# wiek
	if d.age >= 32:
		for k in ["speed", "chin", "cardio"]:
			s[k] -= (d.age - 31) * 1.5
	for k in s:
		s[k] = clampf(s[k], 1, 99)
	return s


func fight_stats() -> Dictionary:
	## Statystyki do walki: forma, psychika, kontuzje i zbijanie wagi.
	var s := total_stats()
	var mult: float = 0.9 + d.form / 1000.0 + (d.psyche - 50.0) / 1000.0
	for k in s:
		s[k] = s[k] * mult
	for inj in d.injuries:
		for k in inj.get("stats", []):
			s[k] -= 8
	var cut: float = d.fight.get("cut_penalty", 0.0)
	s.cardio -= cut
	s.chin -= cut * 0.6
	for k in s:
		s[k] = clampf(s[k], 1, 99)
	return s


func ranking(tier: int) -> Array:
	## Ranking szczebla: lista {id (-1 = gracz), name, pts}.
	var out := []
	for r in d.rivals:
		if r.tier == tier and r.active:
			var pts: float = r.rec[0] * 3 - r.rec[1] * 2 + _avg(r.stats) / 5.0
			if r.get("champ", false):
				pts += 1000
			out.append({"id": r.id, "name": "%s \"%s\"" % [r.name, r.nick], "pts": pts, "rec": r.rec})
	if d.tier == tier or (tier == 2 and d.tier == 3):
		var pp: float = d.tier_wins * 3 + d.record[0] - d.record[1] * 2 + _avg(total_stats()) / 5.0
		out.append({"id": -1, "name": "%s \"%s\"" % [d.name, d.nick], "pts": pp, "rec": d.record})
	out.sort_custom(func(a, b): return a.pts > b.pts)
	return out


func player_rank() -> int:
	var rk := ranking(mini(d.tier, 2))
	for i in rk.size():
		if rk[i].id == -1:
			return i + 1
	return 99


func _avg(s: Dictionary) -> float:
	var t := 0.0
	for k in s:
		t += s[k]
	return t / maxf(1.0, s.size())


# ------------------------------------------------------------------ tydzień
func activity_available(id: String) -> String:
	## "" gdy można, inaczej powód.
	var a: Dictionary = CData.ACTIVITIES[id]
	if d.energy < a.en:
		return "Za mało energii"
	if id == "sparing" and injured():
		return "Kontuzja — bez sparingów"
	if id.begins_with("t_") and _inj_blocks(id):
		return "Kontuzja blokuje ten trening"
	return ""


func _inj_blocks(id: String) -> bool:
	for inj in d.injuries:
		if id in inj.get("blocks", []):
			return true
	return false


func do_activity(id: String) -> String:
	var why := activity_available(id)
	if why != "":
		return why
	var a: Dictionary = CData.ACTIVITIES[id]
	d.energy -= a.en
	var msg := ""
	match id:
		"praca":
			var pay := 260 + int(d.pop * 3)
			d.money += pay
			d.form = maxf(0, d.form - 1)
			msg = "Zarobiłeś %d zł." % pay
		"media":
			var g: float = rng.randf_range(1.5, 3.5) * (1.0 + d.tier * 0.5)
			d.pop = minf(100, d.pop + g)
			d.money += 50 + d.tier * 150
			if rng.randf() < 0.2:
				d.psyche -= 5
				msg = "Hejt w komentarzach. Popularność +%d, psychika -5." % int(g)
			else:
				d.psyche = minf(100, d.psyche + 2)
				msg = "Dobry wywiad. Popularność +%d." % int(g)
			if d.fight.has("opp") and d.fight.opp == d.kruk:
				d.rivalry += 6
		"rodzina":
			d.family = minf(100, d.family + 10)
			d.psyche = minf(100, d.psyche + 7)
			msg = "Czas z bliskimi. Rodzina +10, psychika +7."
		"odpoczynek":
			d.psyche = minf(100, d.psyche + 5)
			d.health = minf(100, d.health + 0.5)
			for inj in d.injuries:
				inj.weeks = maxi(0, inj.weeks - 1)
			msg = "Regeneracja. Kontuzje goją się szybciej."
		"dieta":
			d.walk = maxf(float(CData.WEIGHTS[d.weight_i][1]) + 1.0, d.walk - 0.8)
			msg = "Waga: %.1f kg." % d.walk
		_:
			msg = _train(id, a)
	d.log.append(id)
	return msg


func _train(id: String, a: Dictionary) -> String:
	var c := club()
	var parts := []
	d.train_week += a.en
	for k in a.stats:
		var mult: float = c.base * c.mult.get(k, 1.0) * (0.8 + d.form / 250.0) * (0.85 + d.loyalty / 400.0)
		var gain: float = a.stats[k] * 0.62 * mult * (1.0 - d.stats[k] / 100.0) * rng.randf_range(0.8, 1.2)
		if d.age >= 31:
			gain *= 0.7
		d.stats[k] = minf(95.0, d.stats[k] + gain)
		if gain >= 0.3:
			parts.append("%s +%.1f" % [CData.STAT_NAMES[k], gain])
	d.form = minf(100, d.form + (4.0 if id == "sparing" else 2.5))
	d.train_count[id] = int(d.train_count.get(id, 0)) + 1
	var total := 0
	for k in d.train_count:
		total += d.train_count[k]
	if total % 6 == 0:
		d.sp += 1
		parts.append("+1 pkt umiejętności")
	# ryzyko kontuzji
	var risk := 0.012 if id != "sparing" else 0.05
	if d.train_week > 80:
		risk *= 2.5
	if rng.randf() < risk:
		var inj := _new_injury(id == "sparing")
		parts.append("KONTUZJA: " + inj.name)
	return ", ".join(parts)


func _new_injury(heavy: bool) -> Dictionary:
	var list := [
		{"name": "Naciągnięty bark", "area": "ramie", "weeks": 2, "stats": ["striking"], "blocks": ["t_boks"]},
		{"name": "Stłuczone żebra", "area": "tulow", "weeks": 3, "stats": ["cardio"], "blocks": ["t_zap", "t_bjj"]},
		{"name": "Skręcona kostka", "area": "noga", "weeks": 3, "stats": ["kicks", "speed"], "blocks": ["t_kopn", "t_kond"]},
		{"name": "Rozcięty łuk brwiowy", "area": "glowa", "weeks": 2, "stats": [], "blocks": []},
		{"name": "Uraz kolana", "area": "noga", "weeks": 6, "stats": ["kicks", "wrestling", "speed"], "blocks": ["t_kopn", "t_zap", "t_kond"]},
	]
	var inj: Dictionary = list[rng.randi() % (5 if heavy else 4)].duplicate(true)
	d.injuries.append(inj)
	news("Kontuzja: %s (%d tyg.)" % [inj.name, inj.weeks])
	if d.fight.has("opp") and d.fight.weeks <= inj.weeks:
		news("Walka zagrożona przez kontuzję!")
	return inj


func end_week() -> Array:
	var msgs := []
	d.week += 1
	if d.week % 52 == 0:
		d.age += 1
		msgs.append("Urodziny! Masz %d lat." % d.age)
	var c := club()
	var cost := 380 + int(c.fee)
	d.money -= cost
	for sid in d.sponsors:
		for sp in CData.SPONSORS:
			if sp.id == sid:
				d.money += sp.pay
	if d.train_week > 80:
		d.form = maxf(0, d.form - 6)
		d.psyche -= 3
		msgs.append("Przetrenowanie: forma -6.")
	d.train_week = 0
	d.form = maxf(0, d.form - 3.5)
	d.psyche += (55.0 - d.psyche) * 0.08
	if d.family < 30:
		d.psyche -= 3
	d.family = maxf(0, d.family - 1.5)
	if d.money < 0:
		d.psyche -= 4
		msgs.append("Długi! Psychika spada.")
	if "zimna" in d.perks:
		d.psyche = maxf(30, d.psyche)
	d.psyche = clampf(d.psyche, 0, 100)
	var natural := float(CData.WEIGHTS[d.weight_i][1]) + 7.0
	d.walk = minf(natural, d.walk + 0.25)
	var healed := []
	for inj in d.injuries:
		inj.weeks -= 1
		if inj.weeks <= 0:
			healed.append(inj)
	for inj in healed:
		d.injuries.erase(inj)
		msgs.append("Wyleczone: " + inj.name)
	if d.weeks_banned > 0:
		d.weeks_banned -= 1
	# rywale się rozwijają i walczą między sobą
	for r in d.rivals:
		for k in r.stats:
			r.stats[k] = minf(92, r.stats[k] + 0.03)
	for tier in 3:
		_offscreen_fight(tier)
	# sponsorzy
	_sponsor_offers(msgs)
	d.energy = 100 - (15 if injured() else 0)
	if d.fight.has("opp"):
		d.fight.weeks -= 1
		if injured() and d.fight.weeks <= 0:
			var bad := false
			for inj in d.injuries:
				if inj.weeks >= 2:
					bad = true
			if bad:
				msgs.append("Walka odwołana — kontuzja.")
				news("Walka z %s odwołana (kontuzja)." % rival(d.fight.opp).name)
				d.fight = {}
				d.psyche -= 6
	elif d.offers.is_empty() and d.weeks_banned <= 0:
		_make_offers()
	if d.age >= 37 and d.ending == "":
		d.ending = "emerytura"
	Story.check(self)
	for m in msgs:
		news(m)
	return msgs


func _offscreen_fight(tier: int) -> void:
	var pool := []
	for r in d.rivals:
		if r.tier == tier and r.active and not r.get("champ", false) and (not d.fight.has("opp") or d.fight.opp != r.id):
			pool.append(r)
	if pool.size() < 2 or rng.randf() > 0.6:
		return
	pool.shuffle()
	var a: Dictionary = pool[0]
	var b: Dictionary = pool[1]
	var pa := 0.5 + (_avg(a.stats) - _avg(b.stats)) / 40.0
	var w: Dictionary = a if rng.randf() < clampf(pa, 0.1, 0.9) else b
	var l: Dictionary = b if w == a else a
	var methods := ["KO", "TKO", "PODDANIE", "DECYZJA", "DECYZJA"]
	var m: String = methods[rng.randi() % methods.size()]
	w.rec[0] += 1
	l.rec[1] += 1
	w.hist.push_front("W %s — %s (tydz. %d)" % [l.name, m, d.week])
	l.hist.push_front("P %s — %s (tydz. %d)" % [w.name, m, d.week])
	# awans/spadek rywali
	if w.rec[0] - w.rec[1] > 6 and tier < 2 and rng.randf() < 0.3:
		w.tier += 1
		news("%s \"%s\" awansuje do: %s" % [w.name, w.nick, CData.TIERS[w.tier].org])


func _sponsor_offers(msgs: Array) -> void:
	for sp in CData.SPONSORS:
		if d.pop >= sp.pop and not (sp.id in d.sponsors) and not d.flags.has("sp_" + sp.id):
			d.flags["sp_" + sp.id] = true
			d.sponsors.append(sp.id)
			msgs.append("Nowy sponsor: %s (+%d zł/tydz.)" % [sp.name, sp.pay])


# ------------------------------------------------------------------ walki
func _make_offers() -> void:
	d.offers = []
	if d.ending != "":
		return
	if d.tier >= 3:
		d.offers.append({"opp": d.kruk, "weeks": 6, "title": true})
		return
	var rk := ranking(d.tier)
	var my := 0
	for i in rk.size():
		if rk[i].id == -1:
			my = i
	var cands := []
	for i in rk.size():
		if rk[i].id >= 0 and not rival(rk[i].id).get("champ", false):
			cands.append({"id": rk[i].id, "dist": absi(i - my)})
	cands.sort_custom(func(a, b): return a.dist < b.dist)
	for k in mini(2, cands.size()):
		var rid: int = cands[k].id
		if k == 1 and rng.randf() < 0.5 and cands.size() > 2:
			rid = cands[2].id
		d.offers.append({"opp": rid, "weeks": rng.randi_range(4, 7), "title": false})


func accept_offer(i: int) -> void:
	var o: Dictionary = d.offers[i]
	d.fight = {"opp": o.opp, "weeks": o.weeks, "title": o.title, "tier": 3 if o.title else d.tier}
	d.offers = []
	news("Podpisano walkę: %s \"%s\" za %d tyg." % [rival(o.opp).name, rival(o.opp).nick, o.weeks])


func fight_due() -> bool:
	return d.fight.has("opp") and d.fight.weeks <= 0


func weight_gap() -> float:
	return d.walk - float(CData.WEIGHTS[d.weight_i][1])


func cut_weight(mode: String) -> String:
	## mode: "normal" (zbijanie), "ostre" (sauna), "nie" (nie zrobić wagi — kara)
	var gap := weight_gap()
	var pen := 0.0
	var msg := ""
	match mode:
		"normal":
			pen = maxf(0.0, gap - 2.0) * 2.0
			msg = "Waga zrobiona." if gap <= 2.0 else "Waga zrobiona, ale ciężko (kondycja -%d)." % int(pen)
		"ostre":
			pen = maxf(0.0, gap - 2.0) * 3.2
			if rng.randf() < 0.06 * gap:
				d.health -= 3
			msg = "Sauna i odwodnienie. Kondycja -%d." % int(pen)
		"nie":
			var fine := int(_purse() * 0.25) + 300
			d.money -= fine
			d.psyche -= 6
			d.pop = maxf(0, d.pop - 3)
			msg = "Nie zrobiłeś wagi! Kara %d zł." % fine
	d.fight.cut_penalty = pen
	return msg


func _purse() -> int:
	return CData.TIERS[d.fight.get("tier", d.tier)].purse


func fight_params(difficulty: int) -> Dictionary:
	var opp := rival(d.fight.opp)
	var t: Dictionary = CData.TIERS[d.fight.tier]
	var ost: Dictionary = opp.stats.duplicate()
	return {"stats0": fight_stats(), "stats1": ost, "name0": "%s \"%s\"" % [d.name, d.nick], "name1": "%s \"%s\"" % [opp.name, opp.nick],
		"look0": d.look, "look1": opp.look, "style0": d.style, "style1": opp.style, "diff": difficulty, "rounds": t.rounds,
		"round_seconds": t.secs, "tier": t.arena, "auto": false, "career": true, "seed": rng.randi()}


func apply_result(r: Dictionary) -> Array:
	## Wynik walki gracza (gracz = 0). Zwraca komunikaty.
	var msgs := []
	var opp := rival(d.fight.opp)
	var won: bool = r.winner == 0
	var draw: bool = r.winner == -1
	var tier: int = d.fight.tier
	var t: Dictionary = CData.TIERS[tier]
	var pay: int = t.purse + (t.win if won else 0)
	if d.flags.has("ustawka_now") and not won:
		pay += 6000
	d.money += pay
	d.earned += pay
	msgs.append("Gaża: %d zł" % pay)
	var how := "%s (%s), R%d" % [r.method, r.detail, r.round]
	var dmg: Array = r.dmg[0]
	if won:
		d.record[0] += 1
		d.tier_wins += 1
		d.tier_streak += 1
		d.loss_streak = 0
		d.sp += 2
		d.psyche = minf(100, d.psyche + 12)
		var popg: float = 3.0 + tier * 3.0 + (4.0 if r.method != "DECYZJA" else 0.0)
		d.pop = minf(100, d.pop + popg)
		match r.method:
			"KO", "TKO":
				d.ko_wins += 1
			"PODDANIE":
				d.sub_wins += 1
			_:
				d.dec_wins += 1
		opp.rec[1] += 1
		opp.hist.push_front("P %s — %s" % [d.name, how])
		msgs.append("ZWYCIĘSTWO! +2 pkt umiejętności, popularność +%d" % int(popg))
	elif draw:
		d.record[2] += 1
		d.sp += 1
		opp.rec[2] += 1
		msgs.append("Remis.")
	else:
		d.record[1] += 1
		d.tier_streak = 0
		d.loss_streak += 1
		d.sp += 1
		d.psyche = maxf(0, d.psyche - 14)
		d.pop = maxf(0, d.pop - 2)
		opp.rec[0] += 1
		opp.hist.push_front("W %s — %s" % [d.name, how])
		msgs.append("Porażka. +1 pkt umiejętności. Psychika -14.")
	d.history.push_front({"opp": "%s \"%s\"" % [opp.name, opp.nick], "res": "W" if won else ("R" if draw else "P"), "how": how, "tier": tier, "week": d.week})
	# zdrowie i kontuzje po walce
	var hd: float = dmg[0]
	d.health -= hd / 14.0 + (7.0 if not won and r.method in ["KO", "TKO"] else 0.0)
	if hd > 70 and rng.randf() < 0.5:
		d.injuries.append({"name": "Wstrząśnienie mózgu", "area": "glowa", "weeks": 4, "stats": ["chin"], "blocks": ["sparing"]})
		msgs.append("Wstrząśnienie mózgu — 4 tyg. przerwy od sparingów.")
	elif dmg[2] > 55:
		d.injuries.append({"name": "Stłuczone udo", "area": "noga", "weeks": 2, "stats": ["speed"], "blocks": ["t_kopn"]})
		msgs.append("Stłuczone udo — 2 tyg.")
	elif rng.randf() < 0.08:
		var inj := _new_injury(true)
		msgs.append("Kontuzja: " + inj.name)
	if d.health <= 12 and d.ending == "":
		d.ending = "kontuzja"
	d.walk += 2.5
	d.form = maxf(0, d.form - 10)
	d.flags.erase("ustawka_now")
	# pas / awanse
	if d.fight.get("title", false):
		if won:
			d.belt = true
			opp.erase("champ")
			d.ending = "pas"
			news("NOWY MISTRZ LIGI KOLOSEUM: %s!" % d.name)
		else:
			d.title_losses += 1
			d.tier = 2
			d.tier_wins = 0
			d.tier_streak = 0
			msgs.append("Pas zostaje u rywala. Wracasz do rankingu.")
	else:
		_check_promotion(msgs)
	d.fight = {}
	d.offers = []
	if d.ending == "":
		_make_offers()
	if d.loss_streak >= 4 and d.age >= 30 and d.ending == "":
		d.flags["retire_offer"] = true
	for m in msgs:
		news(m)
	Story.after_fight(self, won, r)
	return msgs


func _check_promotion(msgs: Array) -> void:
	var t: int = d.tier
	if t == 0 and d.tier_wins >= 3:
		_promote(msgs)
	elif t == 1 and (d.tier_wins >= 4 or (d.tier_wins >= 3 and player_rank() <= 3)):
		_promote(msgs)
	elif t == 2 and (d.tier_streak >= 3 or (player_rank() <= 2 and d.tier_wins >= 3)):
		d.tier = 3
		msgs.append("WALKA O PAS! Liga Koloseum daje Ci szansę z mistrzem.")
		news("Ogłoszono walkę o pas z Damianem \"Krukiem\" Wolskim!")
	elif t == 2 and d.loss_streak >= 3:
		d.tier = 1
		d.tier_wins = 0
		msgs.append("Liga Koloseum rozwiązuje kontrakt. Wracasz na lokalne gale.")


func _promote(msgs: Array) -> void:
	d.tier += 1
	d.tier_wins = 0
	d.tier_streak = 0
	var t: Dictionary = CData.TIERS[d.tier]
	msgs.append("AWANS: %s — %s!" % [t.name, t.org])
	news("Kontrakt z organizacją %s!" % t.org)


func buy_perk(id: String) -> String:
	var p: Dictionary = CData.PERKS[id]
	if id in d.perks:
		return "Już masz"
	if p.req != "" and not (p.req in d.perks):
		return "Wymaga: " + CData.PERKS[p.req].name
	if d.sp < p.cost:
		return "Za mało punktów"
	d.sp -= p.cost
	d.perks.append(id)
	return "Odblokowano: " + p.name


func change_club(id: String) -> String:
	for c in CData.CLUBS:
		if c.id == id:
			if d.pop < c.req_pop or d.tier < c.req_tier:
				return "Klub Cię nie przyjmie (popularność %d, szczebel %d)" % [c.req_pop, c.req_tier]
			if d.club == "garaz" and id != "garaz":
				d.loyalty = maxf(0, d.loyalty - 30)
				d.flags["left_zbych"] = true
			if id == "garaz" and d.flags.has("left_zbych"):
				d.loyalty = minf(100, d.loyalty + 15)
			d.club = id
			news("Nowy klub: %s (trener: %s)" % [c.name, c.coach])
			return "Witaj w: " + c.name
	return "?"


func retire() -> void:
	d.ending = "emerytura"


# ------------------------------------------------------------------ zapis
func to_dict() -> Dictionary:
	return d.duplicate(true)


func from_dict(x: Dictionary) -> void:
	d = x.duplicate(true)
	_fix_types(d)
	rng.seed = int(d.get("seed", 1)) + int(d.week)


func _fix_types(x) -> void:
	## JSON zamienia liczby całkowite na float — przywracamy int tam, gdzie to ważne.
	for k in ["week", "age", "money", "energy", "sp", "weight_i", "tier", "tier_wins", "tier_streak", "loss_streak", "kruk", "train_week", "earned", "title_losses", "ko_wins", "sub_wins", "dec_wins", "weeks_banned"]:
		if x.has(k):
			x[k] = int(x[k])
	x.record = x.record.map(func(v): return int(v))
	for r in x.rivals:
		r.id = int(r.id)
		r.tier = int(r.tier)
		r.rec = r.rec.map(func(v): return int(v))
		for lk in ["skin", "hair", "hair_col", "beard", "tattoo", "shorts", "shorts2"]:
			if r.look.has(lk):
				r.look[lk] = int(r.look[lk])
	for lk in ["skin", "hair", "hair_col", "beard", "tattoo", "shorts", "shorts2"]:
		if x.look.has(lk):
			x.look[lk] = int(x.look[lk])
	if x.fight.has("opp"):
		x.fight.opp = int(x.fight.opp)
		x.fight.weeks = int(x.fight.weeks)
		x.fight.tier = int(x.fight.tier)
	for o in x.offers:
		o.opp = int(o.opp)
		o.weeks = int(o.weeks)
	for inj in x.injuries:
		inj.weeks = int(inj.weeks)


func save(path: String) -> bool:
	var f := FileAccess.open(path, FileAccess.WRITE)
	if f == null:
		return false
	f.store_string(JSON.stringify(to_dict()))
	return true


func load_file(path: String) -> bool:
	if not FileAccess.file_exists(path):
		return false
	var txt := FileAccess.get_file_as_string(path)
	var x = JSON.parse_string(txt)
	if typeof(x) != TYPE_DICTIONARY:
		return false
	from_dict(x)
	return true
