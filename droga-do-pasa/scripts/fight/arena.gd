class_name Arena
extends Node3D
## Klatka, reflektory, dym, tłum i flesze. `tier` 0 amator (sala gimnastyczna) .. 3 walka o pas.

var tier := 2
var flashes: Array = []
var crowd: MultiMeshInstance3D
var _rng := RandomNumberGenerator.new()
var _t := 0.0
var _frame := 0
var flash_boost := 0.0
var spots: Array = []


func build(tier_: int) -> void:
	tier = tier_
	_rng.seed = 7
	_environment()
	_floor()
	_cage()
	_stands()
	_lights()
	_smoke()


func _m(c: Color, unshaded := false) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_color = c
	m.diffuse_mode = BaseMaterial3D.DIFFUSE_TOON
	m.specular_mode = BaseMaterial3D.SPECULAR_DISABLED
	if unshaded:
		m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	return m


func _add(mesh: Mesh, pos: Vector3, m: Material, rot := Vector3.ZERO, sc := Vector3.ONE) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	mi.mesh = mesh
	mi.position = pos
	mi.rotation_degrees = rot
	mi.scale = sc
	mi.material_override = m
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(mi)
	return mi


func _environment() -> void:
	var we := WorldEnvironment.new()
	var env := Environment.new()
	env.background_mode = Environment.BG_COLOR
	env.background_color = Pal.c(Pal.BLACK)
	env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.ambient_light_color = Pal.c(Pal.NAVY2)
	env.ambient_light_energy = 0.9
	env.tonemap_mode = Environment.TONE_MAPPER_LINEAR
	we.environment = env
	add_child(we)


func _floor() -> void:
	var pl := PlaneMesh.new()
	pl.size = Vector2(40, 30)
	_add(pl, Vector3(0, -0.02, 0), _m(Pal.c(Pal.INK)))
	# podest klatki
	var base := CylinderMesh.new()
	base.top_radius = 5.0
	base.bottom_radius = 5.1
	base.height = 0.5
	base.radial_segments = 8
	_add(base, Vector3(0, -0.27, 0), _m(Pal.c(Pal.NAVY1)), Vector3(0, 22.5, 0))
	var canvas := CylinderMesh.new()
	canvas.top_radius = 4.8
	canvas.bottom_radius = 4.8
	canvas.height = 0.04
	canvas.radial_segments = 8
	var canvas_col: Color = [Pal.c(Pal.NAVY3), Pal.c(Pal.BLUE), Pal.c(Pal.BLUE), Pal.c(Pal.BLUE_L)][tier]
	_add(canvas, Vector3(0, -0.02, 0), _m(canvas_col), Vector3(0, 22.5, 0))
	# fikcyjne logo na macie: dwa pierścienie i romb
	var ring_cols := [Pal.TEAL, Pal.PINK]
	for i in 2:
		var tor := TorusMesh.new()
		tor.inner_radius = 1.25 + i * 0.35
		tor.outer_radius = 1.38 + i * 0.35
		tor.rings = 24
		tor.ring_segments = 4
		_add(tor, Vector3(0, 0.0, 0), _m(Pal.c(ring_cols[i])), Vector3.ZERO, Vector3(1, 0.05, 1))
	var dia := BoxMesh.new()
	dia.size = Vector3(0.9, 0.01, 0.9)
	_add(dia, Vector3(0, 0.005, 0), _m(Pal.c(Pal.AMBER)), Vector3(0, 45, 0), Vector3(1, 1, 0.6))


func _cage() -> void:
	var post_m := _m(Pal.c(Pal.BLACK))
	var pad_m := _m(Pal.c(Pal.PINK) if tier >= 2 else Pal.c(Pal.NAVY3))
	var fence := ShaderMaterial.new()
	var sh := Shader.new()
	sh.code = """
shader_type spatial;
render_mode unshaded, cull_disabled;
uniform vec4 col : source_color;
void fragment() {
	vec2 g = UV * vec2(60.0, 28.0);
	vec2 a = abs(fract(vec2(g.x + g.y, g.x - g.y) * 0.5) - 0.5);
	float line = step(min(a.x, a.y), 0.07);
	if (line < 0.5) { discard; }
	ALBEDO = col.rgb;
}
"""
	fence.shader = sh
	fence.set_shader_parameter("col", Pal.c(Pal.NAVY3))
	var r := 4.9
	for i in 8:
		var ang := deg_to_rad(22.5 + i * 45.0)
		var p := Vector3(cos(ang) * r, 0, sin(ang) * r)
		var post := CylinderMesh.new()
		post.top_radius = 0.07
		post.bottom_radius = 0.07
		post.height = 1.9
		post.radial_segments = 6
		if p.z < 1.0:
			_add(post, p + Vector3(0, 0.95, 0), post_m)
			var pad := CylinderMesh.new()
			pad.top_radius = 0.12
			pad.bottom_radius = 0.12
			pad.height = 0.9
			pad.radial_segments = 6
			_add(pad, p + Vector3(0, 1.1, 0), pad_m)
	# panele siatki (tylko tylna połowa, żeby nie zasłaniać walki)
	for i in 8:
		var a0 := deg_to_rad(22.5 + i * 45.0)
		var a1 := deg_to_rad(22.5 + (i + 1) * 45.0)
		var p0 := Vector3(cos(a0) * r, 0, sin(a0) * r)
		var p1 := Vector3(cos(a1) * r, 0, sin(a1) * r)
		var mid := (p0 + p1) * 0.5
		if mid.z > -0.5:
			continue
		var q := QuadMesh.new()
		q.size = Vector2(p0.distance_to(p1), 1.8)
		var mi := _add(q, mid + Vector3(0, 0.95, 0), fence)
		mi.look_at_from_position(mid + Vector3(0, 0.95, 0), Vector3(0, 0.95, 0), Vector3.UP)
		var rail := BoxMesh.new()
		rail.size = Vector3(p0.distance_to(p1), 0.08, 0.08)
		var rm := _add(rail, mid + Vector3(0, 1.88, 0), post_m)
		rm.look_at_from_position(mid + Vector3(0, 1.88, 0), Vector3(0, 1.88, 0), Vector3.UP)


func _stands() -> void:
	if tier == 0:
		# sala gimnastyczna: ściana z drabinkami
		var wall := BoxMesh.new()
		wall.size = Vector3(30, 8, 0.3)
		_add(wall, Vector3(0, 3, -9), _m(Pal.c(Pal.NAVY1)))
		for i in 12:
			var bar := BoxMesh.new()
			bar.size = Vector3(0.08, 3.2, 0.1)
			_add(bar, Vector3(-11 + i * 2.0, 1.6, -8.7), _m(Pal.c(Pal.BROWN_D)))
	for row in 5:
		var st := BoxMesh.new()
		st.size = Vector3(34, 0.6, 1.4)
		_add(st, Vector3(0, -0.2 + row * 0.62, -7.0 - row * 1.4), _m(Pal.c(Pal.INK)))
	# tłum: billboardy z sylwetkami (głowa + barki), bujanie 12 kl./s
	var q := QuadMesh.new()
	q.size = Vector2(0.62, 0.8)
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.use_colors = true
	mm.use_custom_data = true
	mm.mesh = q
	var density: float = [0.25, 0.55, 0.85, 1.0][tier]
	var items := []
	for row in 5:
		var n := 52
		for k in n:
			if _rng.randf() > density:
				continue
			var x := -16.0 + k * 0.62 + _rng.randf_range(-0.1, 0.1)
			items.append(Vector3(x, 0.35 + row * 0.62 + 0.35, -6.9 - row * 1.4))
	# boki trybun przed klatką (lekko w kadrze po bokach)
	mm.instance_count = items.size()
	var cols := [Pal.NAVY1, Pal.NAVY2, Pal.NAVY3, Pal.NAVY2, Pal.PINK_D, Pal.TEAL_D, Pal.NAVY1, Pal.BLUE]
	for i in items.size():
		var tr := Transform3D(Basis().scaled(Vector3.ONE * _rng.randf_range(0.9, 1.1)), items[i])
		mm.set_instance_transform(i, tr)
		mm.set_instance_color(i, Pal.c(cols[_rng.randi() % cols.size()]))
		mm.set_instance_custom_data(i, Color(_rng.randf() * 6.28, _rng.randf_range(0.5, 1.5), _rng.randf(), 0))
	crowd = MultiMeshInstance3D.new()
	crowd.multimesh = mm
	var sm := ShaderMaterial.new()
	var sh := Shader.new()
	sh.code = """
shader_type spatial;
render_mode unshaded, cull_disabled;
uniform float excite = 0.0;
varying vec4 cust;
varying vec4 vcol;
void vertex() {
	cust = INSTANCE_CUSTOM;
	vcol = COLOR;
	float t = floor(TIME * 12.0) / 12.0;
	float b = sin(t * (4.0 + cust.y * 3.0) + cust.x);
	VERTEX.y += (step(0.0, b) * 0.05 + excite * step(0.4, cust.z) * abs(b) * 0.18);
}
void fragment() {
	vec2 uv = UV;
	float head = step(length((uv - vec2(0.5, 0.28)) * vec2(1.0, 1.1)), 0.18);
	float body = step(0.42, uv.y) * step(abs(uv.x - 0.5), 0.36 - (1.0 - uv.y) * 0.25);
	float arm = step(0.5, cust.z + excite * 0.5) * step(abs(uv.x - 0.15 - cust.z * 0.7), 0.05) * step(uv.y, 0.5) * step(0.05, uv.y) * step(0.85, cust.z + excite);
	if (head + body + arm < 0.5) { discard; }
	ALBEDO = vcol.rgb * 0.32;
}
"""
	sm.shader = sh
	crowd.material_override = sm
	add_child(crowd)
	# flesze
	for i in 14:
		var fq := QuadMesh.new()
		fq.size = Vector2(0.14, 0.14)
		var fm := _m(Pal.c(Pal.WHITE), true)
		var mi := _add(fq, Vector3(_rng.randf_range(-12, 12), _rng.randf_range(0.9, 3.2), _rng.randf_range(-12.5, -6.8)), fm)
		mi.visible = false
		flashes.append(mi)


func _lights() -> void:
	var sun := DirectionalLight3D.new()
	sun.light_color = Pal.c(Pal.BLUE_L)
	sun.light_energy = 0.35
	sun.rotation_degrees = Vector3(-50, 30, 0)
	add_child(sun)
	var main_col: Color = [Pal.c(Pal.CREAM), Pal.c(Pal.AMBER_L), Pal.c(Pal.WHITE), Pal.c(Pal.WHITE)][tier]
	_spot(Vector3(0, 7.5, 2.5), main_col, 6.5, 32.0)
	if tier >= 1:
		_spot(Vector3(-6, 6, 4), Pal.c(Pal.PINK), 3.5, 28.0, Vector3(0, 0, 0))
		_spot(Vector3(6, 6, 4), Pal.c(Pal.TEAL), 3.5, 28.0, Vector3(0, 0, 0))
	# smugi światła (fałszywe wolumetryczne stożki)
	if tier >= 1:
		var beam_cols := [Pal.c(Pal.PINK), Pal.c(Pal.TEAL), Pal.c(Pal.AMBER)]
		for i in [-1, 0, 1]:
			var cone := CylinderMesh.new()
			cone.top_radius = 0.15
			cone.bottom_radius = 1.6
			cone.height = 7.5
			cone.radial_segments = 10
			var m := StandardMaterial3D.new()
			m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
			m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
			m.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
			m.cull_mode = BaseMaterial3D.CULL_DISABLED
			var c: Color = beam_cols[i + 1]
			c.a = 0.10
			m.albedo_color = c
			var b := _add(cone, Vector3(i * 4.5, 4.4, -3.0), m, Vector3(0, 0, i * -14.0))
			b.name = "beam%d" % i
	# rama oświetleniowa
	var truss := BoxMesh.new()
	truss.size = Vector3(16, 0.25, 0.25)
	_add(truss, Vector3(0, 8.3, -3), _m(Pal.c(Pal.INK)))
	for i in 7:
		var lamp := BoxMesh.new()
		lamp.size = Vector3(0.35, 0.3, 0.3)
		_add(lamp, Vector3(-6 + i * 2.0, 8.05, -3), _m(Pal.c(Pal.AMBER_L if i % 2 == 0 else Pal.CREAM), true))


func _spot(pos: Vector3, c: Color, energy: float, angle: float, target := Vector3(0, 0, 0)) -> void:
	var s := SpotLight3D.new()
	s.light_color = c
	s.light_energy = energy
	s.spot_range = 16.0
	s.spot_angle = angle
	s.spot_attenuation = 0.6
	s.position = pos
	add_child(s)
	s.look_at(target, Vector3.UP if absf(pos.x) + absf(pos.z) > 0.1 else Vector3.FORWARD)
	spots.append(s)


func _smoke() -> void:
	if tier == 0:
		return
	var p := CPUParticles3D.new()
	p.amount = 26 + tier * 6
	p.lifetime = 9.0
	p.preprocess = 9.0
	p.emission_shape = CPUParticles3D.EMISSION_SHAPE_BOX
	p.emission_box_extents = Vector3(9, 1.5, 2)
	p.position = Vector3(0, 3.2, -3.5)
	p.direction = Vector3(1, 0.2, 0)
	p.spread = 30.0
	p.gravity = Vector3.ZERO
	p.initial_velocity_min = 0.1
	p.initial_velocity_max = 0.3
	p.scale_amount_min = 2.0
	p.scale_amount_max = 4.0
	var q := QuadMesh.new()
	q.size = Vector2(1, 1)
	var sm := ShaderMaterial.new()
	var sh := Shader.new()
	sh.code = """
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled;
uniform vec4 col : source_color;
void vertex() {
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], MODEL_MATRIX[3]);
	MODELVIEW_MATRIX = MODELVIEW_MATRIX * mat4(vec4(length(MODEL_MATRIX[0].xyz), 0.0, 0.0, 0.0), vec4(0.0, length(MODEL_MATRIX[1].xyz), 0.0, 0.0), vec4(0.0, 0.0, length(MODEL_MATRIX[2].xyz), 0.0), vec4(0.0, 0.0, 0.0, 1.0));
}
void fragment() {
	float d = length(UV - 0.5) * 2.0;
	ALBEDO = col.rgb;
	ALPHA = col.a * clamp(1.0 - d, 0.0, 1.0);
}
"""
	sm.shader = sh
	sm.set_shader_parameter("col", Color(Pal.c(Pal.BLUE).r, Pal.c(Pal.BLUE).g, Pal.c(Pal.BLUE).b, 0.13))
	q.material = sm
	p.mesh = q
	add_child(p)


func animate(delta: float, excite: float) -> void:
	_t += delta
	var fr := int(_t * 12.0)
	if fr == _frame:
		return
	_frame = fr
	flash_boost = maxf(0.0, flash_boost - 0.08)
	var rate: float = [0.01, 0.03, 0.06, 0.09][tier] + flash_boost * 0.5
	for fl in flashes:
		fl.visible = _rng.randf() < rate
	if crowd:
		crowd.material_override.set_shader_parameter("excite", clampf(excite + flash_boost, 0.0, 1.0))
	# lekkie pulsowanie kolorowych reflektorów
	for i in range(1, spots.size()):
		spots[i].light_energy = 3.0 + 0.8 * float((fr / 6 + i) % 2)
