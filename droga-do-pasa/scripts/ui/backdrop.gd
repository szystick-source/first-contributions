class_name Backdrop
extends Node3D
## Tło 3D dla menu: arena + postaci w gardzie (12 kl./s).

var arena: Arena
var models: Array = []
var cam: Camera3D
var _t := 0.0
var _f := 0

func setup(tier: int, looks: Array, xs: Array, cam_x := 0.0) -> void:
	arena = Arena.new()
	add_child(arena)
	arena.build(tier)
	for i in looks.size():
		var m := FighterModel.new()
		add_child(m)
		m.build(looks[i])
		m.position.x = xs[i]
		m.set_facing(1.0 if i % 2 == 0 else -1.0)
		models.append(m)
	cam = Camera3D.new()
	cam.projection = Camera3D.PROJECTION_ORTHOGONAL
	cam.size = FightView.CAM_SIZE
	cam.position = Vector3(cam_x, 2.25, 12.0)
	cam.rotation_degrees = Vector3(-6, 0, 0)
	add_child(cam)
	cam.current = true

func rebuild_model(i: int, look: Dictionary) -> void:
	models[i].build(look)

func _process(delta: float) -> void:
	_t += delta
	arena.animate(delta, 0.2)
	var f := int(_t * 12.0)
	if f != _f:
		_f = f
		for i in models.size():
			models[i].apply_pose(Poses.get_pose("guard" if (f / 3 + i) % 2 == 0 else "guard_b"))
