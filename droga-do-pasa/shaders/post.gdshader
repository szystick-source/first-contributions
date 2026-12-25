shader_type canvas_item;
// Kwantyzacja całego obrazu do 32-kolorowej palety z ditheringiem Bayera 4x4.
// LUT 32x32x32 (assets/pal_lut.png): R = najbliższy kolor, G = drugi najbliższy, B = proporcja odległości.
uniform sampler2D screen_tex : hint_screen_texture, filter_nearest;
uniform sampler2D lut : filter_nearest;
uniform vec3 pal[32];
uniform float dither_amount = 0.55;

const float bayer[16] = float[](0.0, 8.0, 2.0, 10.0, 12.0, 4.0, 14.0, 6.0, 3.0, 11.0, 1.0, 9.0, 15.0, 7.0, 13.0, 5.0);

void fragment() {
	vec3 col = clamp(texture(screen_tex, SCREEN_UV).rgb, 0.0, 1.0);
	ivec3 q = ivec3(floor(col * 31.0 + 0.5));
	vec4 e = texelFetch(lut, ivec2(q.b * 32 + q.r, q.g), 0);
	int bi = int(e.r * 255.0 + 0.5) / 8;
	int si = int(e.g * 255.0 + 0.5) / 8;
	ivec2 p = ivec2(FRAGCOORD.xy) % 4;
	float th = (bayer[p.y * 4 + p.x] + 0.5) / 16.0;
	vec3 outc = (e.b * 2.0 * dither_amount > th) ? pal[si] : pal[bi];
	COLOR = vec4(outc, 1.0);
}
