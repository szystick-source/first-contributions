extends SceneTree
## Kryterium 3: 1000 walk AI; wyraźnie lepszy (+12 do wszystkich statystyk) ma wygrywać 65–85%.
func _init() -> void:
	var n := 1000
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--n="):
			n = int(a.substr(4))
	var rng := RandomNumberGenerator.new()
	rng.seed = 20261225
	var better := 0
	var draws := 0
	var methods := {"KO": 0, "TKO": 0, "PODDANIE": 0, "DECYZJA": 0}
	var by_style := {}
	var t0 := Time.get_ticks_msec()
	var rounds_sum := 0
	for i in n:
		var styles := FightAI.STYLE_NAMES
		var st0: String = styles[rng.randi() % 4]
		var st1: String = styles[rng.randi() % 4]
		var base := rng.randf_range(40, 70)
		var s0 := SimRunner.style_bias(SimRunner.random_stats(rng, base + 12.0, 6.0), st0)
		var s1 := SimRunner.style_bias(SimRunner.random_stats(rng, base, 6.0), st1)
		var swap := i % 2 == 1
		var r: Dictionary
		if swap:
			r = SimRunner.run(s1, s0, st1, st0, 3, i + 1)
		else:
			r = SimRunner.run(s0, s1, st0, st1, 3, i + 1)
		var bw := 1 if swap else 0
		if r.winner == bw:
			better += 1
			by_style[st0] = by_style.get(st0, 0) + 1
		elif r.winner == -1:
			draws += 1
		methods[r.method] = methods.get(r.method, 0) + 1
		rounds_sum += r.round
	var pct := 100.0 * better / n
	print("WALK: %d  czas: %d ms" % [n, Time.get_ticks_msec() - t0])
	print("Lepszy wygrał: %d (%.1f%%), remisy: %d" % [better, pct, draws])
	for m in methods:
		print("  %-9s %4d (%.1f%%)" % [m, methods[m], 100.0 * methods[m] / n])
	print("Śr. runda zakończenia: %.2f" % (float(rounds_sum) / n))
	print("Wygrane lepszego wg stylu: ", by_style)
	var ok := pct >= 65.0 and pct <= 85.0
	for m in methods:
		if 100.0 * methods[m] / n < 8.0 and m != "TKO":
			ok = false
	print("BALANCE_RESULT: ", "PASS" if ok else "FAIL")
	quit(0 if ok else 1)
