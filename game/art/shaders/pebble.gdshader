// The map's own rocks (TerrainLayer.AddBoulders), knee high to house high: their own colours and the broken rock's skin, and none where wheels or boots have worn the ground: those are
// pushed aside (WearLayer's tiles, as ground.gdshader reads them). A stone that has to go shrinks to nothing.
shader_type spatial;
#include "res://art/shaders/stones.gdshaderinc"
#include "res://art/shaders/rock_skin.gdshaderinc"
#include "res://art/shaders/seat.gdshaderinc"

varying vec3 off_w;        // metres from its middle
varying vec3 face_w;
varying flat vec3 beds_w;
varying flat vec3 is;      // its radius, a number of its own, metres a pixel
varying flat vec3 ground;  // the ground's slope under it, and how high its middle lies above that (INSTANCE_CUSTOM)
varying vec3 rim;          // how far off the three edges of its face are, in its radii (Stones.Make)

void vertex() {
    vec3 at = MODEL_MATRIX[3].xyz;
    float left = 1.0 - smoothstep(0.16, 0.3, worn_at(at.xz));
    VERTEX *= left;
    float away = max(0.1, length((VIEW_MATRIX * vec4(at, 1.0)).xyz));
    off_w = mat3(MODEL_MATRIX) * VERTEX;
    face_w = MODEL_NORMAL_MATRIX * NORMAL;
    beds_w = normalize(MODEL_NORMAL_MATRIX * vec3(0.0, 1.0, 0.0));
    rim = vec3(UV, UV2.x); ground = vec3(INSTANCE_CUSTOM.xy, INSTANCE_CUSTOM.z * left);
    is = vec3(0.5 * length(MODEL_MATRIX[0].xyz), fract(dot(at.xz, vec2(0.371, 0.717))), away / (abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y * 0.5));
}

void fragment() {
    vec3 c = mix(pow((COLOR.rgb + 0.055) / 1.055, vec3(2.4)), COLOR.rgb / 12.92, lessThan(COLOR.rgb, vec3(0.04045))), n = normalize(face_w);
    if (is.x > rock_big_m) boulder_skin(c, n, off_w, beds_w, is.x, is.z, is.y, rim);
    else rock_skin(c, n, off_w, beds_w, is.x, is.z, is.y);
    float over = (off_w.y + ground.z - dot(ground.xy, off_w.xz)) / is.x;
    if (over < 0.7 && is.z < 0.04 * is.x) over = max(0.0, over + 0.22 * (skin_noise(vec3(off_w.xz * 3.5 / is.x, is.y * 50.0)).x - 0.5));   // the soil stands no straight line against it
    float sky; EMISSION = seat(c, n, over, is.x, sky);
    AO = sky;
    ALBEDO = c;
    NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
    ROUGHNESS = 1.0;
}
