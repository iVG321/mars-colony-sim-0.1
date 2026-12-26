shader_type canvas_item;
// The tech map's dust storm: brown dust drifting over the page, a clear hole round every box that is known, and soft shapes where the others wait.
// One pass over the page, and only while it is open.
render_mode unshaded;

const int MOST = 48;
uniform vec2 page = vec2(1000.0, 700.0);   // px
uniform vec2 drift = vec2(0.0);            // px: the dust is out there, so it moves with the page
uniform int boxes = 0;
uniform vec4 box[MOST];                    // centre and half size, px
uniform vec3 look[MOST];                   // how far its hole is open, how clear its shape is in the dust, how far away it is (0 next, 1 far)
uniform vec3 clear_ink : source_color = vec3(0.055, 0.070, 0.085);
uniform vec3 dust_dark : source_color = vec3(0.190, 0.135, 0.112);
uniform vec3 dust_light : source_color = vec3(0.440, 0.285, 0.200);

float hash(vec2 p) { p = fract(p * vec2(123.34, 456.21)); p += dot(p, p + 45.32); return fract(p.x * p.y); }
float noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}
float cloud(vec2 p) {
	float v = 0.0, a = 0.5;
	for (int k = 0; k < 4; k++) { v += a * noise(p); p = p * 2.03 + vec2(17.1, 9.2); a *= 0.5; }
	return v / 0.9375;
}
float soft_box(vec2 p, vec2 h, float blur) {
	vec2 e = smoothstep(vec2(-blur), vec2(blur), h - abs(p));
	return e.x * e.y;
}

void fragment() {
	vec2 at = UV * page, p = (at + drift) / 260.0;
	float t = TIME * 0.035;
	vec2 bend = vec2(cloud(p * 0.7 + vec2(t, 3.0)), cloud(p * 0.7 + vec2(8.0, -t * 0.6))) - 0.5;
	float dust = cloud(vec2(p.x * 0.8, p.y * 1.25) + bend * 1.6 + vec2(t * 1.7, t * 0.25));
	float veil = cloud(p * 2.6 + bend + vec2(t * 4.5, t));
	float d = clamp((dust - 0.28) * 1.75, 0.0, 1.0) * 0.8 + veil * 0.2;
	vec3 col = mix(dust_dark, dust_light, d);

	float open = 0.0, shape = 0.0, words = 0.0;
	for (int i = 0; i < boxes; i++) {
		vec2 o = at - box[i].xy, h = box[i].zw;
		if (look[i].x > 0.0) {
			// an oval round the box, its edge eaten by the dust
			float r = length(o / (h * vec2(1.0, 1.0) + vec2(h.x * 0.95, h.x * 0.80) * (0.35 + 0.65 * look[i].x)));
			r += (dust - 0.5) * 0.55 + (veil - 0.5) * 0.18;
			float hole = (1.0 - smoothstep(0.62, 1.22, r)) * smoothstep(0.0, 0.45, look[i].x);
			open = 1.0 - (1.0 - open) * (1.0 - hole);
		}
		if (look[i].y > 0.0) {
			float blur = mix(9.0, 16.0, look[i].z);
			vec2 b = h * 0.92;
			shape = max(shape, soft_box(o, b, blur) * look[i].y);
			float line = soft_box(o + vec2(0.0, h.y * 0.22), vec2(h.x * 0.50, h.y * 0.10), blur * 0.62) + 0.7 * soft_box(o - vec2(0.0, h.y * 0.30), vec2(h.x * 0.34, h.y * 0.05), blur * 0.55);
			words = max(words, line * look[i].y);
		}
	}
	// what waits out there: a dark body with a paler smear on it, half lost in the dust before it
	float before = 0.55 + 0.45 * (1.0 - veil);
	col = mix(col, vec3(0.085, 0.080, 0.080), shape * 0.75 * before);
	col += vec3(0.30, 0.27, 0.23) * words * 0.70 * before;
	col = mix(col, clear_ink, open * 0.97);
	// the page darkens to its rim
	vec2 rim = UV * (1.0 - UV);
	col *= 0.72 + 0.28 * smoothstep(0.0, 0.055, rim.x * rim.y * 1.6);
	COLOR = vec4(col, 1.0);
}
