extends Node
## Scena walki: pętla 60 Hz (logika) + widok 3D + HUD. Gracz to zawodnik 0.

const A := FightSim.A
const P := FightSim.P

var sim := FightSim.new()
var view: FightView
var ai: FightAI
var ai_player: FightAI       # autopilot (testy) albo null
var params := {}
var hud: FightHud
var paused := false
var break_t := 0
var over_t := 0
var buf_act := A.NONE
var buf_low := false
var buf_ttl := 0
var last_mash := ""
var advice: Array = []
var input_log: Array = []    # dla testu opóźnienia
var finished := false
static var cpu_us := 0
static var cpu_frames := 0


func _ready() -> void:
	params = Game.fight_params.duplicate(true)
	if params.is_empty():
		params = Game.quick_fight_params()
	sim.setup(params.stats0, params.stats1, params.name0, params.name1, params.rounds, int(params.get("seed", 0)), int(params.get("round_seconds", 90)))
	ai = FightAI.new(1, params.diff, params.style1, int(params.get("seed", 0)) + 99)
	if params.get("auto", false):
		ai_player = FightAI.new(0, 2, params.get("style0", "boks"), 4242)
	view = FightView.new()
	add_child(view)
	view.build(params.tier, params.look0, params.look1)
	hud = FightHud.new()
	hud.scene = self
	var layer := CanvasLayer.new()
	layer.layer = 10
	add_child(layer)
	layer.add_child(hud)
	_debug_setup()
	Sfx.music("")
	Sfx.crowd(true, params.tier)
	Sfx.play("bell")
	view.sync(sim, 0.0)


func _physics_process(_delta: float) -> void:
	if paused or finished:
		return
	if Input.is_action_just_pressed("pauza") and not params.get("auto", false):
		paused = true
		hud.show_pause()
		return
	var pin := _player_input()
	if view.hitstop > 0:
		view.hitstop -= 1
		return
	match sim.phase:
		P.ROUND_OVER:
			break_t += 1
			if break_t == 1:
				advice = Coach.advice(sim, 0, ai)
				hud.show_break(advice)
				Sfx.play("bell")
			if (break_t > 40 and Input.is_action_just_pressed("poddanie")) or Input.is_action_just_pressed("ui_accept") and break_t > 40 or (params.get("auto", false) and break_t > 60) or break_t > 60 * 30:
				break_t = 0
				hud.hide_overlay()
				sim.next_round()
				Sfx.play("bell")
			return
		P.OVER:
			over_t += 1
			if over_t == 1:
				hud.show_result(sim.result())
				Sfx.play("bell")
			if (over_t > 50 and (Input.is_action_just_pressed("ui_accept") or Input.is_action_just_pressed("poddanie"))) or (params.get("auto", false) and over_t > 90):
				finished = true
				Game.last_result = sim.result()
				Game.fight_finished(sim.result())
			return
	var tp := Time.get_ticks_usec()
	var ain := ai.decide(sim) if not params.get("passive", false) else FightSim.empty_input()
	sim.step(pin, ain)
	ai.observe(sim)
	if ai_player:
		ai_player.observe(sim)
	view.on_events(sim.events)
	Sfx.on_events(sim.events)
	hud.on_events(sim.events)
	cpu_us += Time.get_ticks_usec() - tp


func _process(delta: float) -> void:
	if paused:
		if Input.is_action_just_pressed("pauza") or Input.is_action_just_pressed("ui_accept"):
			paused = false
			hud.hide_overlay()
		return
	var t0 := Time.get_ticks_usec()
	view.sync(sim, delta)
	hud.queue_redraw()
	cpu_us += Time.get_ticks_usec() - t0
	cpu_frames += 1


func _player_input() -> Dictionary:
	if ai_player:
		return ai_player.decide(sim)
	var inp := FightSim.empty_input()
	var axis := Input.get_axis("lewo", "prawo")
	inp.move = axis
	inp.block = Input.is_action_pressed("blok")
	inp.low = Input.is_action_pressed("dol")
	inp.high = Input.is_action_pressed("gora")
	var act := A.NONE
	match sim.phase:
		P.STAND, P.CLINCH:
			if Input.is_action_just_pressed("prosty"):
				act = A.CROSS if inp.high else A.JAB
			elif Input.is_action_just_pressed("sierp"):
				act = A.UPPER if inp.high else A.HOOK
			elif Input.is_action_just_pressed("podbrodkowy"):
				act = A.UPPER
			elif Input.is_action_just_pressed("kopniecie"):
				act = A.LOW_KICK if inp.low else (A.HEAD_KICK if inp.high else A.BODY_KICK)
				inp.low = false
			elif Input.is_action_just_pressed("unik"):
				act = A.BREAK if sim.phase == P.CLINCH else A.DODGE
			elif Input.is_action_just_pressed("klincz"):
				act = A.CLINCH
			elif Input.is_action_just_pressed("obalenie"):
				act = A.TAKEDOWN
			if sim.phase == P.CLINCH and act == A.KNEE:
				pass
		P.GROUND:
			inp.low = false
			if Input.is_action_just_pressed("prosty") or Input.is_action_just_pressed("sierp"):
				act = A.G_STRIKE
			elif Input.is_action_just_pressed("gora"):
				act = A.G_ADVANCE
			elif Input.is_action_just_pressed("dol"):
				act = A.G_ESCAPE
			elif Input.is_action_just_pressed("wstan"):
				act = A.G_STANDUP
			elif Input.is_action_just_pressed("poddanie"):
				act = A.G_SUB
		P.SUB:
			var k := ""
			if Input.is_action_just_pressed("prosty"):
				k = "a"
			elif Input.is_action_just_pressed("sierp"):
				k = "b"
			if k != "" and k != last_mash:
				inp.mash = 1
				last_mash = k
			return inp
	if act != A.NONE:
		buf_act = act
		buf_low = inp.low
		buf_ttl = 8
		input_log.append({"tick": sim.tick, "msec": Time.get_ticks_usec(), "act": act, "seq": sim.f[0].anim_seq})
	if buf_ttl > 0:
		var f0: FightSim.Fighter = sim.f[0]
		var ready := false
		match sim.phase:
			P.STAND:
				ready = f0.state == FightSim.S.IDLE
			P.CLINCH, P.GROUND:
				ready = f0.busy == 0
		if ready:
			inp.act = buf_act
			inp.low = buf_low
			buf_ttl = 0
		else:
			buf_ttl -= 1
	return inp


func resume() -> void:
	paused = false


func _debug_setup() -> void:
	var g: Dictionary = Game.args
	if g.has("ground"):
		sim._go_ground(int(g.get("top", "1")), int(g.ground))
		ai_player = null
	if g.has("dmg"):
		sim.f[0].head = float(g.dmg)
		sim.f[1].head = float(g.dmg)
	if g.has("sub"):
		sim._go_ground(1, int(g.get("ground", "4")))
		sim.phase = P.SUB
		sim.sub = {"att": 1, "def": 0, "name": FightSim.SUB_NAMES_TOP[sim.gpos], "prog": 55.0, "t": 0, "was_top": true}
	if g.has("freeze"):
		set_physics_process(false)
