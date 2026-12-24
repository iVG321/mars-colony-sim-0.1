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
uniform float sharp_mpx = 0.02;        // metres a pixel: past this it hands over to the ground's own worn tone
uniform float gone_mpx = 0.10;

uniform float wear_dust = 0.0;         // the wind's dust now (WornSnap.Dust): it hides a print by COLOR.r, 1 not at all

varying vec3 wpos;
varying vec3 flat_n;
varying vec4 mark;     // rgb how it looks with no sun on it, a how much of the print is here

// how far inside the sole's edge, in widths: a heel and a ball, joined by the waist
float inside(vec2 p) {
    float w = p.y < 0.36 ? 0.30 * sqrt(max(0.0, 1.0 - pow((p.y - 0.18) / 0.19, 2.0))) : 0.40 * sqrt(max(0.0, 1.0 - pow((p.y - 0.68) / 0.33, 2.0)));
    return max(w, 0.24 * step(0.18, p.y) * step(p.y, 0.68)) - abs(p.x);
}
// the ground's height in a print, 1 the depth of the sole: its floor with the bars of the tread, and the low rim it pushed up
float height(vec2 p) {
    float d = inside(p), in_ = smoothstep(-0.05, 0.05, d);
    float bars = 0.35 * smoothstep(0.25, 0.75, abs(fract(p.y * 8.0) * 2.0 - 1.0));
    return -in_ * (1.0 - bars) + 0.25 * smoothstep(-0.14, -0.04, d) * (1.0 - in_);
}

void vertex() { wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }

void fragment() {
    vec2 p = vec2(UV.x - 0.5, 1.0 - UV.y);
    float seen = 1.0 - smoothstep(sharp_mpx, gone_mpx, length(fwidth(wpos.xz)));
    float d = inside(p), here = smoothstep(-0.14, -0.04, d) * step(0.02, p.y) * step(p.y, 0.99) * COLOR.a * (1.0 - wear_dust * (1.0 - COLOR.r)) * seen;
    if (here < 0.04) discard;
    const float e = 0.012;
    vec2 slope = vec2(height(p + vec2(e, 0.0)) - height(p - vec2(e, 0.0)), height(p + vec2(0.0, e)) - height(p - vec2(0.0, e))) / (2.0 * e * size_m) * deep_m;
    vec3 n = normalize(NORMAL), across = normalize(TANGENT), along = normalize(cross(n, across));
    // the toe is the plane's -z: seen from above, the way across turned a quarter to the left
    flat_n = n;
    NORMAL = normalize(n - across * slope.x - along * slope.y);
    mark = vec4(vec3(1.0 + 0.24 * min(0.25, height(p))), here);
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
