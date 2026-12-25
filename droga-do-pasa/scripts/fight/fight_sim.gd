class_name FightSim
extends RefCounted
## Czysta logika walki MMA. Bez węzłów i grafiki. 60 tików na sekundę, deterministyczna dla danego ziarna.
## Widok (FightView) tylko czyta stan i listę zdarzeń `events`.

const TPS := 60
const HALF_ARENA := 3.3
const MIN_DIST := 0.55
const DMG_SCALE := 0.33

enum A { NONE, JAB, CROSS, HOOK, UPPER, LOW_KICK, BODY_KICK, HEAD_KICK, KNEE, CLINCH, TAKEDOWN, DODGE,
	G_STRIKE, G_ADVANCE, G_ESCAPE, G_STANDUP, G_SUB, BREAK }
enum S { IDLE, ATTACK, DODGE, STUN, DOWN, SHOOT, SPRAWLED, REACH }
enum P { STAND, CLINCH, GROUND, SUB, ROUND_OVER, OVER }
enum GP { GUARD, HALF, SIDE, MOUNT, BACK }

const GP_NAMES := ["Garda", "Pół-garda", "Kontrola boczna", "Dosiad", "Plecy"]
const ACT_NAMES := {A.JAB: "prosty", A.CROSS: "prosty tylną", A.HOOK: "sierpowy", A.UPPER: "podbródkowy",
	A.LOW_KICK: "low kick", A.BODY_KICK: "kopnięcie na korpus", A.HEAD_KICK: "kopnięcie na głowę",
	A.KNEE: "kolano", A.CLINCH: "klincz", A.TAKEDOWN: "obalenie", A.DODGE: "unik"}

# start = tiki przygotowania, active = tiki trafienia, rec = odnowienie
const ATK := {
	A.JAB:       {"start": 6,  "active": 2, "rec": 10, "range": 1.08, "dmg": 3.2,  "zone": "head", "stam": 2.0, "kind": "punch"},
	A.CROSS:     {"start": 10, "active": 2, "rec": 15, "range": 1.12, "dmg": 6.2,  "zone": "head", "stam": 3.8, "kind": "punch"},
	A.HOOK:      {"start": 12, "active": 2, "rec": 17, "range": 0.92, "dmg": 8.0,  "zone": "head", "stam": 4.8, "kind": "punch"},
	A.UPPER:     {"start": 12, "active": 2, "rec": 19, "range": 0.78, "dmg": 8.6,  "zone": "head", "stam": 4.8, "kind": "punch"},
	A.LOW_KICK:  {"start": 11, "active": 3, "rec": 17, "range": 1.30, "dmg": 6.0,  "zone": "legs", "stam": 4.5, "kind": "kick"},
	A.BODY_KICK: {"start": 15, "active": 3, "rec": 21, "range": 1.36, "dmg": 8.0,  "zone": "body", "stam": 6.5, "kind": "kick"},
	A.HEAD_KICK: {"start": 20, "active": 3, "rec": 27, "range": 1.42, "dmg": 14.0, "zone": "head", "stam": 9.0, "kind": "kick"},
	A.KNEE:      {"start": 11, "active": 2, "rec": 16, "range": 0.80, "dmg": 7.5,  "zone": "body", "stam": 4.5, "kind": "knee"},
}
const GROUND_DUR := {A.G_STRIKE: 22, A.G_ADVANCE: 44, A.G_ESCAPE: 44, A.G_STANDUP: 46, A.G_SUB: 34}
const POS_DMG := [3.4, 4.2, 5.0, 7.0, 6.0]
const SUB_NAMES_TOP := ["", "kimura", "duszenie trójkątne rękami", "dźwignia na łokieć", "duszenie zza pleców"]
const SUB_NAMES_BOTTOM := ["duszenie trójkątne", "kimura z dołu", "", "", ""]
const SUB_POS_BONUS := [0.0, 2.0, 6.0, 10.0, 16.0]


class Fighter:
	var id := 0
	var name := ""
	var st := {}  # striking, power, kicks, wrestling, bjj, cardio, chin, defense, speed (0..100)
	var x := 0.0
	var state := S.IDLE
	var t := 0          # tiki w bieżącym stanie
	var dur := 0        # długość stanu
	var atk := A.NONE
	var low := false
	var hit_done := false
	var block := false
	var stamina := 100.0
	var head := 0.0
	var body := 0.0
	var legs := 0.0
	var counter_t := 0
	var busy := 0       # parter / klincz: tiki do rozstrzygnięcia akcji
	var g_act := A.NONE
	var defend := false
	var mash_streak := 0
	var follow_ok := 0
	var r := {}         # statystyki bieżącej rundy
	var tot := {}       # statystyki całej walki
	var anim_seq := 0   # rośnie przy każdej nowej akcji (dla widoku)
	var form := 1.0     # dyspozycja dnia

	func s(k: String) -> float:
		return float(st.get(k, 50))

	func max_stamina() -> float:
		return clampf(100.0 - body * 0.35 - legs * 0.1, 25.0, 100.0)

	func reset_round_stats() -> void:
		r = {"landed": 0, "thrown": 0, "dmg": 0.0, "kd": 0, "td": 0, "td_att": 0, "ctrl": 0, "sub_att": 0,
			"blocked": 0, "taken_head": 0.0, "taken_body": 0.0, "taken_legs": 0.0, "acts": {}}


var f: Array = []
var phase := P.STAND
var tick := 0
var round_no := 1
var rounds := 3
var round_ticks := 90 * TPS
var round_t := 0
var rng := RandomNumberGenerator.new()
var events: Array = []
var top := -1
var gpos := GP.GUARD
var ground_idle := 0
var clinch_idle := 0
var clinch_dom := 0
var ref_meter := [0.0, 0.0]
var sub := {}
var winner := -1
var method := ""
var method_detail := ""
var end_round := 0
var end_time := 0
var cards: Array = []   # [sędzia][runda] = [pkt0, pkt1]
var round_scores: Array = []
var history: Array = []  # podsumowania rund


func setup(stats0: Dictionary, stats1: Dictionary, name0: String, name1: String, n_rounds := 3, seed_ := 0, round_seconds := 90) -> void:
	rng.seed = seed_ if seed_ != 0 else randi()
	rounds = n_rounds
	round_ticks = round_seconds * TPS
	f.clear()
	for i in 2:
		var fi := Fighter.new()
		fi.id = i
		fi.name = [name0, name1][i]
		fi.st = [stats0, stats1][i].duplicate()
		fi.form = rng.randf_range(0.86, 1.14)
		fi.reset_round_stats()
		fi.tot = {"landed": 0, "thrown": 0, "dmg": 0.0, "kd": 0, "td": 0, "td_att": 0, "ctrl": 0, "sub_att": 0}
		f.append(fi)
	cards = [[], [], []]
	_reset_positions()


func _reset_positions() -> void:
	f[0].x = -1.6
	f[1].x = 1.6
	for fi in f:
		fi.state = S.IDLE
		fi.t = 0
		fi.atk = A.NONE
		fi.busy = 0
		fi.g_act = A.NONE
	phase = P.STAND
	top = -1


static func empty_input() -> Dictionary:
	return {"move": 0.0, "act": A.NONE, "low": false, "high": false, "block": false, "mash": 0}


func dist() -> float:
	return f[1].x - f[0].x


func dir_of(i: int) -> float:
	return 1.0 if i == 0 else -1.0


func _ev(e: Dictionary) -> void:
	e["tick"] = tick
	events.append(e)


# ------------------------------------------------------------------ krok
func step(in0: Dictionary, in1: Dictionary) -> void:
	events.clear()
	if phase == P.OVER or phase == P.ROUND_OVER:
		return
	tick += 1
	round_t += 1
	var ins := [in0, in1]
	match phase:
		P.STAND:
			_step_stand(ins)
		P.CLINCH:
			_step_clinch(ins)
		P.GROUND:
			_step_ground(ins)
		P.SUB:
			_step_sub(ins)
	for fi in f:
		_stamina(fi)
		if fi.counter_t > 0:
			fi.counter_t -= 1
	for i in 2:
		ref_meter[i] = maxf(0.0, ref_meter[i] - 0.09)
	_check_stoppage()
	if phase != P.OVER and round_t >= round_ticks:
		_end_round()


func _stamina(fi: Fighter) -> void:
	var rate := 7.5 * (0.45 + fi.s("cardio") / 100.0)
	match fi.state:
		S.ATTACK, S.SHOOT, S.REACH:
			rate *= 0.15
		S.STUN, S.DOWN:
			rate *= 0.6
	if phase == P.GROUND:
		rate *= 0.55
	if phase == P.SUB:
		rate = -3.0
	if fi.block or fi.defend:
		rate *= 0.6
	fi.stamina = clampf(fi.stamina + rate / TPS, 0.0, fi.max_stamina())


func _spend(fi: Fighter, amount: float) -> void:
	fi.stamina = maxf(0.0, fi.stamina - amount * (1.25 - fi.s("cardio") / 250.0))


func _speed_mult(fi: Fighter) -> float:
	var m := 1.1 - fi.s("speed") / 500.0
	if fi.stamina < 20.0:
		m *= 1.25
	return m


# ------------------------------------------------------------------ stójka
func _step_stand(ins: Array) -> void:
	for i in 2:
		var fi: Fighter = f[i]
		var inp: Dictionary = ins[i]
		var opp: Fighter = f[1 - i]
		fi.t += 1
		fi.block = false
		if fi.follow_ok > 0:
			fi.follow_ok -= 1
		match fi.state:
			S.IDLE:
				fi.block = inp.block
				var act: int = inp.act
				if act != A.NONE and not fi.block:
					_start_action(fi, opp, act, inp)
				elif act != A.NONE and fi.block and act in [A.DODGE, A.CLINCH, A.TAKEDOWN]:
					_start_action(fi, opp, act, inp)
				if fi.state == S.IDLE:
					var spd := 2.3 * (0.75 + fi.s("speed") / 220.0) * (1.0 - fi.legs / 260.0)
					if fi.stamina < 15.0:
						spd *= 0.7
					if fi.block:
						spd *= 0.45
					fi.x += clampf(inp.move, -1.0, 1.0) * spd * dir_of(i) / TPS
			S.ATTACK:
				var d: Dictionary = ATK[fi.atk]
				var startup := int(round(d.start * _speed_mult(fi)))
				if fi.t >= startup and not fi.hit_done:
					fi.hit_done = true
					_resolve_strike(fi, opp)
				if fi.t >= fi.dur:
					_idle(fi)
			S.DODGE, S.STUN, S.SPRAWLED:
				if fi.t >= fi.dur:
					_idle(fi)
			S.DOWN:
				if fi.t >= fi.dur:
					_idle(fi)
					fi.state = S.STUN
					fi.dur = 18
					fi.t = 0
					_ev({"type": "getup", "who": i})
			S.REACH:
				if fi.t >= fi.dur:
					_resolve_clinch(fi, opp)
			S.SHOOT:
				fi.x += 1.6 * dir_of(i) / TPS
				if fi.t >= fi.dur:
					_resolve_takedown(fi, opp, ins[1 - i])
		if phase != P.STAND:
			return
	_clamp_positions()


func _idle(fi: Fighter) -> void:
	fi.state = S.IDLE
	fi.t = 0
	fi.dur = 0
	fi.atk = A.NONE


func _clamp_positions() -> void:
	f[0].x = clampf(f[0].x, -HALF_ARENA, HALF_ARENA - MIN_DIST)
	f[1].x = clampf(f[1].x, -HALF_ARENA + MIN_DIST, HALF_ARENA)
	if dist() < MIN_DIST:
		var mid: float = (f[0].x + f[1].x) * 0.5
		f[0].x = mid - MIN_DIST * 0.5
		f[1].x = mid + MIN_DIST * 0.5


func _count_act(fi: Fighter, act: int) -> void:
	fi.r.acts[act] = int(fi.r.acts.get(act, 0)) + 1


func _start_action(fi: Fighter, opp: Fighter, act: int, inp: Dictionary) -> void:
	fi.anim_seq += 1
	if act in ATK and act != A.KNEE:
		var a := act
		var d: Dictionary = ATK[a]
		if fi.stamina < d.stam * 0.5:
			return
		fi.state = S.ATTACK
		fi.atk = a
		fi.low = inp.low and d.kind == "punch"
		fi.hit_done = false
		fi.t = 0
		fi.dur = int(round((d.start + d.active + d.rec) * _speed_mult(fi)))
		_spend(fi, d.stam)
		fi.r.thrown += 1
		fi.tot.thrown += 1
		_count_act(fi, a)
		_ev({"type": "attack", "who": fi.id, "act": a})
	elif act == A.DODGE:
		fi.state = S.DODGE
		fi.t = 0
		fi.dur = 16
		_spend(fi, 2.5)
		_count_act(fi, act)
		_ev({"type": "dodge_start", "who": fi.id})
	elif act == A.CLINCH:
		if absf(dist()) > 1.05 or fi.stamina < 6:
			return
		fi.state = S.REACH
		fi.t = 0
		fi.dur = 10
		_spend(fi, 3.0)
		_count_act(fi, act)
	elif act == A.TAKEDOWN:
		if opp.state == S.DOWN and fi.follow_ok > 0:
			_go_ground(fi.id, GP.HALF)
			_ev({"type": "follow", "who": fi.id})
			return
		if absf(dist()) > 1.6 or fi.stamina < 8:
			return
		fi.state = S.SHOOT
		fi.t = 0
		fi.dur = 17
		_spend(fi, 6.0)
		fi.r.td_att += 1
		fi.tot.td_att += 1
		_count_act(fi, act)
		_ev({"type": "shoot", "who": fi.id})


func _resolve_strike(a: Fighter, d: Fighter) -> void:
	var data: Dictionary = ATK[a.atk]
	var zone: String = data.zone
	if a.low and data.kind == "punch":
		zone = "body"
	if absf(dist()) > data.range + 0.06:
		_ev({"type": "whiff", "who": a.id, "act": a.atk})
		a.dur += 4
		return
	if d.state == S.DOWN:
		_ev({"type": "whiff", "who": a.id, "act": a.atk})
		return
	if d.state == S.DODGE and d.t >= 1 and d.t <= 11 and zone == "head":
		d.counter_t = 26
		_ev({"type": "dodged", "who": d.id, "by": a.id})
		return
	if d.state == S.DODGE and zone != "head" and data.kind == "punch" and d.t <= 11:
		# unik działa też częściowo na ciosy na korpus
		if rng.randf() < 0.5:
			d.counter_t = 18
			_ev({"type": "dodged", "who": d.id, "by": a.id})
			return
	var skill := a.s("kicks") if data.kind == "kick" else a.s("striking")
	if rng.randf() < 0.10 - skill / 1400.0 + d.s("defense") / 1600.0:
		_ev({"type": "whiff", "who": a.id, "act": a.atk})
		return
	var dmg: float = data.dmg
	dmg *= 0.7 + a.s("power") / 100.0 * 0.45
	dmg *= 0.82 + skill / 100.0 * 0.36
	dmg *= 0.55 + 0.45 * a.stamina / 100.0
	dmg *= rng.randf_range(0.82, 1.18) * a.form
	if a.counter_t > 0:
		dmg *= 1.4
		a.counter_t = 0
	if d.state == S.ATTACK and not d.hit_done:
		dmg *= 1.2  # trafiony w trakcie ataku
	if d.state == S.SHOOT and data.kind != "kick":
		dmg *= 1.35
	var blocked: bool = d.block and d.state == S.IDLE and zone != "legs"
	if blocked:
		var k := 0.28 - d.s("defense") / 900.0
		if a.atk == A.HEAD_KICK:
			k += 0.12
		dmg *= k
		_spend(d, data.stam * 0.4)
		d.r.blocked += 1
	var raw := dmg
	dmg *= DMG_SCALE
	match zone:
		"head":
			dmg *= 1.2 - d.s("chin") / 250.0
			d.head += dmg
			d.r.taken_head += dmg
		"body":
			dmg *= 1.15 - d.s("cardio") / 300.0
			d.body += dmg
			d.r.taken_body += dmg
			_spend(d, dmg * 0.8)
		"legs":
			d.legs += dmg
			d.r.taken_legs += dmg
	a.r.dmg += dmg
	a.tot.dmg += dmg
	if not blocked:
		a.r.landed += 1
		a.tot.landed += 1
	var heavy := raw >= 8.0 and not blocked
	_ev({"type": "hit", "who": a.id, "target": d.id, "act": a.atk, "zone": zone, "dmg": dmg, "blocked": blocked, "heavy": heavy})
	if not blocked:
		var stun := int(5 + raw * 1.6)
		if d.state in [S.ATTACK, S.IDLE, S.REACH, S.SHOOT, S.STUN]:
			d.state = S.STUN
			d.t = 0
			d.dur = stun
			d.atk = A.NONE
		if zone == "head":
			_check_knockdown(a, d, raw)


func _check_knockdown(a: Fighter, d: Fighter, dmg: float) -> void:
	if d.head >= 100.0:
		return
	var p := clampf((dmg - 4.5) / 22.0, 0.0, 0.7) * pow(d.head / 100.0, 1.4) * (1.55 - d.s("chin") / 100.0)
	if rng.randf() < p:
		d.r.kd += 0  # liczone u atakującego
		a.r.kd += 1
		a.tot.kd += 1
		ref_meter[d.id] += 8.0
		if d.head > 72.0 and rng.randf() < 0.35:
			d.head = 100.0
			_ev({"type": "knockdown", "who": d.id, "by": a.id, "final": true})
			return
		d.state = S.DOWN
		d.t = 0
		d.dur = 70
		a.follow_ok = 60
		_ev({"type": "knockdown", "who": d.id, "by": a.id, "final": false})


func _resolve_clinch(a: Fighter, d: Fighter) -> void:
	if absf(dist()) > 1.15 or d.state == S.DODGE or d.state == S.DOWN:
		_idle(a)
		return
	var p := 0.55 + (a.s("wrestling") - d.s("wrestling")) / 220.0
	if d.state == S.ATTACK:
		p += 0.2
	if rng.randf() < p:
		phase = P.CLINCH
		clinch_dom = a.id
		clinch_idle = 0
		var mid: float = (a.x + d.x) * 0.5
		f[0].x = mid - 0.25
		f[1].x = mid + 0.25
		for fi in f:
			_idle(fi)
			fi.busy = 0
			fi.g_act = A.NONE
		_ev({"type": "clinch", "who": a.id})
	else:
		a.state = S.STUN
		a.t = 0
		a.dur = 14
		_ev({"type": "clinch_fail", "who": a.id})


func _resolve_takedown(a: Fighter, d: Fighter, d_in: Dictionary, bonus := 0.0) -> void:
	if absf(dist()) > 1.0 and phase == P.STAND:
		a.state = S.SPRAWLED
		a.t = 0
		a.dur = 20
		_ev({"type": "td_fail", "who": a.id})
		return
	var p := 0.40 + bonus + (a.s("wrestling") - d.s("wrestling")) / 140.0 + (a.stamina - d.stamina) / 450.0
	if d.state == S.ATTACK:
		p += 0.15
	if d.state == S.STUN:
		p += 0.12
	var sprawl: bool = d_in.block or d_in.move < -0.3
	if sprawl and d.state in [S.IDLE, S.DODGE]:
		p -= 0.16 + d.s("wrestling") / 380.0
	if rng.randf() < clampf(p, 0.05, 0.92):
		a.r.td += 1
		a.tot.td += 1
		var pos := GP.GUARD
		if rng.randf() < 0.15 + (a.s("wrestling") - d.s("bjj")) / 250.0:
			pos = GP.HALF
		_go_ground(a.id, pos)
		_ev({"type": "takedown", "who": a.id})
	else:
		a.state = S.SPRAWLED
		a.t = 0
		a.dur = 26
		_spend(a, 4.0)
		_ev({"type": "td_fail", "who": a.id})


func _go_ground(top_id: int, pos: int) -> void:
	phase = P.GROUND
	top = top_id
	gpos = pos
	ground_idle = 0
	var mid := clampf((f[0].x + f[1].x) * 0.5, -HALF_ARENA + 0.6, HALF_ARENA - 0.6)
	f[0].x = mid - 0.3
	f[1].x = mid + 0.3
	for fi in f:
		_idle(fi)
		fi.busy = 0
		fi.g_act = A.NONE
		fi.defend = false
		fi.anim_seq += 1


func _stand_up(dist_ := 1.3) -> void:
	phase = P.STAND
	top = -1
	var mid := clampf((f[0].x + f[1].x) * 0.5, -HALF_ARENA + 0.8, HALF_ARENA - 0.8)
	f[0].x = mid - dist_ * 0.5
	f[1].x = mid + dist_ * 0.5
	for fi in f:
		_idle(fi)
		fi.busy = 0
		fi.g_act = A.NONE
		fi.defend = false
		fi.anim_seq += 1
	_ev({"type": "standup"})


# ------------------------------------------------------------------ klincz
func _step_clinch(ins: Array) -> void:
	clinch_idle += 1
	for i in 2:
		var fi: Fighter = f[i]
		var opp: Fighter = f[1 - i]
		var inp: Dictionary = ins[i]
		fi.t += 1
		fi.defend = inp.block
		if fi.busy > 0:
			fi.busy -= 1
			if fi.busy == 0:
				_resolve_clinch_act(fi, opp, ins[1 - i])
				if phase != P.CLINCH:
					return
			continue
		var act: int = inp.act
		if act == A.NONE or fi.defend and act != A.BREAK and act != A.DODGE:
			continue
		var g := A.NONE
		if act in [A.JAB, A.CROSS, A.HOOK, A.UPPER]:
			g = A.HOOK if act in [A.HOOK, A.UPPER] and not inp.low else A.KNEE
			if act in [A.JAB, A.CROSS]:
				g = A.KNEE
		elif act in [A.LOW_KICK, A.BODY_KICK, A.HEAD_KICK]:
			g = A.KNEE
		elif act == A.TAKEDOWN:
			g = A.TAKEDOWN
		elif act in [A.DODGE, A.BREAK]:
			g = A.BREAK
		if g == A.NONE:
			continue
		fi.g_act = g
		fi.low = inp.low
		fi.busy = {A.KNEE: 18, A.HOOK: 16, A.TAKEDOWN: 26, A.BREAK: 20}[g]
		fi.anim_seq += 1
		fi.t = 0
		_count_act(fi, act)
		if g == A.TAKEDOWN:
			fi.r.td_att += 1
			fi.tot.td_att += 1
			_spend(fi, 5.0)
		if g == A.KNEE or g == A.HOOK:
			fi.r.thrown += 1
			fi.tot.thrown += 1
			_spend(fi, 3.5)
	if clinch_idle > 7 * TPS:
		_ev({"type": "ref_break"})
		_stand_up(1.2)


func _resolve_clinch_act(a: Fighter, d: Fighter, d_in: Dictionary) -> void:
	var g := a.g_act
	a.g_act = A.NONE
	match g:
		A.KNEE, A.HOOK:
			var dmg := 6.5 if g == A.KNEE else 4.2
			var zone := "body" if (g == A.KNEE and (a.low or rng.randf() < 0.6)) else "head"
			dmg *= (0.6 + a.s("power") / 160.0) * (0.75 + (a.s("kicks") if g == A.KNEE else a.s("striking")) / 200.0)
			dmg *= 0.55 + 0.45 * a.stamina / 100.0
			if clinch_dom == a.id:
				dmg *= 1.15
			var blocked: bool = d.defend
			if blocked:
				dmg *= 0.35
			_apply_dmg(a, d, dmg, zone, blocked, A.KNEE if g == A.KNEE else A.HOOK)
			clinch_idle = 0
			if zone == "head" and not blocked:
				_check_knockdown(a, d, dmg)
				if d.state == S.DOWN or d.head >= 100.0:
					d.state = S.DOWN if d.head < 100.0 else d.state
					_stand_up(1.0)
					f[d.id].state = S.DOWN
					f[d.id].dur = 70
					f[a.id].follow_ok = 60
		A.TAKEDOWN:
			_resolve_takedown(a, d, d_in, 0.14 + (0.06 if clinch_dom == a.id else 0.0))
			if phase == P.CLINCH:
				_stand_up(1.1)
				a.state = S.SPRAWLED
				a.dur = 22
		A.BREAK:
			var p := 0.55 + (a.s("wrestling") - d.s("wrestling")) / 200.0
			if rng.randf() < p:
				_stand_up(1.25)
				_ev({"type": "clinch_break", "who": a.id})
			else:
				clinch_dom = d.id


func _apply_dmg(a: Fighter, d: Fighter, raw: float, zone: String, blocked: bool, act: int) -> void:
	var dmg := raw * DMG_SCALE
	match zone:
		"head":
			dmg *= 1.2 - d.s("chin") / 250.0
			d.head += dmg
			d.r.taken_head += dmg
		"body":
			d.body += dmg
			d.r.taken_body += dmg
			_spend(d, dmg * 0.7)
		"legs":
			d.legs += dmg
			d.r.taken_legs += dmg
	a.r.dmg += dmg
	a.tot.dmg += dmg
	if not blocked:
		a.r.landed += 1
		a.tot.landed += 1
	_ev({"type": "hit", "who": a.id, "target": d.id, "act": act, "zone": zone, "dmg": dmg, "blocked": blocked, "heavy": raw >= 8.0 and not blocked})


# ------------------------------------------------------------------ parter
func _step_ground(ins: Array) -> void:
	ground_idle += 1
	f[top].r.ctrl += 1
	f[top].tot.ctrl += 1
	for i in 2:
		var fi: Fighter = f[i]
		var opp: Fighter = f[1 - i]
		var inp: Dictionary = ins[i]
		fi.t += 1
		if fi.busy > 0:
			fi.defend = false
			fi.busy -= 1
			if fi.busy == 0:
				_resolve_ground(fi, opp)
				if phase != P.GROUND:
					return
			continue
		fi.defend = inp.block
		var act: int = inp.act
		if act == A.NONE or fi.defend:
			continue
		var g := _map_ground(act, inp)
		if g == A.NONE:
			continue
		var is_top := (i == top)
		if g == A.G_SUB:
			var names: Array = SUB_NAMES_TOP if is_top else SUB_NAMES_BOTTOM
			if names[gpos] == "":
				continue
		if g == A.G_STANDUP and not is_top and gpos > GP.HALF:
			continue
		if g == A.G_STRIKE and not is_top and gpos > GP.HALF:
			continue
		if fi.stamina < 4.0 and g != A.G_STRIKE:
			continue
		fi.g_act = g
		fi.busy = GROUND_DUR[g]
		fi.t = 0
		fi.anim_seq += 1
		_count_act(fi, g)
		_spend(fi, {A.G_STRIKE: 2.6, A.G_ADVANCE: 5.0, A.G_ESCAPE: 5.0, A.G_STANDUP: 5.0, A.G_SUB: 6.0}[g])
		if g == A.G_STRIKE:
			fi.r.thrown += 1
			fi.tot.thrown += 1
		_ev({"type": "g_start", "who": i, "act": g})
	if ground_idle > 14 * TPS:
		_ev({"type": "ref_standup"})
		_stand_up(1.3)


func _map_ground(act: int, inp: Dictionary) -> int:
	if act in [A.G_STRIKE, A.G_ADVANCE, A.G_ESCAPE, A.G_STANDUP, A.G_SUB]:
		return act
	if act in [A.JAB, A.CROSS, A.HOOK, A.UPPER, A.KNEE]:
		return A.G_STRIKE
	return A.NONE


func _resolve_ground(a: Fighter, d: Fighter) -> void:
	var g := a.g_act
	a.g_act = A.NONE
	var is_top := (a.id == top)
	var skill_a := a.s("bjj") * 0.55 + a.s("wrestling") * 0.45
	var skill_d := d.s("bjj") * 0.55 + d.s("wrestling") * 0.45
	match g:
		A.G_STRIKE:
			var dmg: float = POS_DMG[gpos] if is_top else 2.4
			dmg *= (0.6 + a.s("power") / 160.0) * (0.55 + 0.45 * a.stamina / 100.0) * rng.randf_range(0.8, 1.2)
			var blocked := d.defend or (d.busy > 0 and d.g_act == A.G_SUB and rng.randf() < 0.3)
			if blocked:
				dmg *= 0.6 if gpos >= GP.MOUNT and is_top else 0.35
			var zone := "head" if rng.randf() < 0.78 else "body"
			_apply_dmg(a, d, dmg, zone, blocked, A.G_STRIKE)
			if not blocked and is_top:
				ref_meter[d.id] += dmg * DMG_SCALE * (1.0 + gpos * 0.15)
				ground_idle = maxi(0, ground_idle - 90)
		A.G_ADVANCE:
			if not is_top:
				return
			var p := 0.30 + (skill_a - (d.s("bjj") * 0.7 + d.s("wrestling") * 0.3)) / 170.0
			if d.defend:
				p -= 0.12
			if d.busy > 0 and d.g_act == A.G_ESCAPE:
				p += 0.1
			if gpos >= GP.MOUNT:
				p -= 0.08
			if rng.randf() < clampf(p, 0.05, 0.85) and gpos < GP.BACK:
				gpos += 1
				ground_idle = 0
				_ev({"type": "advance", "who": a.id, "pos": gpos})
			else:
				_ev({"type": "advance_fail", "who": a.id})
		A.G_ESCAPE:
			if is_top:
				return
			var p := 0.30 + (skill_a - skill_d) / 170.0 - gpos * 0.035
			if d.busy > 0 and d.g_act == A.G_STRIKE:
				p += 0.08
			if d.defend:
				p -= 0.08
			if rng.randf() < clampf(p, 0.05, 0.8):
				ground_idle = 0
				if gpos == GP.GUARD:
					top = a.id
					gpos = GP.HALF
					_ev({"type": "sweep", "who": a.id})
				else:
					gpos = [GP.GUARD, GP.GUARD, GP.GUARD, GP.HALF, GP.HALF][gpos]
					_ev({"type": "escape", "who": a.id, "pos": gpos})
				for fi in f:
					fi.anim_seq += 1
			else:
				_ev({"type": "escape_fail", "who": a.id})
		A.G_STANDUP:
			if is_top:
				_stand_up(1.3)
			else:
				var p := 0.34 + (a.s("wrestling") - d.s("wrestling")) / 120.0 + (a.stamina - d.stamina) / 400.0
				if d.defend:
					p -= 0.1
				if rng.randf() < clampf(p, 0.05, 0.8):
					_stand_up(1.3)
				else:
					_ev({"type": "standup_fail", "who": a.id})
		A.G_SUB:
			var names: Array = SUB_NAMES_TOP if is_top else SUB_NAMES_BOTTOM
			var nm: String = names[gpos]
			if nm == "":
				return
			a.r.sub_att += 1
			a.tot.sub_att += 1
			var start: float = 34.0 + (a.s("bjj") - d.s("bjj")) / 3.5 + (SUB_POS_BONUS[gpos] if is_top else 0.0)
			if d.defend:
				start -= 10.0
			start += (a.stamina - d.stamina) / 10.0
			if start < 12.0:
				_ev({"type": "sub_fail", "who": a.id, "name": nm})
				return
			phase = P.SUB
			sub = {"att": a.id, "def": d.id, "name": nm, "prog": start, "t": 0, "was_top": is_top}
			for fi in f:
				fi.busy = 0
				fi.g_act = A.NONE
				fi.anim_seq += 1
			_ev({"type": "sub_start", "who": a.id, "name": nm})


# ------------------------------------------------------------------ poddanie (pojedynek)
func _step_sub(ins: Array) -> void:
	var a: Fighter = f[sub.att]
	var d: Fighter = f[sub.def]
	sub.t += 1
	var drift := 0.06 + (a.s("bjj") - d.s("bjj")) / 100.0 * 0.15 - (d.s("wrestling") - 50.0) / 2000.0
	var att_push := 2.4 * (0.6 + a.s("bjj") / 220.0) * (0.45 + a.stamina / 180.0)
	var def_push := 2.6 * (0.6 + (d.s("bjj") * 0.6 + d.s("wrestling") * 0.4) / 220.0) * (0.45 + d.stamina / 180.0)
	sub.prog += drift + float(ins[sub.att].mash) * att_push - float(ins[sub.def].mash) * def_push
	_spend(a, 0.04)
	_spend(d, 0.05)
	if sub.prog >= 100.0:
		_finish(a.id, "PODDANIE", sub.name)
		return
	if sub.prog <= 0.0 or sub.t > 330:
		_ev({"type": "sub_escape", "who": d.id, "name": sub.name})
		phase = P.GROUND
		ground_idle = 0
		if sub.was_top:
			gpos = maxi(GP.GUARD, gpos - 1)
		else:
			_spend(a, 6.0)
		for fi in f:
			fi.anim_seq += 1
		sub = {}


# ------------------------------------------------------------------ koniec, sędziowie
func _check_stoppage() -> void:
	if phase == P.OVER:
		return
	for i in 2:
		var fi: Fighter = f[i]
		var o := 1 - i
		if fi.head >= 100.0:
			_finish(o, "KO", "nokaut" if phase == P.STAND or phase == P.CLINCH else "ciosy w parterze")
			return
		if fi.body >= 100.0:
			_finish(o, "TKO", "ciosy na korpus")
			return
		if fi.legs >= 100.0:
			_finish(o, "TKO", "kopnięcia na nogi")
			return
		if ref_meter[i] > 20.0 + fi.s("chin") / 8.0 and fi.head > 50.0:
			_finish(o, "TKO", "przerwanie przez sędziego")
			return


func _finish(w: int, m: String, detail: String) -> void:
	winner = w
	method = m
	method_detail = detail
	end_round = round_no
	end_time = round_t
	phase = P.OVER
	_ev({"type": "finish", "winner": w, "method": m, "detail": detail})


func _round_points(i: int) -> float:
	var r: Dictionary = f[i].r
	return r.dmg * 1.0 + r.landed * 0.35 + r.kd * 12.0 + r.td * 4.5 + r.ctrl / 60.0 * 0.45 + r.sub_att * 3.0


func _end_round() -> void:
	var p0 := _round_points(0)
	var p1 := _round_points(1)
	for j in 3:
		var a := p0 + rng.randfn(0.0, 2.6)
		var b := p1 + rng.randfn(0.0, 2.6)
		var sc := [10, 10]
		if absf(a - b) >= 1.0:
			var w := 0 if a > b else 1
			sc[1 - w] = 9
			if absf(a - b) > 30.0 and f[w].r.kd > 0:
				sc[1 - w] = 8
		cards[j].append(sc)
	history.append({"round": round_no, "p": [p0, p1], "r0": f[0].r.duplicate(true), "r1": f[1].r.duplicate(true)})
	_ev({"type": "round_end", "round": round_no})
	if round_no >= rounds:
		_decision()
	else:
		phase = P.ROUND_OVER


func next_round() -> void:
	round_no += 1
	round_t = 0
	ref_meter = [0.0, 0.0]
	for fi in f:
		fi.stamina = minf(fi.max_stamina(), fi.stamina + 45.0)
		fi.head = maxf(0.0, fi.head - 6.0)
		fi.counter_t = 0
		fi.reset_round_stats()
	_reset_positions()
	_ev({"type": "round_start", "round": round_no})


func card_totals() -> Array:
	var out := []
	for j in 3:
		var t := [0, 0]
		for sc in cards[j]:
			t[0] += sc[0]
			t[1] += sc[1]
		out.append(t)
	return out


func _decision() -> void:
	var votes := [0, 0]
	var draws := 0
	for t in card_totals():
		if t[0] > t[1]:
			votes[0] += 1
		elif t[1] > t[0]:
			votes[1] += 1
		else:
			draws += 1
	if votes[0] == votes[1]:
		_finish(-1, "DECYZJA", "remis")
		return
	var w := 0 if votes[0] > votes[1] else 1
	var detail := "jednogłośna"
	if votes[1 - w] == 1:
		detail = "niejednogłośna"
	elif draws > 0:
		detail = "większościowa"
	_finish(w, "DECYZJA", detail)
	round_t = round_ticks


func is_over() -> bool:
	return phase == P.OVER


func result() -> Dictionary:
	return {"winner": winner, "method": method, "detail": method_detail, "round": end_round,
		"time": end_time / TPS, "cards": card_totals(), "stats": [f[0].tot.duplicate(), f[1].tot.duplicate()],
		"dmg": [[f[0].head, f[0].body, f[0].legs], [f[1].head, f[1].body, f[1].legs]]}
