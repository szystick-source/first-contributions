extends Node
## Autopilot: przechodzi całą karierę przez PRAWDZIWE sceny (kreator → tydzień → walki 3D → wynik → podsumowanie).

func _ready() -> void:
	Game.autopilot = true
	Engine.time_scale = float(Game.args.get("speed", "8"))
	Engine.max_physics_steps_per_frame = 40
	Game.goto("res://scripts/ui/creator.gd")
