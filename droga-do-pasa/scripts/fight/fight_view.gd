class_name FightView
extends Node3D
## Widok walki: TYLKO czyta stan FightSim i rysuje. Pozy próbkowane 12 kl./s, pozycje i kamera
## przyciągane do siatki pikseli, stop-klatka i wstrząs kamery przy mocnych ciosach.

const A := FightSim.A
const S := FightSim.S
const P := FightSim.P
const GP := FightSim.GP
const CAM_SIZE := 4.4
const PXW := CAM_SIZE / 270.0
const ANIM_DT := 1.0 / 12.0

var arena: Arena
var models: Array = []
var cam: Camera3D
var _clock := [0.0, 0.0]
var _key := ["", ""]
var _frame_n := [0, 0]
var shake_t := 0
var shake_amp := 0
var hitstop := 0
var excite := 0.0
var _cam_x := 0.0
var _rng := RandomNumberGenerator.new()
var pose_changes := [0, 0]   # licznik zmian pozy (test opóźnienia)
var last_pose_state := [0, 0]


func build(tier: int, look0: Dictionary, look1: Dictionary) -> void:
	arena = Arena.new()
	add_child(arena)
	arena.build(tier)
	for i in 2:
		var m := FighterModel.new()
		add_child(m)
		m.build([look0, look1][i])
		models.append(m)
	cam = Camera3D.new()
	cam.projection = Camera3D.PROJECTION_ORTHOGONAL
	cam.size = CAM_SIZE
	cam.near = 0.1
	cam.far = 60.0
	cam.position = Vector3(0, 2.25, 12.0)
	cam.rotation_degrees = Vector3(-6.0, 0, 0)
	add_child(cam)
	cam.current = true


func snap(v: float) -> float:
	return roundf(v / PXW) * PXW


func on_events(evs: Array) -> void:
	for e in evs:
		match e.type:
			"hit":
				if e.heavy:
					hitstop = maxi(hitstop, 5 if e.dmg < 4.0 else 7)
					shake_t = 8
					shake_amp = 2 if e.dmg < 4.0 else 3
					arena.flash_boost = 0.6
					excite = minf(1.0, excite + 0.35)
				elif not e.blocked:
					shake_t = maxi(shake_t, 3)
					shake_amp = maxi(shake_amp, 1)
			"knockdown":
				hitstop = 12
				shake_t = 14
				shake_amp = 4
				arena.flash_boost = 1.0
				excite = 1.0
			"takedown", "sweep":
				shake_t = 6
				shake_amp = 2
				excite = minf(1.0, excite + 0.3)
			"finish":
				arena.flash_boost = 1.2
				excite = 1.0
				hitstop = maxi(hitstop, 16)


func sync(sim: FightSim, delta: float) -> void:
	excite = maxf(0.0, excite - delta * 0.15)
	arena.animate(delta, excite)
	var positions := _positions(sim)
	for i in 2:
		var m: FighterModel = models[i]
		var fi: FightSim.Fighter = sim.f[i]
		var pos: Vector3 = positions[i].pos
		m.position = Vector3(snap(pos.x), 0.0, pos.z)
		m.set_facing(positions[i].face)
		m.set_damage(fi.head, sim.phase in [P.GROUND, P.SUB] or fi.state == S.DOWN)
		var key := "%d|%d|%d|%d|%d|%d" % [sim.phase, fi.state, fi.anim_seq, fi.g_act, sim.gpos, sim.top]
		_clock[i] += delta
		if key != _key[i] or _clock[i] >= ANIM_DT:
			if key != _key[i]:
				_clock[i] = 0.0
			else:
				_clock[i] -= ANIM_DT
			_key[i] = key
			_frame_n[i] += 1
			m.apply_pose(_pose_for(sim, i))
			last_pose_state[i] = fi.state
			pose_changes[i] += 1
	# kamera: środek walki, przyciągnięta do pikseli, wstrząs o całe piksele
	var cx := clampf((sim.f[0].x + sim.f[1].x) * 0.5, -2.4, 2.4)
	_cam_x = lerpf(_cam_x, cx, minf(1.0, delta * 6.0))
	cam.position.x = snap(_cam_x)
	if shake_t > 0:
		shake_t -= 1
		cam.h_offset = _rng.randi_range(-shake_amp, shake_amp) * PXW
		cam.v_offset = _rng.randi_range(-shake_amp, shake_amp) * PXW
	else:
		cam.h_offset = 0.0
		cam.v_offset = 0.0
		shake_amp = 0


func _positions(sim: FightSim) -> Array:
	var out := [{"pos": Vector3(sim.f[0].x, 0, 0), "face": 1.0}, {"pos": Vector3(sim.f[1].x, 0, 0), "face": -1.0}]
	if sim.phase == P.GROUND or sim.phase == P.SUB:
		var t := sim.top
		var b := 1 - t
		var side := 1.0 if sim.f[t].x > sim.f[b].x else -1.0
		var cx: float = (sim.f[0].x + sim.f[1].x) * 0.5
		var bx: float = cx - side * 0.25
		var off: float = [0.62, 0.5, 0.05, -0.12, 0.32][sim.gpos]
		out[b] = {"pos": Vector3(bx, 0, -0.06), "face": side}
		out[t] = {"pos": Vector3(bx + side * off, 0, 0.06), "face": -side}
		if sim.gpos == GP.BACK:
			out[b] = {"pos": Vector3(bx, 0, -0.06), "face": -side}
	return out


func _alt(i: int, a: String, b: String) -> Dictionary:
	return Poses.get_pose(a if _frame_n[i] % 2 == 0 else b)


func _attack_pose(fi: FightSim.Fighter) -> Dictionary:
	var names := {A.JAB: "jab", A.CROSS: "cross", A.HOOK: "hook", A.UPPER: "upper", A.LOW_KICK: "lk", A.BODY_KICK: "bk", A.HEAD_KICK: "hk"}
	var n: String = names.get(fi.atk, "jab")
	var d: Dictionary = FightSim.ATK.get(fi.atk, FightSim.ATK[A.JAB])
	var s: float = d.start
	var w := Poses.get_pose(n + "_w")
	var x := Poses.get_pose(n + "_x")
	var p: Dictionary
	var t := float(fi.t)
	if t < s * 0.55:
		p = w
	elif t < s + d.active + 3:
		p = x
	else:
		var k := clampf((t - s - d.active - 3) / maxf(1.0, fi.dur - s - d.active - 3), 0.0, 1.0)
		p = Poses.blend(x, Poses.get_pose("guard"), roundf(k * 2.0) / 2.0)
	if fi.low and d.kind == "punch":
		p = p.duplicate()
		p.py = p.get("py", 0.0) - 0.14
		p.lean = p.get("lean", 0.0) - 10.0
	return p


func _pose_for(sim: FightSim, i: int) -> Dictionary:
	var fi: FightSim.Fighter = sim.f[i]
	match sim.phase:
		P.STAND, P.ROUND_OVER, P.OVER:
			if sim.phase == P.OVER and sim.winner == 1 - i and sim.method in ["KO", "TKO"]:
				return Poses.get_pose("ko")
			if sim.phase == P.OVER and sim.winner == i:
				return Poses.blend(Poses.get_pose("guard"), {"sh_l": 170.0, "el_l": 10.0, "sh_r": 165.0, "el_r": 15.0, "lean": 4.0, "head": -12.0}, 1.0)
			match fi.state:
				S.ATTACK:
					return _attack_pose(fi)
				S.DODGE:
					return Poses.get_pose("dodge")
				S.STUN:
					return _alt(i, "stun", "stun") if fi.dur > 14 else Poses.get_pose("stun")
				S.DOWN:
					return Poses.get_pose("down")
				S.SHOOT:
					return Poses.get_pose("shoot")
				S.SPRAWLED:
					return Poses.get_pose("sprawl")
				S.REACH:
					return Poses.get_pose("reach")
			if fi.block:
				return Poses.get_pose("block")
			if _moved(i, fi.x):
				return _alt(i, "step_f", "step_b")
			return Poses.get_pose("guard" if _frame_n[i] % 4 < 2 else "guard_b")
		P.CLINCH:
			if fi.busy > 0:
				match fi.g_act:
					A.KNEE:
						return Poses.get_pose("clinch_knee") if fi.busy < 12 else Poses.get_pose("clinch")
					A.HOOK:
						return Poses.get_pose("clinch_punch") if fi.busy < 10 else Poses.get_pose("clinch")
					A.TAKEDOWN:
						return Poses.blend(Poses.get_pose("clinch"), Poses.get_pose("shoot"), 0.5)
					A.BREAK:
						return Poses.get_pose("step_b")
			return Poses.get_pose("clinch")
		P.GROUND:
			return _ground_pose(sim, i)
		P.SUB:
			return _sub_pose(sim, i)
	return Poses.get_pose("guard")


var _last_x := [0.0, 0.0]
func _moved(i: int, x: float) -> bool:
	var m := absf(x - _last_x[i]) > 0.001
	_last_x[i] = x
	return m


func _ground_pose(sim: FightSim, i: int) -> Dictionary:
	var fi: FightSim.Fighter = sim.f[i]
	var is_top := sim.top == i
	var gp := sim.gpos
	if is_top:
		if gp == GP.BACK:
			if fi.g_act == A.G_SUB:
				return Poses.get_pose("sit_choke")
			if fi.g_act == A.G_STRIKE:
				return _alt(i, "sit_back", "sit_choke")
			return Poses.get_pose("sit_back")
		var base := "top_guard"
		var w := "top_gnp_w"
		var x := "top_gnp_x"
		if gp == GP.SIDE:
			base = "top_side"
		elif gp == GP.MOUNT:
			base = "top_mount"
			w = "top_mount_w"
			x = "top_mount_x"
		match fi.g_act:
			A.G_STRIKE:
				return Poses.get_pose(w if fi.busy > 9 else x)
			A.G_ADVANCE:
				return Poses.get_pose("top_pass") if gp < GP.SIDE else _alt(i, base, "top_pass")
			A.G_SUB:
				return Poses.get_pose("top_kimura") if gp <= GP.SIDE else Poses.get_pose("top_sub_arm")
			A.G_STANDUP:
				return Poses.blend(Poses.get_pose(base), Poses.get_pose("guard"), 0.5)
		if fi.defend:
			return Poses.blend(Poses.get_pose(base), {"lean": -60.0, "py": -0.6}, 0.5)
		return Poses.get_pose(base)
	else:
		if gp == GP.BACK:
			return _alt(i, "sit_defend", "sit") if fi.defend or fi.g_act != A.NONE else Poses.get_pose("sit_defend")
		var base: String = ["bot_guard", "bot_half", "bot_flat", "bot_flat", "bot_flat"][gp]
		match fi.g_act:
			A.G_STRIKE:
				return Poses.get_pose("bot_strike")
			A.G_ESCAPE, A.G_STANDUP:
				return _alt(i, "bot_escape", base)
			A.G_SUB:
				return Poses.get_pose("bot_sub")
		if fi.defend:
			return Poses.get_pose("bot_defend")
		return Poses.get_pose(base)


func _sub_pose(sim: FightSim, i: int) -> Dictionary:
	var att: int = sim.sub.get("att", 0)
	var was_top: bool = sim.sub.get("was_top", true)
	var nm: String = sim.sub.get("name", "")
	if i == att:
		if nm == "duszenie zza pleców":
			return _alt(i, "sit_choke", "sit_choke")
		if not was_top:
			return Poses.get_pose("bot_sub")
		if nm == "dźwignia na łokieć":
			return Poses.get_pose("top_sub_arm")
		return Poses.get_pose("top_kimura")
	else:
		if sim.gpos == GP.BACK:
			return _alt(i, "sit_defend", "sit")
		if not was_top:
			return _alt(i, "top_guard", "top_pass")
		return _alt(i, "bot_defend", "bot_escape")
