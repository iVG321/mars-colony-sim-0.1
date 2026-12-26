shader_type spatial;
// The warning signs of the power yard (SignBoards.cs): one board mesh, its face cut from an atlas by the instance's number. The paint is
// chipped along the edges down to the metal, rubbed here and there, and red dust sits on the lower part; every board its own way.

uniform sampler2D faces : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform float cells = 1.0;
uniform bool painted = false; // the atlas is drawn a frame or two after the colony: bare yellow until then
uniform vec3 plain : source_color = vec3(0.95, 0.72, 0.08);
uniform vec3 metal : source_color = vec3(0.46, 0.45, 0.43);
uniform vec3 dust : source_color = vec3(0.60, 0.30, 0.17);

varying flat vec2 which; // the atlas cell, and this board's own number

float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y);
}

void vertex() {
    VERTEX *= 1.0;   // as parts.gdshader: no holes from high up
	which = INSTANCE_CUSTOM.xy;
}

void fragment() {
	vec3 colour = metal;
	float rough = 0.55;
	if (COLOR.r > 0.5) { // the face; the back and the edges are bare
		vec3 art = painted ? texture(faces, vec2((UV.x + which.x) / cells, UV.y)).rgb : plain;
		vec2 at = UV * vec2(18.0, 23.0) + which.y * 7.3;
		float grain = noise(at) * 0.6 + noise(at * 3.1) * 0.4;
		vec2 in_from = min(UV, 1.0 - UV);
		float edge = 1.0 - smoothstep(0.0, 0.055, min(in_from.x, in_from.y));
		float chip = smoothstep(0.80, 0.86, grain + 0.30 * edge);
		float rub = 0.16 * smoothstep(0.45, 0.8, noise(UV * vec2(3.0, 26.0) + which.y * 3.7));
		colour = mix(mix(art, vec3(0.62, 0.50, 0.33), rub), metal * 0.8, chip);
		float low = smoothstep(0.35, 1.05, UV.y + 0.30 * (grain - 0.5));
		colour = mix(colour, dust, 0.55 * low + 0.06);
		rough = 0.85;
	}
	ALBEDO = colour;
	ROUGHNESS = rough;
}
