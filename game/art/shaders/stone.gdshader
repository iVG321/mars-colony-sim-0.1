// A loose stone (LooseStones): a flat broken flake of bedrock with the rock's own skin, in the big rocks' light, its foot lost in the sand along a ragged line. COLOR.a of the
// stone: its reach in km; INSTANCE_CUSTOM: the ground's slope under it, how high its middle lies above the ground, its own number.
shader_type spatial;
#include "res://art/shaders/stones.gdshaderinc"
#include "res://art/shaders/rock_skin.gdshaderinc"

#ifdef LAMPLIT
#include "res://art/shaders/lamplight.gdshaderinc"
varying flat vec2 at_w;   // those on and round a platform (LockLayer)
#endif

uniform vec2 sand = vec2(0.03, 0.16);   // how high the sand stands against it, from and to, in its radii

varying vec3 off_w;        // metres from its middle
varying vec3 face_w;
varying flat vec3 beds_w;
varying flat vec2 slope;
varying flat vec4 is;      // its radius, how high its middle lies, its number, metres a pixel

void vertex() {
    vec3 at = MODEL_MATRIX[3].xyz;
    float away = max(0.1, length((VIEW_MATRIX * vec4(at, 1.0)).xyz)), r = length(MODEL_MATRIX[0].xyz), px_a_m = abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y * 0.5 / away;
    float left = left_of(at.xz, r, INSTANCE_CUSTOM.w, COLOR.a * 1000.0, away, px_a_m);
    VERTEX *= left;
    off_w = mat3(MODEL_MATRIX) * VERTEX;
    face_w = MODEL_NORMAL_MATRIX * NORMAL;
    beds_w = normalize(MODEL_NORMAL_MATRIX * vec3(0.0, 1.0, 0.0));
    slope = INSTANCE_CUSTOM.xy;
#ifdef LAMPLIT
    at_w = at.xz;
#endif
    is = vec4(r, INSTANCE_CUSTOM.z * left, INSTANCE_CUSTOM.w, 1.0 / px_a_m);
}

void fragment() {
    vec3 c = mix(pow((COLOR.rgb + 0.055) / 1.055, vec3(2.4)), COLOR.rgb / 12.92, lessThan(COLOR.rgb, vec3(0.04045))), n = normalize(face_w);
    float r = is.x, up = off_w.y + is.y - dot(slope, off_w.xz);
    float lie = is.w < 0.15 * r ? skin_noise(vec3(off_w.xz * 4.0 / r, is.z * 50.0)).x : 0.5, line = r * mix(sand.x, sand.y, lie);
    if (up < line) discard;
    float side = 1.0 - smoothstep(0.25, 0.75, n.y), over = (up - line) / r;
    rock_skin(c, n, off_w, beds_w, r, is.w, is.z);
    // sand on the lowest of it, and little light under its steep sides
    c = mix(c, rock_dust, 0.75 * (1.0 - smoothstep(0.0, 0.10, over)) * (1.0 - 0.6 * side));
    c *= 1.0 - 0.40 * side * (1.0 - smoothstep(0.0, 0.22, over));
    ALBEDO = c;
#ifdef LAMPLIT
    EMISSION = lamplight(c, at_w);
#endif
    NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
    ROUGHNESS = 1.0;
    SPECULAR = 0.2;
}
