extends Node
## Menu główne.

var root: Control
var diff_names := ["Łatwy", "Normalny", "Trudny"]

func _ready() -> void:
	var bd := Backdrop.new()
	add_child(bd)
	var l0 := {"skin": Pal.SKIN3, "hair": 2, "hair_col": Pal.PINK, "beard": 1, "tattoo": 3, "shorts": Pal.TEAL, "shorts2": Pal.BLACK}
	var l1 := {"skin": Pal.SKIN4, "hair": 3, "hair_col": Pal.BLACK, "beard": 3, "tattoo": 3, "shorts": Pal.BLACK, "shorts2": Pal.PINK, "bulk": 1.05}
	bd.setup(3, [l0, l1], [-2.6, 2.6])
	Sfx.music("menu")
	root = U.layer(self)
	var t := Label.new()
	t.text = "DROGA DO PASA"
	t.add_theme_font_override("font", Game.font_big)
	t.add_theme_font_size_override("font_size", Game.FS_BIG * 2)
	t.add_theme_color_override("font_color", Pal.c(Pal.PINK_L))
	t.add_theme_color_override("font_outline_color", Pal.c(Pal.BLACK))
	t.add_theme_constant_override("outline_size", 4)
	t.position = Vector2(0, 26)
	t.size = Vector2(480, 60)
	t.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	root.add_child(t)
	var sub := U.label(root, "kariera zawodnika MMA", Pal.TEAL_L)
	sub.position = Vector2(0, 84)
	sub.size = Vector2(480, 12)
	sub.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	var v := U.panel(root, Rect2(180, 118, 120, 110), Pal.PINK)
	U.button(v, "Nowa kariera", func(): Game.goto("res://scripts/ui/creator.gd"))
	U.button(v, "Kontynuuj", func(): Game.load_career(), Game.has_save())
	U.button(v, "Szybka walka", func():
		Game.fight_params = Game.quick_fight_params(3)
		Game.goto("res://scripts/fight/fight_scene.gd"))
	var db := U.button(v, "", func(): pass)
	db.text = "Poziom: " + diff_names[Game.settings.difficulty]
	db.pressed.connect(func():
		Game.settings.difficulty = (Game.settings.difficulty + 1) % 3
		db.text = "Poziom: " + diff_names[Game.settings.difficulty])
	U.button(v, "Wyjście", func(): get_tree().quit())
	var foot := U.label(root, "Strzałki/pad: wybór  Enter/A: zatwierdź", Pal.NAVY3)
	foot.position = Vector2(0, 256)
	foot.size = Vector2(480, 12)
	foot.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	U.focus_first(v)
