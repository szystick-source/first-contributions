extends Node
## Kreator zawodnika: wygląd, pseudonim, waga, styl bazowy.

var bd: Backdrop
var look := FighterModel.default_look()
var weight_i := 2
var style_i := 0
var name_e: LineEdit
var nick_e: LineEdit
const HAIR := ["Łysy", "Krótkie", "Irokez", "Kok", "Afro", "Kucyk", "Flat-top"]
const BEARD := ["Brak", "Zarost", "Broda", "Bródka"]
const TAT := ["Brak", "Rękaw", "Klatka", "Rękaw + klatka"]
const SKINS := [Pal.SKIN4, Pal.SKIN3, Pal.SKIN2, Pal.SKIN1, Pal.SKIN0]
const HCOL := [Pal.BLACK, Pal.BROWN_D, Pal.BROWN, Pal.AMBER, Pal.CREAM, Pal.PINK, Pal.TEAL, Pal.RED, Pal.WHITE]
const SCOL := [Pal.PINK, Pal.TEAL, Pal.AMBER, Pal.RED, Pal.BLUE, Pal.WHITE, Pal.BLACK, Pal.TEAL_D, Pal.CREAM]
const BULK := [0.92, 1.0, 1.1]

func _ready() -> void:
	bd = Backdrop.new()
	add_child(bd)
	look.hair = 1
	look.shorts = Pal.PINK
	bd.setup(0, [look], [-1.6], 0.0)
	var root := U.layer(self)
	var v := U.panel(root, Rect2(238, 6, 236, 258), Pal.TEAL)
	U.title(v, "Nowy zawodnik")
	var h1 := HBoxContainer.new()
	v.add_child(h1)
	U.label(h1, "Imię i nazwisko:").custom_minimum_size = Vector2(80, 0)
	name_e = LineEdit.new()
	name_e.text = "Kacper Nowak"
	name_e.custom_minimum_size = Vector2(140, 14)
	name_e.add_theme_font_size_override("font_size", Game.FS)
	h1.add_child(name_e)
	var h2 := HBoxContainer.new()
	v.add_child(h2)
	U.label(h2, "Pseudonim:").custom_minimum_size = Vector2(80, 0)
	nick_e = LineEdit.new()
	nick_e.text = "Żbik"
	nick_e.custom_minimum_size = Vector2(140, 14)
	nick_e.add_theme_font_size_override("font_size", Game.FS)
	h2.add_child(nick_e)
	_cycle(v, func(): return "Waga: %s (%d kg)" % CData.WEIGHTS[weight_i], func(): weight_i = (weight_i + 1) % CData.WEIGHTS.size())
	_cycle(v, func(): return "Styl bazowy: " + CData.STYLE_NAMES[CData.STYLES[style_i]], func(): style_i = (style_i + 1) % 4)
	_cycle(v, func(): return "Skóra: %d" % (SKINS.find(look.skin) + 1), func(): look.skin = SKINS[(SKINS.find(look.skin) + 1) % SKINS.size()])
	_cycle(v, func(): return "Fryzura: " + HAIR[look.hair], func(): look.hair = (look.hair + 1) % HAIR.size())
	_cycle(v, func(): return "Kolor włosów: %d" % (HCOL.find(look.hair_col) + 1), func(): look.hair_col = HCOL[(HCOL.find(look.hair_col) + 1) % HCOL.size()])
	_cycle(v, func(): return "Zarost: " + BEARD[look.beard], func(): look.beard = (look.beard + 1) % BEARD.size())
	_cycle(v, func(): return "Tatuaże: " + TAT[look.tattoo], func(): look.tattoo = (look.tattoo + 1) % TAT.size())
	_cycle(v, func(): return "Spodenki: %d" % (SCOL.find(look.shorts) + 1), func(): look.shorts = SCOL[(SCOL.find(look.shorts) + 1) % SCOL.size()])
	_cycle(v, func(): return "Lamówka: %d" % (SCOL.find(look.shorts2) + 1), func(): look.shorts2 = SCOL[(SCOL.find(look.shorts2) + 1) % SCOL.size()])
	_cycle(v, func(): return "Budowa: " + ["Smukła", "Atletyczna", "Masywna"][BULK.find(look.bulk) if BULK.has(look.bulk) else 1], func(): look.bulk = BULK[((BULK.find(look.bulk) if BULK.has(look.bulk) else 1) + 1) % 3])
	U.label(v, _style_desc(), Pal.GREY).name = "desc"
	U.button(v, ">> ROZPOCZNIJ KARIERĘ", func(): _start())
	U.button(v, "<< Wróć", func(): Game.goto("res://scripts/ui/main_menu.gd"))
	U.focus_first(v)
	if Game.autopilot:
		_start.call_deferred()

func _style_desc() -> String:
	return {"boks": "Boks: mocne i szybkie ręce, słabe kopnięcia i parter.", "zapasy": "Zapasy: obalenia i kontrola, kondycja.",
		"bjj": "BJJ: poddania i gra w parterze, słabsza stójka.", "muay thai": "Muay thai: kopnięcia, kolana, klincz."}[CData.STYLES[style_i]]

func _cycle(v: Node, txt: Callable, next: Callable) -> void:
	var b := U.button(v, txt.call(), func(): pass)
	b.pressed.connect(func():
		next.call()
		b.text = txt.call()
		bd.rebuild_model(0, look)
		var dl = v.get_node_or_null("desc")
		if dl:
			dl.text = _style_desc())

func _start() -> void:
	var nm := name_e.text.strip_edges()
	var nk := nick_e.text.strip_edges()
	Game.new_career(nm if nm != "" else "Kacper Nowak", nk if nk != "" else "Żbik", weight_i, CData.STYLES[style_i], look)
