extends Node
## Po walce: wynik, gaża, konsekwencje.

func _ready() -> void:
	var c: Career = Game.career
	var r: Dictionary = Game.last_result
	var msgs := c.apply_result(r)
	Game.save_career()
	var bd := Backdrop.new()
	add_child(bd)
	bd.setup(c.d.history[0].tier if c.d.history.size() > 0 else 0, [c.d.look], [0.0])
	var root := U.layer(self)
	var won: bool = r.winner == 0
	var v := U.panel(root, Rect2(100, 40, 280, 190), Pal.PINK if won else Pal.NAVY3)
	U.title(v, "ZWYCIĘSTWO!" if won else ("REMIS" if r.winner == -1 else "PORAŻKA"), Pal.AMBER_L if won else Pal.GREY_L)
	U.label(v, "%s (%s), runda %d" % [r.method, r.detail, r.round], Pal.WHITE)
	for m in msgs:
		U.label(v, m, Pal.TEAL_L)
	U.label(v, "Rekord: %d-%d-%d" % c.d.record, Pal.GREY_L)
	U.button(v, ">> Dalej", func(): Game.goto("res://scripts/ui/hub.gd"))
	U.focus_first(v)
	Sfx.music("hub")
	if Game.autopilot:
		print("AUTO walka: tydz. %d %s %s R%d rekord %s szczebel %d" % [c.d.week, "W" if won else "P", r.method, r.round, str(c.d.record), c.d.tier])
		get_tree().create_timer(0.1).timeout.connect(func(): Game.goto("res://scripts/ui/hub.gd"))
