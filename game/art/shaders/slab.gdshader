// A broken slab of bedrock (LooseStones, Stones.Slab): as stone.gdshader, with the ground's own grit for a skin, dust lying on its top and beds showing on its sides.
shader_type spatial;
#include "res://art/shaders/stones.gdshaderinc"

uniform sampler2D tex_grain : filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec3 dust_rgb : source_color = vec3(0.56, 0.36, 0.22);
uniform float skin_m = 6.5;

varying vec3 at_w;
varying vec3 up_w;

float hash(vec2 p) { vec3 p3 = fract(vec3(p.xyx) * 0.1031); p3 += dot(p3, p3.yzx + 33.33); return fract((p3.x + p3.y) * p3.z); }
float noise(vec2 p) {
    vec2 i = floor(p), f = fract(p), u = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), u.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), u.x), u.y);
}

void vertex() {
    vec3 at = MODEL_MATRIX[3].xyz;
    // from the player's own camera, in the sun's shadow map too: they cast real shadows
    float away = max(0.1, distance(at, MAIN_CAM_INV_VIEW_MATRIX[3].xyz));
    VERTEX *= left_of(at.xz, 0.5 * length(MODEL_MATRIX[0].xyz), INSTANCE_CUSTOM.w, COLOR.a * 1000.0, away, 1000.0);
    at_w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    up_w = normalize(MODEL_NORMAL_MATRIX * NORMAL);
}

void fragment() {
    vec3 c = pow(COLOR.rgb, vec3(2.2)), n = normalize(up_w), dust = dust_rgb;
    if (n.y > 0.6) {
        vec4 t = texture(tex_grain, at_w.xz / skin_m);
        float lies = smoothstep(0.48, 0.72, 0.6 * noise(at_w.xz * 1.1) + 0.3 * noise(at_w.xz * 3.7) + 0.2 * noise(at_w.xz * 19.0));   // dust, in the hollows of its top
        c *= (1.0 + 1.3 * (t.b - 0.5)) * (0.85 + 0.3 * noise(at_w.xz * 2.3 + 7.0));
        c = mix(c, dust, 0.85 * lies);
        n = normalize(n - 3.4 * vec3(t.r - 0.5, 0.0, t.g - 0.5) * (1.0 - 0.75 * lies));
    } else {
        vec2 side = normalize(vec2(-n.z, n.x) + vec2(1e-4)), q = vec2(dot(at_w.xz, side), at_w.y);
        vec4 t = texture(tex_grain, q / skin_m);
        float bed = noise(q * vec2(0.9, 13.0)), flake = noise(q * vec2(5.0, 31.0));
        c *= (1.0 + 1.0 * (t.b - 0.5)) * (0.70 + 0.35 * bed + 0.25 * flake);
        n = normalize(n + vec3(side.x * 1.4 * (t.r - 0.5), 1.0 * (bed - 0.5) + 0.6 * (flake - 0.5), side.y * 1.4 * (t.r - 0.5)));
    }
    ALBEDO = c;
    NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
    ROUGHNESS = 1.0;
    SPECULAR = 0.2;
}
