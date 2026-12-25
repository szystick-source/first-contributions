class_name Poses
extends RefCounted
## Biblioteka póz kluczowych (stopnie). Widok miesza je skokowo z częstotliwością 12 kl./s.

const G := {"lean": -8.0, "head": 6.0, "sh_l": 42.0, "el_l": 112.0, "sh_r": 24.0, "el_r": 138.0,
	"hip_l": 20.0, "knee_l": -24.0, "hip_r": -14.0, "knee_r": -20.0, "py": -0.05, "tw_y": -10.0}

static var _lib := {}

static func _d(over: Dictionary, base := G) -> Dictionary:
	var p := base.duplicate()
	p.merge(over, true)
	return p

static func _build() -> void:
	var L := _lib
	L.guard = G.duplicate()
	L.guard_b = _d({"py": -0.075, "knee_l": -30.0, "knee_r": -26.0, "sh_l": 46.0})
	L.step_f = _d({"hip_l": 32.0, "knee_l": -16.0, "hip_r": -22.0, "knee_r": -30.0})
	L.step_b = _d({"hip_l": 8.0, "knee_l": -34.0, "hip_r": -6.0, "knee_r": -12.0})
	L.block = _d({"sh_l": 62.0, "el_l": 145.0, "sh_r": 58.0, "el_r": 148.0, "head": -10.0, "lean": -14.0, "py": -0.08})
	L.dodge = _d({"lean": -34.0, "py": -0.16, "head": -12.0, "knee_l": -50.0, "knee_r": -40.0, "tw_y": 22.0})
	L.stun = _d({"lean": 16.0, "head": 22.0, "sh_l": 18.0, "el_l": 60.0, "sh_r": 8.0, "el_r": 70.0, "py": -0.02})
	L.jab_w = _d({"sh_l": 30.0, "el_l": 125.0, "tw_y": -18.0})
	L.jab_x = _d({"sh_l": 90.0, "el_l": 4.0, "lean": -14.0, "tw_y": -22.0})
	L.cross_w = _d({"sh_r": 18.0, "el_r": 140.0, "tw_y": -22.0, "lean": -4.0})
	L.cross_x = _d({"sh_r": 90.0, "el_r": 4.0, "lean": -20.0, "tw_y": 30.0, "hip_r": -24.0, "knee_r": -8.0})
	L.hook_w = _d({"sh_l": 55.0, "el_l": 80.0, "tw_y": -30.0})
	L.hook_x = _d({"sh_l": Vector3(-60.0, 0.0, 80.0), "el_l": Vector3(0.0, 0.0, 90.0), "tw_y": 40.0, "lean": -16.0})
	L.upper_w = _d({"sh_r": 0.0, "el_r": 110.0, "py": -0.14, "lean": -4.0, "tw_y": -15.0})
	L.upper_x = _d({"sh_r": 95.0, "el_r": 120.0, "py": -0.02, "lean": -2.0, "tw_y": 25.0})
	L.lk_w = _d({"hip_r": -30.0, "knee_r": -40.0, "lean": 4.0, "tw_y": -20.0})
	L.lk_x = _d({"hip_r": 58.0, "knee_r": -8.0, "lean": 14.0, "tw_y": -30.0, "sh_r": -20.0, "el_r": 60.0})
	L.bk_w = _d({"hip_r": -35.0, "knee_r": -60.0, "lean": 8.0})
	L.bk_x = _d({"hip_r": 88.0, "knee_r": -4.0, "lean": 24.0, "tw_y": -35.0, "sh_r": -30.0, "el_r": 40.0, "py": 0.0})
	L.hk_w = _d({"hip_r": -40.0, "knee_r": -80.0, "lean": 12.0})
	L.hk_x = _d({"hip_r": 122.0, "knee_r": -4.0, "lean": 38.0, "tw_y": -40.0, "sh_r": -40.0, "el_r": 30.0, "py": 0.02})
	L.shoot = _d({"lean": -62.0, "py": -0.36, "hip_l": 70.0, "knee_l": -110.0, "hip_r": -30.0, "knee_r": -60.0, "sh_l": 82.0, "el_l": 20.0, "sh_r": 82.0, "el_r": 20.0, "head": -20.0})
	L.sprawl = _d({"lean": -72.0, "py": -0.5, "hip_l": -40.0, "knee_l": 0.0, "hip_r": -45.0, "knee_r": 0.0, "sh_l": 100.0, "el_l": 10.0, "sh_r": 100.0, "el_r": 10.0, "head": -25.0})
	L.reach = _d({"sh_l": 100.0, "el_l": 30.0, "sh_r": 100.0, "el_r": 30.0, "lean": -16.0})
	L.clinch = _d({"lean": -26.0, "head": -12.0, "sh_l": 128.0, "el_l": 60.0, "sh_r": 125.0, "el_r": 62.0, "py": -0.07, "knee_l": -30.0})
	L.clinch_knee = _d({"hip_r": 82.0, "knee_r": -125.0, "lean": -30.0}, L.clinch)
	L.clinch_punch = _d({"sh_r": 70.0, "el_r": 70.0, "tw_y": 30.0}, L.clinch)
	L.down = _d({"rot": 90.0, "py": -0.8, "lean": 0.0, "head": -10.0, "sh_l": 150.0, "el_l": 20.0, "sh_r": 120.0, "el_r": 30.0, "hip_l": 20.0, "knee_l": -40.0, "hip_r": 5.0, "knee_r": -10.0, "tw_y": 0.0})
	L.ko = _d({"head": -30.0, "sh_l": 175.0, "el_l": 0.0, "sh_r": 100.0, "el_r": 10.0, "hip_l": 5.0, "knee_l": -5.0}, L.down)
	# parter — dół
	L.bot_guard = _d({"hip_l": 55.0, "knee_l": -95.0, "hip_r": 50.0, "knee_r": -100.0, "sh_l": 150.0, "el_l": 120.0, "sh_r": 155.0, "el_r": 125.0}, L.down)
	L.bot_half = _d({"hip_l": 35.0, "knee_l": -70.0, "hip_r": 10.0, "knee_r": -20.0, "sh_l": 140.0, "el_l": 110.0, "sh_r": 150.0, "el_r": 130.0}, L.down)
	L.bot_flat = _d({"hip_l": 15.0, "knee_l": -40.0, "hip_r": 5.0, "knee_r": -15.0, "sh_l": 165.0, "el_l": 140.0, "sh_r": 170.0, "el_r": 145.0, "head": -5.0}, L.down)
	L.bot_strike = _d({"sh_r": 95.0, "el_r": 30.0}, L.bot_guard)
	L.bot_escape = _d({"rot": 60.0, "py": -0.7, "hip_l": 80.0, "knee_l": -60.0, "lean": -10.0}, L.bot_half)
	L.bot_sub = _d({"hip_l": 110.0, "knee_l": -130.0, "hip_r": 105.0, "knee_r": -120.0, "sh_l": 120.0, "el_l": 60.0, "sh_r": 120.0, "el_r": 60.0, "head": 20.0}, L.down)
	L.bot_defend = _d({"sh_l": 170.0, "el_l": 150.0, "sh_r": 172.0, "el_r": 150.0, "head": 10.0}, L.bot_flat)
	L.sit = {"rot": 0.0, "py": -0.72, "lean": 4.0, "head": 0.0, "sh_l": 140.0, "el_l": 120.0, "sh_r": 140.0, "el_r": 120.0, "hip_l": 85.0, "knee_l": -15.0, "hip_r": 82.0, "knee_r": -10.0, "tw_y": 0.0}
	L.sit_back = _d({"sh_l": 95.0, "el_l": 100.0, "sh_r": 95.0, "el_r": 105.0, "lean": -12.0, "hip_l": 70.0, "knee_l": -60.0, "hip_r": 70.0, "knee_r": -60.0, "py": -0.66}, L.sit)
	L.sit_choke = _d({"sh_l": 100.0, "el_l": 135.0, "sh_r": 105.0, "el_r": 135.0, "lean": -20.0, "head": -15.0}, L.sit_back)
	L.sit_defend = _d({"sh_l": 160.0, "el_l": 140.0, "sh_r": 165.0, "el_r": 135.0, "head": 25.0}, L.sit)
	# parter — góra
	L.top_guard = _d({"py": -0.47, "lean": -32.0, "head": -10.0, "hip_l": 0.0, "knee_l": -95.0, "hip_r": 8.0, "knee_r": -95.0, "sh_l": 70.0, "el_l": 60.0, "sh_r": 65.0, "el_r": 70.0, "tw_y": 0.0})
	L.top_gnp_w = _d({"sh_r": 165.0, "el_r": 100.0, "lean": -20.0}, L.top_guard)
	L.top_gnp_x = _d({"sh_r": 75.0, "el_r": 8.0, "lean": -48.0, "py": -0.52}, L.top_guard)
	L.top_pass = _d({"lean": -55.0, "py": -0.55, "hip_l": 40.0, "knee_l": -60.0, "px": -0.08}, L.top_guard)
	L.top_side = _d({"py": -0.62, "lean": -75.0, "hip_l": 25.0, "knee_l": -95.0, "hip_r": 40.0, "knee_r": -100.0, "sh_l": 95.0, "el_l": 20.0, "sh_r": 80.0, "el_r": 40.0})
	L.top_mount = {"rot": 0.0, "py": -0.58, "lean": -6.0, "head": -8.0, "sh_l": 45.0, "el_l": 110.0, "sh_r": 30.0, "el_r": 130.0, "hip_l": 78.0, "knee_l": -155.0, "hip_r": 78.0, "knee_r": -155.0, "tw_y": 0.0}
	L.top_mount_w = _d({"sh_r": 170.0, "el_r": 100.0, "lean": 4.0}, L.top_mount)
	L.top_mount_x = _d({"sh_r": 110.0, "el_r": 10.0, "lean": -30.0}, L.top_mount)
	L.top_sub_arm = _d({"lean": 55.0, "py": -0.7, "sh_l": 70.0, "el_l": 140.0, "sh_r": 70.0, "el_r": 140.0, "hip_l": 100.0, "knee_l": -40.0}, L.top_mount)
	L.top_kimura = _d({"sh_l": 60.0, "el_l": 95.0, "sh_r": 50.0, "el_r": 110.0, "tw_y": 35.0, "lean": -40.0}, L.top_side)

static func get_pose(n: String) -> Dictionary:
	if _lib.is_empty():
		_build()
	return _lib.get(n, _lib.guard)

static func blend(a: Dictionary, b: Dictionary, t: float) -> Dictionary:
	var out := {}
	for k in a:
		var va = a[k]
		var vb = b.get(k, va)
		if va is Vector3 or vb is Vector3:
			var A3: Vector3 = va if va is Vector3 else Vector3(0, 0, va)
			var B3: Vector3 = vb if vb is Vector3 else Vector3(0, 0, vb)
			out[k] = A3.lerp(B3, t)
		else:
			out[k] = lerpf(va, vb, t)
	for k in b:
		if not out.has(k):
			out[k] = b[k]
	return out
