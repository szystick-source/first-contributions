class_name Coach
extends RefCounted
## Rady trenera między rundami — na podstawie statystyk ostatniej rundy.

static func advice(sim: FightSim, me: int, ai: FightAI) -> Array:
	var out: Array = []
	var f: FightSim.Fighter = sim.f[me]
	var o: FightSim.Fighter = sim.f[1 - me]
	var r: Dictionary = f.r
	var ro: Dictionary = o.r
	var hist: Dictionary = sim.history[-1] if sim.history.size() > 0 else {}
	if not hist.is_empty():
		var p: Array = hist.p
		if p[me] > p[1 - me] + 3:
			out.append("Tę rundę masz u sędziów. Tak trzymaj!")
		elif p[1 - me] > p[me] + 3:
			out.append("Przegrałeś tę rundę. Musisz przycisnąć!")
		else:
			out.append("Runda na styku — każdy cios się liczy.")
	if r.taken_head > 10 and r.blocked < 3:
		out.append("Ręce wyżej! Blokuj (Spacja), gdy rywal zaczyna cios.")
	if r.taken_legs > 6:
		out.append("Łapiesz low kicki. Odchodź do tyłu albo kontruj prostym.")
	if ro.td > 0 and r.td_att == 0:
		out.append("Broń obaleń: cofnij się lub trzymaj blok, gdy rywal nurkuje.")
	if f.stamina < 45:
		out.append("Kondycja leci. Mniej kopnięć, więcej prostych.")
	if o.head > 55:
		out.append("Rywal jest naruszony! Szukaj sierpa lub kopnięcia na głowę.")
	if o.legs > 50:
		out.append("Jego noga siada — dalej low kicki!")
	if ro.ctrl > 600:
		out.append("W parterze: S = ucieczka, Q = wstawanie. Nie leż płasko!")
	var note := ai.note() if ai else ""
	if note != "":
		out.append(note + ". Zmieniaj ciosy!")
	if f.s("wrestling") > o.s("wrestling") + 8 and r.td_att == 0:
		out.append("Jesteś lepszym zapaśnikiem. Obalaj (O)!")
	if out.size() < 3:
		out.append("Prosty otwiera drogę do mocniejszych ciosów.")
	return out.slice(0, 4)
