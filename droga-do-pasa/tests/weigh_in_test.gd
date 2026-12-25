extends Node
## Test interfejsu ważenia: tydzień walki z nadwagą -> klik "Zbijaj wagę normalnie"
## -> musi pojawić się "WCHODZĘ DO KLATKI" -> klik -> musi wystartować walka.

var step := 0
var hub: Node


func _ready() -> void:
	var c := Career.new()
	c.create("Test", "Waga", 2, "boks", {"skin": Pal.SKIN2, "hair": 1, "hair_col": Pal.BLACK, "beard": 0, "tattoo": 0, "shorts": Pal.PINK, "shorts2": Pal.BLACK}, 3)
	c.d.pending = ""
	if c.d.offers.is_empty():
		c.end_week()
		c.d.pending = ""
	c.accept_offer(0)
	c.d.fight.weeks = 0
	c.d.walk = float(CData.WEIGHTS[c.d.weight_i][1]) + 5.0
	Game.career = c
	Game.goto("res://scripts/ui/hub.gd")


func _btn(txt: String) -> Button:
	for b in get_tree().root.find_children("*", "Button", true, false):
		if (b as Button).text.contains(txt) and b.is_visible_in_tree() and not b.disabled:
			return b
	return null


func _process(_d: float) -> void:
	step += 1
	if step == 20:
		var b := _btn("Zbijaj wagę normalnie")
		print("WEIGH krok 1: przycisk zbijania ", "jest" if b else "BRAK")
		if not b:
			_end(false)
			return
		b.pressed.emit()
	elif step == 40:
		var b := _btn("WCHODZĘ DO KLATKI")
		print("WEIGH krok 2: przycisk wejścia do klatki ", "jest" if b else "BRAK")
		if not b:
			_end(false)
			return
		b.pressed.emit()
	elif step == 80:
		var fs := get_tree().root.find_children("*", "", true, false).filter(func(n): return n.get_script() != null and n.get_script().resource_path.ends_with("fight_scene.gd"))
		print("WEIGH krok 3: walka ", "wystartowała" if fs.size() > 0 else "NIE wystartowała")
		_end(fs.size() > 0)


func _end(ok: bool) -> void:
	print("WEIGH_RESULT: ", "PASS" if ok else "FAIL")
	set_process(false)
	Game.quit_game()
