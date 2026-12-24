// The loose stones lying on the plain (TerrainLayer's pebbles and grit): their own colours, and none where wheels or boots have worn the ground: those are pushed aside
// (WearLayer's tiles, as ground.gdshader reads them). A stone that has to go shrinks to nothing.
shader_type spatial;

uniform sampler2D wear_where : filter_nearest, repeat_disable, hint_default_transparent;
uniform sampler2DArray wear_far : filter_linear_mipmap, repeat_disable;
uniform vec2 wear_origin = vec2(0.0);
uniform float wear_tile_m = 16.0;
uniform float wear_pixels = 128.0;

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
}

void fragment() {
    vec3 c = COLOR.rgb;
    ALBEDO = mix(pow((c + 0.055) / 1.055, vec3(2.4)), c / 12.92, lessThan(c, vec3(0.04045)));
    ROUGHNESS = 1.0;
}
