class_name FighterModel
extends Node3D
## Postać zbudowana z brył. Tylko grafika: pozy ustawia widok na podstawie stanu symulacji.
## Model patrzy w +X. Kąty w stopniach, obrót wokół osi Z = wymach w płaszczyźnie walki.

const PX := 4.4 / 270.0  # rozmiar piksela kamery w metrach (dla konturu)

var look := {}
var mats := {}
var j := {}             # stawy
var face := {}          # elementy obrażeń
var cur := {}           # bieżąca poza
var facing := 1.0
var _skin_base := Color()

static func default_look() -> Dictionary:
	return {"skin": Pal.SKIN3, "hair": 1, "hair_col": Pal.INK, "beard": 0, "tattoo": 0,
		"shorts": Pal.PINK, "shorts2": Pal.WHITE, "gloves": Pal.INK, "height": 1.0, "bulk": 1.0}


func build(look_: Dictionary) -> void:
	look = default_look()
	look.merge(look_, true)
	for c in get_children():
		c.queue_free()
	j.clear()
	face.clear()
	_skin_base = Pal.c(look.skin)
	mats.skin = _mat(_skin_base)
	mats.face = _mat(_skin_base)
	mats.shorts = _mat(Pal.c(look.shorts))
	mats.shorts2 = _mat(Pal.c(look.shorts2))
	mats.gloves = _mat(Pal.c(look.gloves))
	mats.hair = _mat(Pal.c(look.hair_col))
	mats.tattoo = _mat(Pal.c(Pal.NAVY1))
	mats.dark = _mat(Pal.c(Pal.BLACK))
	mats.white = _mat(Pal.c(Pal.WHITE))
	mats.blood = _mat(Pal.c(Pal.RED))
	mats.bruise = _mat(Pal.c(Pal.PINK_M))
	mats.swell = _mat(Pal.c(Pal.SKIN2).lerp(Pal.c(Pal.PINK_M), 0.35))
	var h: float = look.height
	var b: float = look.bulk
	var pelvis := _joint("pelvis", self, Vector3(0, 0.95 * h, 0))
	# nogi
	for side in ["l", "r"]:
		var z := -0.1 if side == "l" else 0.1
		var hip := _joint("hip_" + side, pelvis, Vector3(0.0, -0.02, z))
		_capsule(hip, 0.085 * b, 0.48 * h, Vector3(0, -0.22 * h, 0), mats.skin)
		_box(hip, Vector3(0.2 * b, 0.2, 0.19 * b), Vector3(0, -0.06, 0), mats.shorts)
		_box(hip, Vector3(0.205 * b, 0.035, 0.195 * b), Vector3(0, -0.16, 0), mats.shorts2)
		var knee := _joint("knee_" + side, hip, Vector3(0, -0.45 * h, 0))
		_capsule(knee, 0.07 * b, 0.46 * h, Vector3(0, -0.21 * h, 0), mats.skin)
		var foot := _box(knee, Vector3(0.2, 0.06, 0.09), Vector3(0.05, -0.44 * h, 0), mats.skin)
		foot.name = "foot"
	# tułów
	var spine := _joint("spine", pelvis, Vector3(0, 0.02, 0))
	_capsule(spine, 0.16 * b, 0.6 * h, Vector3(0, 0.28 * h, 0), mats.skin, Vector3(1.0, 1.0, 1.25))
	_box(spine, Vector3(0.33 * b, 0.16, 0.42 * b), Vector3(0, 0.0, 0), mats.shorts)
	_box(spine, Vector3(0.335 * b, 0.04, 0.425 * b), Vector3(0, 0.07, 0), mats.shorts2)
	if look.tattoo in [2, 3]:
		_box(spine, Vector3(0.05, 0.16, 0.2), Vector3(0.15 * b, 0.38 * h, 0), mats.tattoo)
	var neck := _joint("neck", spine, Vector3(0, 0.56 * h, 0))
	_capsule(neck, 0.06 * b, 0.14, Vector3(0, 0.04, 0), mats.skin)
	var head := _joint("head", neck, Vector3(0, 0.1, 0))
	_sphere(head, 0.125, Vector3(0.01, 0.12, 0), mats.face, Vector3(1.0, 1.12, 0.95))
	_box(head, Vector3(0.05, 0.05, 0.06), Vector3(0.13, 0.1, 0), mats.face)  # nos
	_box(head, Vector3(0.03, 0.025, 0.05), Vector3(0.115, 0.15, 0.045), mats.dark)  # oko
	_box(head, Vector3(0.03, 0.025, 0.05), Vector3(0.115, 0.15, -0.045), mats.dark)
	_hair(head)
	_beard(head)
	# obrażenia twarzy
	face.swell = _sphere(head, 0.065, Vector3(0.1, 0.16, 0.06), mats.swell)
	face.swell2 = _sphere(head, 0.06, Vector3(0.1, 0.16, -0.06), mats.swell)
	face.cut = _box(head, Vector3(0.04, 0.03, 0.12), Vector3(0.12, 0.21, 0.0), mats.blood)
	face.blood = _box(head, Vector3(0.03, 0.16, 0.04), Vector3(0.135, 0.06, 0.02), mats.blood)
	face.bruise = _box(head, Vector3(0.02, 0.05, 0.05), Vector3(0.115, 0.1, -0.07), mats.bruise)
	for k in face:
		face[k].visible = false
	# ręce
	for side in ["l", "r"]:
		var z := -0.24 * b if side == "l" else 0.24 * b
		var sh := _joint("sh_" + side, spine, Vector3(0.0, 0.5 * h, z))
		_capsule(sh, 0.07 * b, 0.34, Vector3(0, -0.15, 0), mats.skin)
		if look.tattoo in [1, 3] and side == "r":
			_capsule(sh, 0.073 * b, 0.18, Vector3(0, -0.18, 0), mats.tattoo)
		var el := _joint("el_" + side, sh, Vector3(0, -0.3, 0))
		_capsule(el, 0.06 * b, 0.3, Vector3(0, -0.13, 0), mats.skin)
		if look.tattoo in [1, 3] and side == "r":
			_capsule(el, 0.063 * b, 0.16, Vector3(0, -0.08, 0), mats.tattoo)
		_sphere(el, 0.085, Vector3(0, -0.3, 0), mats.gloves, Vector3(1.0, 1.05, 0.9))
	# cień pod postacią
	var sh_m := MeshInstance3D.new()
	var cyl := CylinderMesh.new()
	cyl.top_radius = 0.42
	cyl.bottom_radius = 0.42
	cyl.height = 0.01
	cyl.radial_segments = 12
	sh_m.mesh = cyl
	sh_m.material_override = _mat(Pal.c(Pal.BLACK), true)
	sh_m.position = Vector3(0, 0.012, 0)
	sh_m.scale = Vector3(1.0, 1.0, 0.45)
	sh_m.name = "shadow"
	add_child(sh_m)
	j.shadow = sh_m
	cur = Poses.get_pose("guard")
	apply_pose(cur)


func _hair(head: Node3D) -> void:
	match int(look.hair):
		1:  # krótko ścięte
			_sphere(head, 0.13, Vector3(-0.01, 0.17, 0), mats.hair, Vector3(1.0, 0.75, 0.98))
		2:  # irokez
			_box(head, Vector3(0.24, 0.09, 0.05), Vector3(-0.02, 0.27, 0), mats.hair)
		3:  # kok
			_sphere(head, 0.13, Vector3(-0.01, 0.17, 0), mats.hair, Vector3(1.0, 0.75, 0.98))
			_sphere(head, 0.06, Vector3(-0.1, 0.29, 0), mats.hair)
		4:  # afro
			_sphere(head, 0.19, Vector3(-0.03, 0.2, 0), mats.hair)
		5:  # długie, kucyk
			_sphere(head, 0.135, Vector3(-0.015, 0.165, 0), mats.hair, Vector3(1.0, 0.8, 1.0))
			_capsule(head, 0.045, 0.26, Vector3(-0.15, 0.05, 0), mats.hair)
		6:  # płaski "flat-top"
			_box(head, Vector3(0.22, 0.12, 0.22), Vector3(-0.01, 0.26, 0), mats.hair)
		_:  # łysy
			pass


func _beard(head: Node3D) -> void:
	match int(look.beard):
		1:  # zarost
			_box(head, Vector3(0.12, 0.06, 0.2), Vector3(0.06, 0.04, 0), _mat(Pal.c(look.skin).darkened(0.35)))
		2:  # pełna broda
			_sphere(head, 0.1, Vector3(0.06, 0.03, 0), mats.hair, Vector3(1.0, 0.9, 1.15))
		3:  # bródka
			_box(head, Vector3(0.06, 0.09, 0.07), Vector3(0.1, 0.0, 0), mats.hair)


func _mat(c: Color, transparent := false) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_color = c
	m.diffuse_mode = BaseMaterial3D.DIFFUSE_TOON
	m.specular_mode = BaseMaterial3D.SPECULAR_DISABLED
	m.roughness = 1.0
	if transparent:
		m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		m.albedo_color.a = 0.55
	else:
		m.next_pass = Outline.material()
	return m


func _joint(n: String, parent: Node3D, pos: Vector3) -> Node3D:
	var nd := Node3D.new()
	nd.name = n
	nd.position = pos
	parent.add_child(nd)
	j[n] = nd
	return nd


func _mi(parent: Node3D, mesh: Mesh, pos: Vector3, m: Material, sc := Vector3.ONE) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	mi.mesh = mesh
	mi.position = pos
	mi.scale = sc
	mi.material_override = m
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	parent.add_child(mi)
	return mi


func _capsule(parent: Node3D, r: float, hgt: float, pos: Vector3, m: Material, sc := Vector3.ONE) -> MeshInstance3D:
	var c := CapsuleMesh.new()
	c.radius = r
	c.height = maxf(hgt, r * 2.0 + 0.01)
	c.radial_segments = 10
	c.rings = 3
	return _mi(parent, c, pos, m, sc)


func _sphere(parent: Node3D, r: float, pos: Vector3, m: Material, sc := Vector3.ONE) -> MeshInstance3D:
	var s := SphereMesh.new()
	s.radius = r
	s.height = r * 2.0
	s.radial_segments = 12
	s.rings = 6
	return _mi(parent, s, pos, m, sc)


func _box(parent: Node3D, size: Vector3, pos: Vector3, m: Material) -> MeshInstance3D:
	var bx := BoxMesh.new()
	bx.size = size
	return _mi(parent, bx, pos, m)


# ------------------------------------------------------------------ pozy
func apply_pose(p: Dictionary) -> void:
	cur = p
	var h: float = look.get("height", 1.0)
	j.pelvis.position = Vector3(p.get("px", 0.0), 0.95 * h + p.get("py", 0.0), 0.0)
	j.pelvis.rotation_degrees = Vector3(0, 0, p.get("rot", 0.0))
	j.spine.rotation_degrees = Vector3(p.get("tw", 0.0), p.get("tw_y", 0.0), p.get("lean", 0.0))
	j.head.rotation_degrees = Vector3(0, 0, p.get("head", 0.0))
	for k in ["sh_l", "el_l", "sh_r", "el_r", "hip_l", "knee_l", "hip_r", "knee_r"]:
		var v = p.get(k, 0.0)
		if v is Vector3:
			j[k].rotation_degrees = v
		else:
			j[k].rotation_degrees = Vector3(0, 0, v)
	j.shadow.position.x = p.get("px", 0.0)


func set_damage(head_dmg: float, ground: bool) -> void:
	face.bruise.visible = head_dmg > 18.0
	face.swell.visible = head_dmg > 35.0
	face.cut.visible = head_dmg > 50.0
	face.swell2.visible = head_dmg > 62.0
	face.blood.visible = head_dmg > 70.0
	var t := clampf(head_dmg / 140.0, 0.0, 0.6)
	mats.face.albedo_color = _skin_base.lerp(Pal.c(Pal.PINK_M), t * 0.6)
	j.shadow.visible = not ground


func set_facing(dir: float) -> void:
	facing = dir
	rotation_degrees.y = 0.0 if dir > 0 else 180.0
