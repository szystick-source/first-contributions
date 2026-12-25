extends SceneTree
## Kryterium 2 i 5: automatyczne przejście całych karier (logika + walki w symulacji) z zapisem/odczytem po drodze.
func _init() -> void:
	var n := 20
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--n="):
			n = int(a.substr(4))
	var endings := {}
	var ok := true
	var save_ok := 0
	var t0 := Time.get_ticks_msec()
	var fights := 0
	var weeks_sum := 0
	for i in n:
		var rng := RandomNumberGenerator.new()
		rng.seed = 1000 + i
		var c := Career.new()
		c.create("Test %d" % i, "Auto", i % 7, CData.STYLES[i % 4], {}, 777 + i)
		var guard := 0
		while c.d.ending == "" and guard < 900:
			guard += 1
			AutoPlayer.plan_week(c, rng)
			if c.d.ending != "":
				break
			if c.fight_due():
				var r := AutoPlayer.play_fight(c, rng)
				c.apply_result(r)
				fights += 1
				continue
			c.end_week()
			# co 25 tygodni: zapis -> odczyt -> porównanie
			if c.d.week % 25 == 0:
				var path := "user://test_save_%d.json" % i
				var before := JSON.stringify(c.to_dict())
				c.save(path)
				var c2 := Career.new()
				if not c2.load_file(path):
					ok = false
					printerr("LOAD FAIL")
				var after := JSON.stringify(c2.to_dict())
				if before != after:
					ok = false
					printerr("SAVE MISMATCH week ", c.d.week)
				else:
					save_ok += 1
				c = c2
		if c.d.ending == "":
			ok = false
			printerr("Kariera %d nie zakończyła się (tydz. %d)" % [i, c.d.week])
		endings[c.d.ending] = endings.get(c.d.ending, 0) + 1
		weeks_sum += c.d.week
		print("kariera %2d: %-9s tydz.%3d wiek %d rekord %d-%d-%d szczebel %d pas=%s pieniądze %d" % [i, c.d.ending, c.d.week, c.d.age, c.d.record[0], c.d.record[1], c.d.record[2], c.d.tier, c.d.belt, c.d.money])
	print("ZAKOŃCZENIA: ", endings, "  walk: ", fights, "  śr. tygodni: ", weeks_sum / n, "  zapisy OK: ", save_ok, "  czas: ", Time.get_ticks_msec() - t0, " ms")
	print("CAREER_RESULT: ", "PASS" if ok else "FAIL")
	quit(0 if ok else 1)
