shader_type canvas_item;
// Kwantyzacja całego obrazu do 32-kolorowej palety z ditheringiem Bayera 4x4.
uniform sampler2D screen_tex : hint_screen_texture, filter_nearest;
uniform vec3 pal[32];
uniform float dither_amount = 0.55;

const float bayer[16] = float[](0.0, 8.0, 2.0, 10.0, 12.0, 4.0, 14.0, 6.0, 3.0, 11.0, 1.0, 9.0, 15.0, 7.0, 13.0, 5.0);

float dist2(vec3 a, vec3 b) {
	vec3 d = a - b;
	// waga percepcyjna
	return d.r * d.r * 0.30 + d.g * d.g * 0.59 + d.b * d.b * 0.11;
}

void fragment() {
	vec3 col = texture(screen_tex, SCREEN_UV).rgb;
	float best = 1e9; float second = 1e9;
	int bi = 0; int si = 0;
	for (int i = 0; i < 32; i++) {
		float d = dist2(col, pal[i]);
		if (d < best) { second = best; si = bi; best = d; bi = i; }
		else if (d < second) { second = d; si = i; }
	}
	// dithering między dwoma najbliższymi kolorami
	ivec2 p = ivec2(FRAGCOORD.xy) % 4;
	float th = (bayer[p.y * 4 + p.x] + 0.5) / 16.0;
	float sb = sqrt(best); float ss = sqrt(second);
	float t = sb / max(sb + ss, 1e-5); // 0 = dokładnie best, 0.5 = pośrodku
	vec3 outc = pal[bi];
	if (t * 2.0 * dither_amount > th) { outc = pal[si]; }
	COLOR = vec4(outc, 1.0);
}
