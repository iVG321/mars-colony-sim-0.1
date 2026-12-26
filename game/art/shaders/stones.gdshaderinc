// What the loose stones and their shadows share (LooseStones, data/stones.json): how much of a stone is left. A stone goes as a whole: where wheels or boots have worn the
// ground (WearLayer's tiles, as ground.gdshader reads them), where people work about (BaseSheet, FootSnap), and before it is smaller than a pixel.
uniform sampler2D wear_where : filter_nearest, repeat_disable, hint_default_transparent;
uniform sampler2DArray wear_far : filter_linear_mipmap, repeat_disable;
uniform vec2 wear_origin = vec2(0.0);
uniform float wear_tile_m = 16.0;
uniform float wear_pixels = 128.0;
uniform sampler2D base_map : filter_linear, repeat_disable, hint_default_black;
uniform vec2 base_origin = vec2(0.0);
uniform vec2 base_size = vec2(0.0001);
uniform sampler2D wear_zone : filter_linear, repeat_disable, hint_default_black;
uniform vec2 zone_origin = vec2(0.0);
uniform vec2 zone_size = vec2(0.0001);
uniform vec2 swept = vec2(0.12, 0.32);
uniform vec2 yard = vec2(0.15, 1.1);
uniform float lens = 1.0;
uniform float near_share = 0.45;
uniform vec2 pixels = vec2(0.45, 0.9);

// how worn the ground is there, 0 to 1
float worn_at(vec2 at) {
    vec2 t = (at - wear_origin) / wear_tile_m;
    ivec2 cell = ivec2(floor(t));
    if (!(t.x > 0.0 && t.y > 0.0 && all(lessThan(cell, textureSize(wear_where, 0))))) return 0.0;
    vec2 code = floor(texelFetch(wear_where, cell, 0).rg * 255.0 + 0.5);
    float layer = code.r + mod(code.g, 16.0) * 256.0 - 1.0, px = wear_pixels * 0.25;
    return layer < 0.0 ? 0.0 : textureLod(wear_far, vec3((fract(t) * px + 4.0) / (px + 8.0), layer), 0.0).r;
}

// at: its place, r: its radius, rnd: its own number, reach: how far off its size is drawn; away: its distance from the camera, px_a_m: pixels a metre is wide there
float left_of(vec2 at, float r, float rnd, float reach, float away, float px_a_m) {
    // they thin out one by one towards the reach
    float gone_at = lens * reach * mix(near_share, 1.0, rnd);
    float left = (1.0 - smoothstep(0.88 * gone_at, gone_at, away)) * smoothstep(pixels.x, pixels.y, r * px_a_m);
    if (left <= 0.0) return 0.0;
    left *= step(worn_at(at), mix(swept.x, swept.y, rnd));
    vec2 b = (at - base_origin) / base_size, z = (at - zone_origin) / zone_size;
    float feet = 0.0;
    if (all(greaterThan(b, vec2(0.0))) && all(lessThan(b, vec2(1.0)))) feet = textureLod(base_map, b, 0.0).b * 1.15;
    if (all(greaterThan(z, vec2(0.0))) && all(lessThan(z, vec2(1.0)))) feet = max(feet, textureLod(wear_zone, z, 0.0).b * 3.0);
    return left * step(feet, mix(yard.x, yard.y, fract(rnd * 7.31)));
}
