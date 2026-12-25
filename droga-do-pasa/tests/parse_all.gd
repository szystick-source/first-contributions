extends SceneTree
## Ładuje wszystkie skrypty — wykrywa błędy parsowania bez uruchamiania gry.
func _init() -> void:
	var bad := 0
	for d in ["res://scripts/core", "res://scripts/fight", "res://scripts/career", "res://scripts/ui", "res://scripts/audio", "res://tests"]:
		var da := DirAccess.open(d)
		if da == null:
			continue
		for fn in da.get_files():
			if fn.ends_with(".gd"):
				var s: Script = load(d + "/" + fn)
				if s == null or not s.can_instantiate():
					printerr("BAD ", d + "/" + fn)
					bad += 1
	print("PARSE_ALL bad=", bad)
	quit(bad)
