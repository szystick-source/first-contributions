class_name Outline
extends RefCounted
## Kontur 1 px metodą odwróconej skorupy (back-face hull) o grubości jednego piksela kamery.

static var _m: ShaderMaterial

static func material() -> ShaderMaterial:
	if _m == null:
		var sh := Shader.new()
		sh.code = """
shader_type spatial;
render_mode unshaded, cull_front, shadows_disabled;
uniform float grow = 0.0165;
uniform vec4 col : source_color = vec4(0.027, 0.024, 0.051, 1.0);
void vertex() { VERTEX += NORMAL * grow; }
void fragment() { ALBEDO = col.rgb; }
"""
		_m = ShaderMaterial.new()
		_m.shader = sh
	return _m
