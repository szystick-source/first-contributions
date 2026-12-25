extends Node
## Test dźwięku: każdy efekt, tłum i obie melodie są odtwarzane przez mikser Godota,
## a AudioEffectCapture na szynie Master mierzy, co naprawdę wychodzi (szczyt, RMS).
## Dodatkowo zapisuje pliki WAV do user://dzwieki/ do odsłuchu.

var cap: AudioEffectCapture
var queue: Array = []
var cur := ""
var t := 0.0
var peak := 0.0
var sumsq := 0.0
var cnt := 0
var fails := 0


func _ready() -> void:
	cap = AudioEffectCapture.new()
	cap.buffer_length = 2.0
	AudioServer.add_bus_effect(0, cap)
	DirAccess.make_dir_recursive_absolute("user://dzwieki")
	for k in Sfx.sounds.keys():
		queue.append(k)
		Sfx.sounds[k].save_to_wav("user://dzwieki/%s.wav" % k)
	queue += ["*tlum", "*menu", "*hub"]
	_next()


func _next() -> void:
	if cur != "":
		var rms := sqrt(sumsq / maxf(1, cnt))
		var ok := peak > 0.02 and peak <= 1.0
		if not ok:
			fails += 1
		print("DZWIEK %-6s szczyt=%.3f rms=%.4f probek=%d %s" % [cur, peak, rms, cnt, "OK" if ok else "BRAK/PRZESTER"])
	Sfx.music("")
	Sfx.crowd(false)
	if queue.is_empty():
		print("SOUND_RESULT: ", "PASS" if fails == 0 else "FAIL")
		Game.quit_game()
		return
	cur = queue.pop_front()
	peak = 0.0; sumsq = 0.0; cnt = 0; t = 0.0
	cap.clear_buffer()
	match cur:
		"*tlum":
			Sfx.crowd(true, 3)
			Sfx.excite(1.0)
		"*menu", "*hub":
			Sfx.cur_music = ""
			Sfx.music(cur.substr(1))
			Sfx.music_cache[cur.substr(1)].save_to_wav("user://dzwieki/muzyka_%s.wav" % cur.substr(1))
		_:
			Sfx.play(cur)


func _process(delta: float) -> void:
	var n := cap.get_frames_available()
	if n > 0:
		for f in cap.get_buffer(n):
			var a := maxf(absf(f.x), absf(f.y))
			peak = maxf(peak, a)
			sumsq += f.x * f.x
			cnt += 1
	t += delta
	if t > (2.5 if cur.begins_with("*") else 0.9):
		_next()
