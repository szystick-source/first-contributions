class_name FightAI
extends RefCounted
## Sterownik AI. Widzi stan przeciwnika z opóźnieniem (czas reakcji), ma styl i poziom trudności,
## zapamiętuje nawyki przeciwnika (częstość i sekwencje akcji) i na nie odpowiada.

const A := FightSim.A
const S := FightSim.S
const P := FightSim.P

const STYLES := {
	"boks":      {"w": {A.JAB: 3.0, A.CROSS: 3.0, A.HOOK: 2.4, A.UPPER: 1.3, A.LOW_KICK: 0.3, A.BODY_KICK: 0.15, A.HEAD_KICK: 0.05, A.CLINCH: 0.25, A.TAKEDOWN: 0.12}, "dist": 0.98, "aggr": 1.1, "ground": "strike"},
	"muay thai": {"w": {A.JAB: 1.6, A.CROSS: 1.6, A.HOOK: 1.1, A.UPPER: 0.6, A.LOW_KICK: 2.4, A.BODY_KICK: 1.9, A.HEAD_KICK: 0.8, A.CLINCH: 0.9, A.TAKEDOWN: 0.12}, "dist": 1.22, "aggr": 1.0, "ground": "stand"},
	"zapasy":    {"w": {A.JAB: 1.6, A.CROSS: 1.3, A.HOOK: 1.0, A.UPPER: 0.4, A.LOW_KICK: 0.5, A.BODY_KICK: 0.2, A.HEAD_KICK: 0.05, A.CLINCH: 0.9, A.TAKEDOWN: 2.6}, "dist": 1.1, "aggr": 1.0, "ground": "gnp"},
	"bjj":       {"w": {A.JAB: 1.3, A.CROSS: 1.0, A.HOOK: 0.6, A.UPPER: 0.3, A.LOW_KICK: 0.7, A.BODY_KICK: 0.3, A.HEAD_KICK: 0.1, A.CLINCH: 1.0, A.TAKEDOWN: 1.7}, "dist": 1.15, "aggr": 0.9, "ground": "sub"},
}
const STYLE_NAMES := ["boks", "zapasy", "bjj", "muay thai"]
# 0 łatwy, 1 normalny, 2 trudny
const REACT := [24, 15, 9]
const DEF_SKILL := [0.30, 0.52, 0.74]
const MASH_RATE := [5.0, 7.0, 8.6]
const LEARN := [0.35, 0.7, 1.0]

var me := 1
var diff := 1
var style := "boks"
var rng := RandomNumberGenerator.new()
var opp_hist: Array = []       # bufor stanu przeciwnika (opóźnienie percepcji)
var habit := {}                # akcja -> liczba
var bigram := {}               # "poprzednia>następna" -> liczba
var opp_last_act := -1
var opp_total := 0
var td_seen := 0
var seen_seq := -1
var defense_plan := -1         # zaplanowana obrona
var plan_t := 0
var want_act := -1
var want_low := false
var move_bias := 0.0
var move_t := 0
var mash_acc := 0.0
var cooldown := 0
var sprawl_hold := 0
var learned_note := ""


func _init(me_ := 1, diff_ := 1, style_ := "boks", seed_ := 0) -> void:
	me = me_
	diff = diff_
	style = style_ if STYLES.has(style_) else "boks"
	rng.seed = seed_ if seed_ != 0 else randi()


func observe(sim: FightSim) -> void:
	var o: FightSim.Fighter = sim.f[1 - me]
	opp_hist.append({"state": o.state, "atk": o.atk, "seq": o.anim_seq, "g": o.g_act, "t": o.t})
	if opp_hist.size() > 40:
		opp_hist.pop_front()
	# nauka nawyków: zapisuj każdą nową akcję przeciwnika
	for e in sim.events:
		if e.get("who", -2) != 1 - me:
			continue
		var act := -1
		if e.type == "attack":
			act = e.act
		elif e.type == "shoot":
			act = A.TAKEDOWN
		elif e.type == "dodge_start":
			act = A.DODGE
		if act >= 0:
			habit[act] = float(habit.get(act, 0.0)) + 1.0
			if opp_last_act >= 0:
				var k := "%d>%d" % [opp_last_act, act]
				bigram[k] = float(bigram.get(k, 0.0)) + 1.0
			opp_last_act = act
			opp_total += 1
			if act == A.TAKEDOWN:
				td_seen += 1


func _seen() -> Dictionary:
	var lag: int = REACT[diff]
	var idx := opp_hist.size() - 1 - lag
	if idx < 0:
		return {"state": S.IDLE, "atk": A.NONE, "seq": -1, "g": A.NONE, "t": 0}
	return opp_hist[idx]


func predict() -> Dictionary:
	## Najbardziej prawdopodobna następna akcja przeciwnika (z nawyków i sekwencji).
	if opp_total < 6:
		return {"act": -1, "p": 0.0}
	var scores := {}
	var tot := 0.0
	for k in habit:
		scores[k] = habit[k]
		tot += habit[k]
	if opp_last_act >= 0:
		for k in bigram:
			var parts: PackedStringArray = k.split(">")
			if int(parts[0]) == opp_last_act:
				scores[int(parts[1])] = float(scores.get(int(parts[1]), 0.0)) + bigram[k] * 2.0
				tot += bigram[k] * 2.0
	var best := -1
	var bp := 0.0
	for k in scores:
		if scores[k] > bp:
			bp = scores[k]
			best = k
	return {"act": best, "p": bp / maxf(tot, 1.0)}


func note() -> String:
	var pr := predict()
	if pr.act >= 0 and pr.p > 0.3 and FightSim.ACT_NAMES.has(pr.act):
		return "Rywal czyta Twój %s (%d%%)" % [FightSim.ACT_NAMES[pr.act], int(pr.p * 100)]
	return ""


func decide(sim: FightSim) -> Dictionary:
	var inp := FightSim.empty_input()
	var mf: FightSim.Fighter = sim.f[me]
	var of: FightSim.Fighter = sim.f[1 - me]
	if cooldown > 0:
		cooldown -= 1
	match sim.phase:
		P.STAND:
			_stand(sim, mf, of, inp)
		P.CLINCH:
			_clinch(sim, mf, of, inp)
		P.GROUND:
			_ground(sim, mf, of, inp)
		P.SUB:
			_sub(sim, mf, inp)
	return inp


func _stand(sim: FightSim, mf: FightSim.Fighter, of: FightSim.Fighter, inp: Dictionary) -> void:
	var st: Dictionary = STYLES[style]
	var d := absf(sim.dist())
	var seen := _seen()
	if sprawl_hold > 0:
		sprawl_hold -= 1
		inp.block = true
		inp.move = -1.0
		return
	if mf.state != S.IDLE:
		return
	if of.state == S.DOWN and mf.follow_ok > 0:
		if st.ground != "stand" and rng.randf() < 0.08:
			inp.act = A.TAKEDOWN
		return
	# --- obrona przed widzianym atakiem
	if seen.seq != seen_seq and (seen.state == S.ATTACK or seen.state == S.SHOOT):
		seen_seq = seen.seq
		var dskill: float = DEF_SKILL[diff] * (0.85 + mf.s("defense") / 350.0)
		var pr := predict()
		var act_seen: int = A.TAKEDOWN if seen.state == S.SHOOT else seen.atk
		if pr.act == act_seen:
			dskill += pr.p * 0.35 * LEARN[diff]
		if rng.randf() < dskill and of.state in [S.ATTACK, S.SHOOT]:
			if seen.state == S.SHOOT:
				var tdd: float = 0.5 + td_seen * 0.08 * LEARN[diff]
				if rng.randf() < tdd:
					sprawl_hold = 18
					inp.block = true
					inp.move = -1.0
					return
			elif act_seen in [A.JAB, A.CROSS, A.HOOK, A.UPPER] and rng.randf() < 0.35 + 0.15 * diff:
				inp.act = A.DODGE
				return
			elif act_seen == A.LOW_KICK:
				inp.move = -1.0
				return
			else:
				defense_plan = 1
				plan_t = 22
	if defense_plan == 1 and plan_t > 0:
		plan_t -= 1
		inp.block = true
		if of.state != S.ATTACK and plan_t < 14:
			defense_plan = -1
		return
	# --- przewidywanie: krótki blok gdy przeciwnik w zasięgu i ma przewidywalny nawyk
	var pr2 := predict()
	if pr2.p > 0.32 and d < 1.3 and rng.randf() < 0.012 * LEARN[diff] * (1 + diff):
		defense_plan = 1
		plan_t = 16
		inp.block = true
		return
	# --- kontra po uniku
	if mf.counter_t > 0 and d < 1.1:
		inp.act = A.CROSS if rng.randf() < 0.5 else A.HOOK
		return
	# --- atak
	var stam_ok := mf.stamina > 18.0 or rng.randf() < 0.2
	if want_act < 0 and cooldown == 0 and stam_ok:
		var rate: float = 0.05 * st.aggr * (0.7 + 0.15 * diff) * (0.4 + mf.stamina / 140.0)
		if rng.randf() < rate * 3.0:
			want_act = _pick(st.w, mf, of)
			want_low = rng.randf() < 0.2
	if want_act >= 0:
		var rng_need := 1.05
		if FightSim.ATK.has(want_act):
			rng_need = FightSim.ATK[want_act].range
		elif want_act == A.CLINCH:
			rng_need = 1.0
		elif want_act == A.TAKEDOWN:
			rng_need = 1.4
		if d <= rng_need - 0.04:
			inp.act = want_act
			inp.low = want_low
			want_act = -1
			cooldown = int(rng.randi_range(4, 16) * (1.4 - diff * 0.2))
			return
		inp.move = 1.0
		if rng.randf() < 0.006:
			want_act = -1
		return
	# --- ruch: utrzymuj preferowany dystans z lekkim krążeniem
	move_t -= 1
	if move_t <= 0:
		move_t = rng.randi_range(10, 30)
		move_bias = rng.randf_range(-0.6, 0.6)
	var pref: float = st.dist + (0.25 if mf.stamina < 25 else 0.0)
	if d > pref + 0.25:
		inp.move = 0.8
	elif d < pref - 0.3:
		inp.move = -0.8
	else:
		inp.move = move_bias
	if mf.stamina < 20 and rng.randf() < 0.3:
		inp.block = true


func _pick(w: Dictionary, mf: FightSim.Fighter, of: FightSim.Fighter) -> int:
	var tot := 0.0
	var ww := {}
	for k in w:
		var v: float = w[k]
		if k in [A.LOW_KICK, A.BODY_KICK, A.HEAD_KICK]:
			v *= 0.5 + mf.s("kicks") / 100.0
		if k == A.TAKEDOWN:
			v *= 0.4 + (mf.s("wrestling") - of.s("wrestling") * 0.5) / 80.0
			if habit.get(A.TAKEDOWN, 0.0) > 3:
				v *= 1.0
		if k == A.HEAD_KICK and of.head > 50:
			v *= 1.6
		if mf.stamina < 30 and k in [A.HEAD_KICK, A.BODY_KICK, A.TAKEDOWN]:
			v *= 0.4
		v = maxf(v, 0.01)
		ww[k] = v
		tot += v
	var r := rng.randf() * tot
	for k in ww:
		r -= ww[k]
		if r <= 0:
			return k
	return A.JAB


func _clinch(sim: FightSim, mf: FightSim.Fighter, of: FightSim.Fighter, inp: Dictionary) -> void:
	if mf.busy > 0:
		return
	var st: Dictionary = STYLES[style]
	var seen := _seen()
	if seen.g == A.KNEE and rng.randf() < DEF_SKILL[diff] * 0.4:
		inp.block = true
		return
	if rng.randf() > 0.06 + 0.02 * diff:
		return
	var r := rng.randf()
	var td_w := 0.15 + mf.s("wrestling") / 300.0 + (0.3 if st.ground in ["gnp", "sub"] else 0.0)
	var brk := 0.12 + (0.25 if st.ground == "stand" and of.s("wrestling") > mf.s("wrestling") else 0.0)
	if r < td_w:
		inp.act = A.TAKEDOWN
	elif r < td_w + brk:
		inp.act = A.BREAK
	else:
		inp.act = A.KNEE if rng.randf() < 0.6 else A.HOOK
		inp.low = rng.randf() < 0.6


func _ground(sim: FightSim, mf: FightSim.Fighter, of: FightSim.Fighter, inp: Dictionary) -> void:
	if mf.busy > 0:
		return
	var st: Dictionary = STYLES[style]
	var is_top := sim.top == me
	var seen := _seen()
	# obrona: gdy widzimy, że przeciwnik coś robi
	if seen.g != A.NONE and rng.randf() < DEF_SKILL[diff] * 0.35 and not is_top:
		inp.block = true
		return
	if seen.g == A.G_ESCAPE and is_top and rng.randf() < DEF_SKILL[diff] * 0.3:
		inp.block = true
		return
	if rng.randf() > 0.07 + 0.025 * diff:
		return
	var pos := sim.gpos
	var my_grap := mf.s("bjj") * 0.5 + mf.s("wrestling") * 0.5
	var op_grap := of.s("bjj") * 0.5 + of.s("wrestling") * 0.5
	if is_top:
		var w := {A.G_STRIKE: 3.0, A.G_ADVANCE: 1.5, A.G_SUB: 0.0, A.G_STANDUP: 0.1}
		match st.ground:
			"sub":
				w[A.G_ADVANCE] = 2.5
				w[A.G_SUB] = 2.5 if pos >= FightSim.GP.HALF else 0.0
			"gnp":
				w[A.G_STRIKE] = 4.0
				w[A.G_ADVANCE] = 2.0
				w[A.G_SUB] = 0.6 if pos >= FightSim.GP.SIDE else 0.0
			"stand", "strike":
				if my_grap < op_grap:
					w[A.G_STANDUP] = 2.0
		if FightSim.SUB_NAMES_TOP[pos] == "":
			w[A.G_SUB] = 0.0
		if pos == FightSim.GP.BACK:
			w[A.G_ADVANCE] = 0.0
			w[A.G_SUB] *= 2.0
		inp.act = _wpick(w)
	else:
		var w := {A.G_ESCAPE: 2.0, A.G_STANDUP: 1.0, A.G_STRIKE: 0.6, A.G_SUB: 0.0}
		if pos > FightSim.GP.HALF:
			w[A.G_STANDUP] = 0.0
			w[A.G_STRIKE] = 0.0
		if st.ground == "sub" and FightSim.SUB_NAMES_BOTTOM[pos] != "":
			w[A.G_SUB] = 2.0
		elif FightSim.SUB_NAMES_BOTTOM[pos] != "" and mf.s("bjj") > of.s("bjj") + 10:
			w[A.G_SUB] = 0.6
		if st.ground in ["stand", "strike"]:
			w[A.G_STANDUP] *= 2.0
		inp.act = _wpick(w)


func _wpick(w: Dictionary) -> int:
	var tot := 0.0
	for k in w:
		tot += w[k]
	var r := rng.randf() * tot
	for k in w:
		r -= w[k]
		if r <= 0:
			return k
	return A.NONE


func _sub(sim: FightSim, mf: FightSim.Fighter, inp: Dictionary) -> void:
	var rate: float = MASH_RATE[diff] * (0.75 + mf.s("bjj") / 200.0)
	mash_acc += rate / FightSim.TPS
	if mash_acc >= 1.0:
		mash_acc -= 1.0
		inp.mash = 1
