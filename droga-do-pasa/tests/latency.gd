extends Node
## Kryterium 4: czas od wciśnięcia klawisza (prawdziwe zdarzenie InputEventKey) do narysowania klatki z nową pozą.

var fight: Node
var t_press := 0
var waiting := false
var samples: Array = []
var frame := 0
var press_frame := 0
var frames_lat: Array = []
var frame_ms: Array = []
var _last := 0

func _ready() -> void:
	Game.fight_params = Game.quick_fight_params(3)
	Game.fight_params.passive = true
	fight = load("res://scripts/fight/fight_scene.gd").new()
	add_child(fight)

func _key(pressed: bool) -> void:
	var e := InputEventKey.new()
	e.physical_keycode = KEY_J
	e.keycode = KEY_J
	e.pressed = pressed
	Input.parse_input_event(e)

func _process(_d: float) -> void:
	frame += 1
	var now := Time.get_ticks_usec()
	if _last > 0:
		frame_ms.append((now - _last) / 1000.0)
	_last = now
	if frame < 60:
		return
	if not waiting and frame % 40 == 0:
		_key(true)
		t_press = Time.get_ticks_usec()
		press_frame = frame
		waiting = true
		return
	if waiting and frame == press_frame + 2:
		_key(false)
	if waiting and fight.view.last_pose_state[0] == FightSim.S.ATTACK:
		waiting = false
		await RenderingServer.frame_post_draw
		samples.append((Time.get_ticks_usec() - t_press) / 1000.0)
		frames_lat.append(frame - press_frame)
		if samples.size() >= 20:
			var mx := 0.0
			var tot := 0.0
			for s in samples:
				mx = maxf(mx, s)
				tot += s
			var ft := 0.0
			for x in frame_ms:
				ft += x
			ft /= maxf(1, frame_ms.size())
			print("LATENCY samples=%d avg_ms=%.1f max_ms=%.1f klatek_maks=%d sr_czas_klatki_ms=%.1f => przy 60 FPS: %.1f ms" % [samples.size(), tot / samples.size(), mx, frames_lat.max(), ft, (frames_lat.max() + 1) * 1000.0 / 60.0])
			print("LATENCY_RESULT: ", "PASS" if mx <= 100.0 else "FAIL")
			get_tree().quit()
	if waiting and frame > press_frame + 60:
		print("LATENCY: brak reakcji")
		waiting = false
