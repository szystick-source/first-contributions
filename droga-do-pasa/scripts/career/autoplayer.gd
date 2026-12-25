class_name AutoPlayer
extends RefCounted
## Prosta „polityka” gracza do testów: planuje tydzień, odpowiada na wydarzenia, przyjmuje walki.

static func plan_week(c: Career, rng: RandomNumberGenerator) -> void:
	var d := c.d
	if d.pending != "":
		var ev := Story.current(c)
		var n: int = ev.choices.size()
		var pick := rng.randi() % n
		if d.pending == "mama_po_ko" or d.pending == "emerytura":
			pick = 0 if rng.randf() < 0.85 else pick
		Story.choose(c, pick)
	if d.ending != "":
		return
	if d.offers.size() > 0 and not d.fight.has("opp"):
		c.accept_offer(rng.randi() % d.offers.size())
	# perki
	for id in CData.PERKS:
		c.buy_perk(id)
	if d.tier >= 2 and d.pop >= 40 and d.club == "garaz" and rng.randf() < 0.1:
		c.change_club("neon")
	var guard := 0
	while d.energy >= 10 and guard < 12:
		guard += 1
		var act := ""
		if d.money < 300:
			act = "praca"
		elif d.psyche < 40:
			act = "odpoczynek" if rng.randf() < 0.5 else "rodzina"
		elif d.fight.has("opp") and d.fight.weeks <= 2 and c.weight_gap() > 2.0:
			act = "dieta"
		elif d.family < 35:
			act = "rodzina"
		elif rng.randf() < 0.12:
			act = "media"
		else:
			var opts := ["t_boks", "t_kopn", "t_zap", "t_bjj", "t_kond", "sparing"]
			act = opts[rng.randi() % opts.size()]
		var r := c.do_activity(act)
		if r == "Za mało energii" or r.begins_with("Kontuzja"):
			if c.do_activity("odpoczynek") != "":
				break


static func play_fight(c: Career, rng: RandomNumberGenerator, diff := 1) -> Dictionary:
	c.cut_weight("normal" if c.weight_gap() < 6 else "ostre")
	var p := c.fight_params(diff)
	var r := SimRunner.run(p.stats0, p.stats1, p.style0, p.style1, p.rounds, rng.randi() % 100000 + 1, 1, diff, p.round_seconds)
	return r
