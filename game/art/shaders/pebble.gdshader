// The map's own rocks (TerrainLayer.AddBoulders), knee high to house high: their own colours and the broken rock's skin, and none where wheels or boots have worn the ground: those are
// pushed aside (WearLayer's tiles, as ground.gdshader reads them). A stone that has to go shrinks to nothing.
shader_type spatial;
#include "res://art/shaders/rock_skin.gdshaderinc"

uniform sampler2D wear_where : filter_nearest, repeat_disable, hint_default_transparent;
uniform sampler2DArray wear_far : filter_linear_mipmap, repeat_disable;
uniform vec2 wear_origin = vec2(0.0);
uniform float wear_tile_m = 16.0;
uniform float wear_pixels = 128.0;

varying vec3 off_w;        // metres from its middle
varying vec3 face_w;
varying flat vec3 beds_w;
varying flat vec3 is;      // its radius, a number of its own, metres a pixel

void vertex() {
    vec2 t = (MODEL_MATRIX[3].xz - wear_origin) / wear_tile_m;
    ivec2 cell = ivec2(floor(t));
    if (t.x > 0.0 && t.y > 0.0 && all(lessThan(cell, textureSize(wear_where, 0)))) {
        vec2 code = floor(texelFetch(wear_where, cell, 0).rg * 255.0 + 0.5);
        float layer = code.r + mod(code.g, 16.0) * 256.0 - 1.0;
        if (layer >= 0.0) {
            float px = wear_pixels * 0.25;
            VERTEX *= 1.0 - smoothstep(0.16, 0.3, textureLod(wear_far, vec3((fract(t) * px + 4.0) / (px + 8.0), layer), 0.0).r);
        }
    }
    vec3 at = MODEL_MATRIX[3].xyz;
    float away = max(0.1, length((VIEW_MATRIX * vec4(at, 1.0)).xyz));
    off_w = mat3(MODEL_MATRIX) * VERTEX;
    face_w = MODEL_NORMAL_MATRIX * NORMAL;
    beds_w = normalize(MODEL_NORMAL_MATRIX * vec3(0.0, 1.0, 0.0));
    is = vec3(0.5 * length(MODEL_MATRIX[0].xyz), fract(dot(at.xz, vec2(0.371, 0.717))), away / (abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y * 0.5));
}

void fragment() {
    vec3 c = mix(pow((COLOR.rgb + 0.055) / 1.055, vec3(2.4)), COLOR.rgb / 12.92, lessThan(COLOR.rgb, vec3(0.04045))), n = normalize(face_w);
    rock_skin(c, n, off_w, beds_w, is.x, is.z, is.y);
    ALBEDO = c;
    NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
    ROUGHNESS = 1.0;
}
