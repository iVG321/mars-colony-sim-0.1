// A boot print: the sole pressed into the dust (free pass 12-22). COLOR.a: how fresh (1 just made, 0 gone). uv.y runs from heel to toe.
// Lit as a wheel's tread is (tyre.gdshader): the sole has a depth, light() works out what its slopes get of the sun against what the flat ground
// gets, and it only turns the ground under it brighter or darker. Each spot takes one print (the stencil, its own number), so a busy yard does
// not turn black.
shader_type spatial;
render_mode blend_mul, depth_draw_never, cull_disabled, ambient_light_disabled, fog_disabled;
stencil_mode read, write, compare_not_equal, 8;

uniform vec3 sky_fill = vec3(0.4);     // the light from the sky, linear (WorldLayer.Fill)
uniform vec2 size_m = vec2(0.23, 0.42);
uniform float deep_m = 0.016;
uniform float darkest = 0.4;
uniform float brightest = 1.4;
uniform float sharp_mpx = 0.05;        // metres a pixel: past this it gets fainter with every notch of the wheel, and is gone at the second
uniform float gone_mpx = 0.40;
uniform float least_px = 3.0;          // a sole is never drawn narrower than this, only fainter: thinner than that it would flicker

uniform float wear_dust = 0.0;         // the wind's dust now (WornSnap.Dust): it hides a print by COLOR.r, 1 not at all

uniform int newest = 0;                // the ring of real steps (PrintLayer): the last one made, how many it holds, and from which to which they soften
uniform int ring = 6000;
uniform float crisp_n = 60.0;
uniform float worn_n = 1500.0;

uniform float packed_strength = 0.15;  // on ground trodden or driven hard a sole hardly bites (WearLayer's coarse tiles say how worn it is)
uniform sampler2D wear_where : filter_nearest, repeat_disable, hint_default_transparent;
uniform sampler2DArray wear_far : filter_linear_mipmap, repeat_disable;
uniform vec2 wear_origin = vec2(0.0);
uniform float wear_tile_m = 16.0;
uniform float wear_pixels = 128.0;

varying float bites;
varying float crisp;                   // 1 just made: sharp and empty; 0 slumped and nearly full of dust
varying vec3 odd;                      // this one's own: how deep, how it leans fore and aft and sideways
varying vec3 wpos;
varying vec3 flat_n;
varying float spread;  // how many times wider than it is it is drawn, far off
varying vec4 mark;     // rgb how it looks with no sun on it, a how much of the print is here

float hash(vec2 p) {
    vec3 p3 = fract(vec3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return fract((p3.x + p3.y) * p3.z);
}
float noise(vec2 p) {
    vec2 i = floor(p), f = fract(p);
    vec2 u = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), u.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), u.x), u.y);
}

// how far inside the sole's edge, in widths: a heel and a ball, joined by the waist
float inside(vec2 p) {
    float w = p.y < 0.36 ? 0.30 * sqrt(max(0.0, 1.0 - pow((p.y - 0.18) / 0.19, 2.0))) : 0.40 * sqrt(max(0.0, 1.0 - pow((p.y - 0.68) / 0.33, 2.0)));
    return max(w, 0.24 * step(0.18, p.y) * step(p.y, 0.68)) - abs(p.x);
}
// the ground's height in a print, 1 the depth of the sole: its floor with the bars of the tread, and the low rim it pushed up
float height(vec2 p, vec2 at, float fine) {
    float soft = -smoothstep(-0.18, 0.12, inside(p)) * (1.0 - 0.35 * (1.0 - crisp));   // from further off: one soft dent
    if (fine <= 0.0) return soft;
    // the edge crumbles, the older the more; the bars are thin and uneven, some half gone
    float d = inside(p) + (0.05 + 0.05 * (1.0 - crisp)) * (noise(at * 34.0) + 0.6 * noise(at * 83.0) - 0.8), e = mix(0.13, 0.05, crisp), in_ = smoothstep(-e, e, d);
    float bars = 0.42 * smoothstep(0.35, 0.80, abs(fract(p.y * 8.0 + 0.35 * (noise(at * 21.0) - 0.5)) * 2.0 - 1.0)) * smoothstep(0.12, 0.62, noise(at * 15.0 + 9.0)) * crisp;
    float floor_ = (1.0 - bars) * (odd.x + odd.y * (p.y - 0.5) + odd.z * p.x) + 0.16 * (noise(at * 60.0) - 0.5);
    float fill = (1.0 - crisp) * clamp(0.15 + 1.1 * noise(at * 11.0 + 31.0), 0.0, 1.0);   // dust lies in it in drifts
    float sharp = -in_ * floor_ * (1.0 - 0.75 * fill) + 0.22 * crisp * smoothstep(-0.14, -0.04, d) * (1.0 - in_) * noise(at * 28.0 + 3.0) * 1.6;
    return mix(soft, sharp, fine);
}

void vertex() {
    wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    int age = newest - INSTANCE_ID; if (age < 0) age += ring;
    crisp = COLOR.b > 0.5 ? 1.0 - 0.9 * smoothstep(crisp_n, worn_n, float(age)) : COLOR.g;
    vec2 own = MODEL_MATRIX[3].xz;
    bites = 1.0;
    vec2 t = (own - wear_origin) / wear_tile_m; ivec2 cell = ivec2(floor(t));
    if (t.x > 0.0 && t.y > 0.0 && all(lessThan(cell, textureSize(wear_where, 0)))) {
        vec2 code = floor(texelFetch(wear_where, cell, 0).rg * 255.0 + 0.5);
        float layer = code.r + mod(code.g, 16.0) * 256.0 - 1.0, px = wear_pixels * 0.25;
        if (layer >= 0.0) bites = mix(1.0, packed_strength, smoothstep(0.40, 0.52, textureLod(wear_far, vec3((fract(t) * px + 4.0) / (px + 8.0), layer), 0.0).r));
    }
    float px = length((VIEW_MATRIX * vec4(own.x, wpos.y, own.y, 1.0)).xyz) * 2.0 / abs(PROJECTION_MATRIX[1][1] * VIEWPORT_SIZE.y);
    spread = max(1.0, least_px * px / size_m.x);
    VERTEX.xz *= spread;
    wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    odd = vec3(0.70 + 0.45 * hash(own * 7.0), 0.9 * (hash(own * 7.0 + 3.0) - 0.5), 0.8 * (hash(own * 7.0 + 8.0) - 0.5));
}

void fragment() {
    vec2 p = vec2(UV.x - 0.5, 1.0 - UV.y);
    float mpx = length(fwidth(wpos.xz)), far = clamp(log(mpx / sharp_mpx) / log(gone_mpx / sharp_mpx), 0.0, 1.0);
    float seen = (1.0 - far) / (spread * spread);   // the same step fainter with every notch
    // too small to draw, the bars and crumbs would only sparkle: they smooth out into one soft dent
    float fine = 1.0 - smoothstep(0.045, 0.10, mpx), soft = clamp(1.2 * mpx / (size_m.x * spread), 0.05, 0.30);
    vec2 at = wpos.xz;
    float d = inside(p), here = smoothstep(-0.125 - 1.5 * soft, -0.125 + 1.5 * soft, d) * step(0.02, p.y) * step(p.y, 0.99) * COLOR.a * bites * (1.0 - wear_dust * (1.0 - COLOR.r)) * seen;
    if (here < 0.04) discard;
    float e = mix(0.06, 0.012, fine);
    vec3 rx = (INV_VIEW_MATRIX * vec4(normalize(TANGENT), 0.0)).xyz, ry = (INV_VIEW_MATRIX * vec4(cross(normalize(NORMAL), normalize(TANGENT)), 0.0)).xyz;
    vec2 ex = rx.xz * e * size_m.x, ey = ry.xz * e * size_m.y;   // the same step over the ground
    vec2 slope = vec2(height(p + vec2(e, 0.0), at + ex, fine) - height(p - vec2(e, 0.0), at - ex, fine), height(p + vec2(0.0, e), at + ey, fine) - height(p - vec2(0.0, e), at - ey, fine)) / (2.0 * e * size_m) * deep_m;
    vec3 n = normalize(NORMAL), across = normalize(TANGENT), along = normalize(cross(n, across));
    // the toe is the plane's -z: seen from above, the way across turned a quarter to the left
    flat_n = n;
    NORMAL = normalize(n - across * slope.x - along * slope.y);
    mark = vec4(vec3(1.0 + mix(0.22, 0.14 + 0.12 * crisp, fine) * min(0.25, height(p, at, fine))), here);
    ALBEDO = vec3(1.0);
    ROUGHNESS = 1.0;
    SPECULAR = 0.0;
    EMISSION = mix(vec3(1.0), mark.rgb, here);
}

void light() {
    if (LIGHT_IS_DIRECTIONAL) {
        vec3 sun = LIGHT_COLOR * ATTENUATION / PI;
        vec3 plain = sky_fill + sun * max(dot(flat_n, LIGHT), 0.0);
        vec3 here = sky_fill + sun * max(dot(NORMAL, LIGHT), 0.0);
        vec3 lit = clamp(here / max(plain, vec3(1e-4)), vec3(darkest), vec3(brightest)) * mark.rgb;
        DIFFUSE_LIGHT += (lit - mark.rgb) * mark.a;
    }
}
