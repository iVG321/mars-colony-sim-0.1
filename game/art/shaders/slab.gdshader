// A broken slab of bedrock (LooseStones, Stones.Slab): the loose stones' rock skin, its layers level as the rock was laid down, dust in the hollows of its top.
shader_type spatial;
#include "res://art/shaders/stones.gdshaderinc"
#include "res://art/shaders/rock_skin.gdshaderinc"

varying vec3 off_w;        // metres from its middle
varying vec3 face_w;
varying flat vec3 is;      // its radius, its number, metres a pixel

void vertex() {
    vec3 at = MODEL_MATRIX[3].xyz;
    // from the player's own camera, in the sun's shadow map too: they cast real shadows
    float away = max(0.1, distance(at, MAIN_CAM_INV_VIEW_MATRIX[3].xyz)), r = length(MODEL_MATRIX[0].xyz);
    VERTEX *= left_of(at.xz, 0.5 * r, INSTANCE_CUSTOM.w, COLOR.a * 1000.0, away, 1000.0);
    off_w = mat3(MODEL_MATRIX) * VERTEX;
    face_w = MODEL_NORMAL_MATRIX * NORMAL;
    is = vec3(r, INSTANCE_CUSTOM.w, away / (abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y * 0.5));
}

void fragment() {
    vec3 c = pow(COLOR.rgb, vec3(2.2)), n = normalize(face_w), was = n;
    float wave = skin_noise(vec3(off_w.xz * 2.1, is.y * 40.0)).x, bed = skin_noise(vec3(off_w.xz * 0.9, off_w.y * 13.0 + is.y * 20.0)).x;
    c *= was.y > 0.6 ? 0.88 + 0.24 * wave : 0.66 + 0.5 * bed;
    rock_skin(c, n, off_w, vec3(0.0, 1.0, 0.0), is.x, is.z, is.y);
    if (was.y > 0.6) { float lies = smoothstep(0.50, 0.66, wave); c = mix(c, rock_dust, 0.7 * lies); n = normalize(mix(n, was, 0.7 * lies)); }
    ALBEDO = c;
    NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
    ROUGHNESS = 1.0;
    SPECULAR = 0.2;
}
