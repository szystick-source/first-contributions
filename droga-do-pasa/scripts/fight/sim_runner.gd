class_name SimRunner
extends RefCounted
## Szybka symulacja walki AI vs AI (bez grafiki) — używana w testach i w karierze (walki innych zawodników).

static func random_stats(rng: RandomNumberGenerator, base: float, spread := 8.0) -> Dictionary:
	var s := {}
	for k in ["striking", "power", "kicks", "wrestling", "bjj", "cardio", "chin", "defense", "speed"]:
		s[k] = clampf(base + rng.randf_range(-spread, spread), 5, 99)
	return s

static func style_bias(stats: Dictionary, style: String) -> Dictionary:
	var s := stats.duplicate()
	var add := {"boks": ["striking", "power"], "zapasy": ["wrestling", "cardio"], "bjj": ["bjj", "wrestling"], "muay thai": ["kicks", "striking"]}
	var sub := {"boks": ["kicks", "bjj"], "zapasy": ["kicks", "striking"], "bjj": ["striking", "power"], "muay thai": ["bjj", "wrestling"]}
	for k in add.get(style, []):
		s[k] = clampf(s[k] + 12, 5, 99)
	for k in sub.get(style, []):
		s[k] = clampf(s[k] - 10, 5, 99)
	return s

static func run(s0: Dictionary, s1: Dictionary, st0: String, st1: String, rounds := 3, seed_ := 1, diff0 := 1, diff1 := 1, secs := 90) -> Dictionary:
	var sim := FightSim.new()
	sim.setup(s0, s1, "A", "B", rounds, seed_, secs)
	var ai0 := FightAI.new(0, diff0, st0, seed_ * 7 + 1)
	var ai1 := FightAI.new(1, diff1, st1, seed_ * 13 + 5)
	var guard := 0
	while not sim.is_over() and guard < 200000:
		guard += 1
		if sim.phase == FightSim.P.ROUND_OVER:
			sim.next_round()
		var i0 := ai0.decide(sim)
		var i1 := ai1.decide(sim)
		sim.step(i0, i1)
		ai0.observe(sim)
		ai1.observe(sim)
	return sim.result()
