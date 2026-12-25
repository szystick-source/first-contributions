extends Node
## Podsumowanie kariery.

func _ready() -> void:
	var c: Career = Game.career
	var d := c.d
	var bd := Backdrop.new()
	add_child(bd)
	bd.setup(3 if d.belt else 1, [d.look], [-2.8])
	var root := U.layer(self)
	var v := U.panel(root, Rect2(150, 8, 324, 254), Pal.AMBER if d.belt else Pal.NAVY3)
	var title: String = {"pas": "MISTRZ LIGI KOLOSEUM!", "emerytura": "KONIEC KARIERY — EMERYTURA", "kontuzja": "KONIEC KARIERY — KONTUZJA"}.get(d.ending, "KONIEC")
	U.title(v, title, Pal.AMBER_L if d.belt else Pal.PINK_L)
	U.label(v, "%s \"%s\" — %d lat, %d tygodni kariery" % [d.name, d.nick, d.age, d.week], Pal.WHITE)
	U.label(v, "Rekord: %d-%d-%d   KO: %d  Poddania: %d  Decyzje: %d" % [d.record[0], d.record[1], d.record[2], d.ko_wins, d.sub_wins, d.dec_wins], Pal.GREY_L)
	U.label(v, "Zarobione: %d zł   Popularność: %d   Zdrowie: %d" % [d.earned, int(d.pop), int(d.health)], Pal.GREY_L)
	var epi := ""
	if d.belt:
		epi = "Pas Ligi Koloseum jest Twój. Kruk po latach przyznaje: „Zasłużyłeś.”"
	elif d.ending == "kontuzja":
		epi = "Ciało powiedziało dość. Lekarze zakazali dalszych walk."
	else:
		epi = "Zdejmujesz rękawice. Czas na nowy rozdział."
	epi += " " + ("Zbych płacze ze wzruszenia w narożniku." if d.loyalty >= 50 else "Zbych ogląda Twoje walki w telewizji, sam, w garażu.")
	epi += " " + ("Rodzina jest z Ciebie dumna." if d.family >= 45 else "Z rodziną nie rozmawiasz od miesięcy.")
	if d.flags.has("ustawka"):
		epi += " Cień ustawionej walki ciągnie się za Tobą."
	U.label(v, epi, Pal.TEAL_L)
	U.label(v, "— Ostatnie walki —", Pal.AMBER)
	for h in d.history.slice(0, 6):
		U.label(v, "%s  %s — %s" % [h.res, h.opp, h.how], Pal.GREY if h.res != "W" else Pal.GREY_L)
	U.button(v, ">> Menu główne", func():
		DirAccess.remove_absolute(ProjectSettings.globalize_path(Game.SAVE_PATH))
		Game.goto("res://scripts/ui/main_menu.gd"))
	U.focus_first(v)
	Sfx.music("menu")
	if Game.autopilot:
		print("AUTOCAREER_END ", d.ending, " tydz. ", d.week, " rekord ", d.record, " walk ", d.history.size())
		print("AUTOCAREER_RESULT: PASS")
		get_tree().create_timer(0.5).timeout.connect(func(): get_tree().quit())
