extends Node
## Dźwięk i muzyka generowane proceduralnie (własna synteza — bez zewnętrznych plików).

const RATE := 22050
var sounds := {}
var players: Array = []
var crowd_p: AudioStreamPlayer
var music_p: AudioStreamPlayer
var music_cache := {}
var cur_music := ""
var crowd_level := 0.0
var crowd_target := -80.0
var _rng := RandomNumberGenerator.new()


func _ready() -> void:
	process_mode = Node.PROCESS_MODE_ALWAYS
	_rng.seed = 99
	sounds.punch = _make(0.16, func(t, i): return _noise() * exp(-t * 38.0) * 0.7 + sin(TAU * 95.0 * t) * exp(-t * 22.0) * 0.8)
	sounds.heavy = _make(0.32, func(t, i): return _noise() * exp(-t * 20.0) * 0.8 + sin(TAU * (70.0 - t * 60.0) * t) * exp(-t * 9.0) * 1.0)
	sounds.kick = _make(0.22, func(t, i): return _lp_noise(0.25) * exp(-t * 25.0) * 0.9 + sin(TAU * 62.0 * t) * exp(-t * 14.0) * 0.9)
	sounds.block = _make(0.1, func(t, i): return _lp_noise(0.5) * exp(-t * 60.0) * 0.6 + sin(TAU * 180.0 * t) * exp(-t * 40.0) * 0.3)
	sounds.whoosh = _make(0.14, func(t, i): return _lp_noise(0.15 + t * 2.0) * sin(PI * t / 0.14) * 0.45)
	sounds.thud = _make(0.4, func(t, i): return _lp_noise(0.08) * exp(-t * 10.0) * 1.0 + sin(TAU * 48.0 * t) * exp(-t * 8.0) * 0.9)
	sounds.bell = _make(1.6, func(t, i): return (sin(TAU * 830.0 * t) * 0.5 + sin(TAU * 1245.0 * t) * 0.3 + sin(TAU * 2210.0 * t) * 0.2) * exp(-t * 2.6) * 0.6)
	sounds.click = _make(0.05, func(t, i): return (1.0 if fmod(t * 1200.0, 1.0) < 0.5 else -1.0) * exp(-t * 70.0) * 0.25)
	sounds.train = _make(0.2, func(t, i): return (1.0 if fmod(t * (440.0 + t * 900.0), 1.0) < 0.5 else -1.0) * exp(-t * 14.0) * 0.18)
	sounds.week = _make(0.45, func(t, i): return (1.0 if fmod(t * (523.0 if t < 0.15 else (659.0 if t < 0.3 else 784.0)), 1.0) < 0.5 else -1.0) * 0.15 * exp(-fmod(t, 0.15) * 12.0))
	sounds.roar = _make(1.8, func(t, i): return _lp_noise(0.12) * minf(1.0, t * 6.0) * exp(-t * 1.4) * 1.0)
	for k in 10:
		var p := AudioStreamPlayer.new()
		add_child(p)
		players.append(p)
	crowd_p = AudioStreamPlayer.new()
	var cw := _make(3.0, func(t, i): return _lp_noise(0.06) * (0.6 + 0.25 * sin(TAU * 0.33 * t) + 0.15 * sin(TAU * 1.0 * t + 1.0)))
	cw.loop_mode = AudioStreamWAV.LOOP_FORWARD
	cw.loop_end = int(3.0 * RATE)
	crowd_p.stream = cw
	crowd_p.volume_db = -80
	add_child(crowd_p)
	music_p = AudioStreamPlayer.new()
	music_p.volume_db = -14
	add_child(music_p)


var _lp := 0.0
func _noise() -> float:
	return _rng.randf_range(-1.0, 1.0)


func _lp_noise(a: float) -> float:
	_lp += (_noise() - _lp) * clampf(a, 0.01, 1.0)
	return _lp * 2.0


func _make(dur: float, f: Callable) -> AudioStreamWAV:
	var n := int(dur * RATE)
	var data := PackedByteArray()
	data.resize(n * 2)
	_lp = 0.0
	for i in n:
		var v: float = clampf(f.call(float(i) / RATE, i), -1.0, 1.0)
		data.encode_s16(i * 2, int(v * 30000.0))
	var w := AudioStreamWAV.new()
	w.format = AudioStreamWAV.FORMAT_16_BITS
	w.mix_rate = RATE
	w.stereo = false
	w.data = data
	return w


func play(n: String, vol := 0.0, pitch := 1.0) -> void:
	if not sounds.has(n):
		return
	for p in players:
		if not p.playing:
			p.stream = sounds[n]
			p.volume_db = vol
			p.pitch_scale = pitch * _rng.randf_range(0.94, 1.06)
			p.play()
			return


func crowd(on: bool, tier := 1) -> void:
	if on:
		crowd_target = [-26.0, -18.0, -12.0, -9.0][clampi(tier, 0, 3)]
		if not crowd_p.playing:
			crowd_p.play()
	else:
		crowd_target = -80.0


func excite(amount: float) -> void:
	crowd_level = minf(crowd_level + amount, 10.0)


func _process(delta: float) -> void:
	crowd_level = maxf(0.0, crowd_level - delta * 3.0)
	var tgt := crowd_target + crowd_level
	crowd_p.volume_db = lerpf(crowd_p.volume_db, tgt, minf(1.0, delta * 3.0))
	if crowd_target <= -79.0 and crowd_p.volume_db < -60.0 and crowd_p.playing:
		crowd_p.stop()


func on_events(evs: Array) -> void:
	for e in evs:
		match e.type:
			"hit":
				if e.blocked:
					play("block", -6.0)
				elif e.heavy:
					play("heavy", 0.0)
					excite(5.0)
				elif e.zone == "legs" or e.act in [FightSim.A.LOW_KICK, FightSim.A.BODY_KICK, FightSim.A.HEAD_KICK, FightSim.A.KNEE]:
					play("kick", -3.0)
				else:
					play("punch", -4.0)
			"whiff", "dodge_start":
				play("whoosh", -10.0)
			"knockdown":
				play("heavy", 2.0, 0.8)
				play("roar", -4.0)
				excite(9.0)
			"takedown", "sweep":
				play("thud", -2.0)
				excite(4.0)
			"sub_start":
				excite(6.0)
				play("roar", -12.0, 1.2)
			"finish":
				play("roar", 0.0)
				excite(10.0)


# ------------------------------------------------------------------ muzyka (chiptune)
func music(n: String) -> void:
	if n == cur_music:
		return
	cur_music = n
	if n == "":
		music_p.stop()
		return
	if not music_cache.has(n):
		music_cache[n] = _compose(n)
	music_p.stream = music_cache[n]
	music_p.play()
	crowd(false)


func _compose(n: String) -> AudioStreamWAV:
	var bpm := 112.0 if n == "menu" else 96.0
	var root_n := 45 if n == "menu" else 43  # A2 / G2
	var prog := [0, -4, -2, -5] if n == "menu" else [0, 3, -2, 5]
	var beat := 60.0 / bpm
	var bars := 8
	var dur := bars * 4 * beat
	var total := int(dur * RATE)
	var data := PackedByteArray()
	data.resize(total * 2)
	var arp := [0, 3, 7, 12, 7, 3]
	for i in total:
		var t := float(i) / RATE
		var b := int(t / beat)
		var bar := (b / 4) % prog.size()
		var chord: int = root_n + prog[bar]
		var tb := fmod(t, beat)
		# bas: ósemki
		var bass_f := _mtof(chord - 12 + (12 if int(t / (beat / 2)) % 4 == 3 else 0))
		var bass := (1.0 if fmod(t * bass_f, 1.0) < 0.5 else -1.0) * 0.16 * exp(-fmod(t, beat / 2.0) * 3.0)
		# arpeggio: szesnastki, puls 25%
		var step := int(t / (beat / 4.0))
		var af := _mtof(chord + 12 + arp[step % arp.size()])
		var ap := fmod(t, beat / 4.0)
		var arpv := (1.0 if fmod(t * af, 1.0) < 0.25 else -1.0) * 0.07 * exp(-ap * 10.0)
		# perkusja: stopa na 1 i 3, werbel szum na 2 i 4, hi-hat
		var kick := sin(TAU * (55.0 + 80.0 * exp(-tb * 30.0)) * tb) * exp(-tb * 10.0) * 0.35 if b % 2 == 0 else 0.0
		var snare := _noise() * exp(-tb * 18.0) * 0.12 if b % 2 == 1 else 0.0
		var hat := _noise() * exp(-fmod(t, beat / 2.0) * 60.0) * 0.04
		var v := clampf(bass + arpv + kick + snare + hat, -1.0, 1.0)
		data.encode_s16(i * 2, int(v * 26000.0))
	var w := AudioStreamWAV.new()
	w.format = AudioStreamWAV.FORMAT_16_BITS
	w.mix_rate = RATE
	w.data = data
	w.loop_mode = AudioStreamWAV.LOOP_FORWARD
	w.loop_end = total
	return w


func _mtof(m: int) -> float:
	return 440.0 * pow(2.0, (m - 69) / 12.0)


func shutdown() -> void:
	for p in players + [crowd_p, music_p]:
		p.stop()
		p.stream = null
	music_cache.clear()
	sounds.clear()


func _exit_tree() -> void:
	shutdown()
