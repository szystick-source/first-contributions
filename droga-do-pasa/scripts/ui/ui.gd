class_name U
extends RefCounted
## Pomocnicze funkcje budowania pikselowego UI (480x270).

static func layer(parent: Node, z := 5) -> Control:
	var cl := CanvasLayer.new()
	cl.layer = z
	parent.add_child(cl)
	var root := Control.new()
	root.set_anchors_preset(Control.PRESET_FULL_RECT)
	cl.add_child(root)
	return root

static func panel(parent: Control, r: Rect2, border := Pal.NAVY3, bg := Pal.INK) -> VBoxContainer:
	var p := PanelContainer.new()
	p.position = r.position
	p.size = r.size
	var sb := StyleBoxFlat.new()
	sb.bg_color = Pal.c(bg)
	sb.border_color = Pal.c(border)
	sb.set_border_width_all(1)
	sb.set_content_margin_all(3)
	p.add_theme_stylebox_override("panel", sb)
	parent.add_child(p)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 1)
	p.add_child(v)
	return v

static func label(parent: Node, t: String, col := Pal.GREY_L, big := false) -> Label:
	var l := Label.new()
	l.text = t
	l.add_theme_color_override("font_color", Pal.c(col))
	if big:
		l.add_theme_font_override("font", Game.font_big)
		l.add_theme_font_size_override("font_size", Game.FS_BIG)
	else:
		l.add_theme_font_size_override("font_size", Game.FS)
	l.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	l.add_theme_constant_override("line_spacing", 0)
	parent.add_child(l)
	return l

static func title(parent: Node, t: String, col := Pal.AMBER_L) -> Label:
	return label(parent, t, col, true)

static func button(parent: Node, t: String, cb: Callable, enabled := true) -> Button:
	var b := Button.new()
	b.text = t
	b.disabled = not enabled
	b.focus_mode = Control.FOCUS_ALL
	b.alignment = HORIZONTAL_ALIGNMENT_LEFT
	b.add_theme_font_size_override("font_size", Game.FS)
	b.custom_minimum_size = Vector2(0, 13)
	b.pressed.connect(func():
		Sfx.play("click")
		cb.call())
	parent.add_child(b)
	return b

static func bar(parent: Node, name: String, v: float, mx: float, col := Pal.TEAL, txt := "") -> void:
	var h := HBoxContainer.new()
	parent.add_child(h)
	var l := Label.new()
	l.text = name
	l.custom_minimum_size = Vector2(52, 0)
	l.add_theme_font_size_override("font_size", Game.FS)
	l.add_theme_color_override("font_color", Pal.c(Pal.GREY))
	h.add_child(l)
	var c := ColorRect.new()
	c.custom_minimum_size = Vector2(60, 5)
	c.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	c.color = Pal.c(Pal.BLACK)
	h.add_child(c)
	var f := ColorRect.new()
	f.color = Pal.c(col)
	f.size = Vector2(roundf(60.0 * clampf(v / mx, 0, 1)), 5)
	c.add_child(f)
	var vl := Label.new()
	vl.text = txt if txt != "" else str(int(v))
	vl.add_theme_font_size_override("font_size", Game.FS)
	vl.add_theme_color_override("font_color", Pal.c(Pal.GREY_L))
	h.add_child(vl)

static func clear(n: Node) -> void:
	for c in n.get_children():
		c.queue_free()

static func focus_first(n: Node) -> void:
	for c in n.find_children("*", "Button", true, false):
		if not c.disabled and c.is_visible_in_tree():
			c.grab_focus()
			return
