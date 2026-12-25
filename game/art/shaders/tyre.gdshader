// The tread a wheel pressed into the dust on its last trips (TyreMarks): a strip along the way it drove. The texture holds its shape: r, g the
// slope across and along it, b the baked shade and the pale pressed dust, a where there is a print at all.
// As the other marks do it only turns the ground under it brighter or darker (blend_mul), so frost, dust and stones stay the ground's own. How
// much is worked out in light(): what this slope gets of the sun and the sky against what the flat ground gets, with the real shadow of whatever
// stands there. So its depth follows the sun, and in shadow only the baked shade is left.
// One print a spot (the stencil, its own number): the newest is drawn first and lies on top of the older ones.
shader_type spatial;
render_mode blend_mul, depth_draw_never, cull_disabled, ambient_light_disabled, fog_disabled;
stencil_mode read, write, compare_not_equal, 7;

uniform sampler2D tread : filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec3 sky_fill = vec3(0.4);     // the light from the sky, linear (WorldLayer.Fill)
uniform float slope_most = 1.5;        // the slope the texture's 1 stands for
uniform float shade_most = 2.0;
uniform float relief = 1.0;
uniform float darkest = 0.3;
uniform float brightest = 1.5;
uniform float broken_m = 0.5;
uniform float broken = 0.5;

// how old it is (UV2.x, the sol it was made): all there for hold_sols, gone by gone_sols; what a storm fell on since lies under its dust
uniform float now_sol = 0.0;
uniform float storm_sol = -1.0;
uniform float dust = 0.0;
uniform float hold_sols = 1.0;
uniform float gone_sols = 6.0;
uniform float sharp_mpx = 0.02;        // metres a pixel: past this it hands over to the ground's own worn tone
uniform float gone_mpx = 0.14;
// on a road packed from side to side a tread hardly bites: faint, and gone within packed_gone_sols (Ivo, 24 Dec: no lanes from the road on). Read from WearLayer's coarse
// tiles in the middle between the wheels, which stays rough until it is a road
uniform float packed_gone_sols = 1.0;
uniform float packed_strength = 0.3;
uniform sampler2D wear_where : filter_nearest, repeat_disable, hint_default_transparent;
uniform sampler2DArray wear_far : filter_linear_mipmap, repeat_disable;
uniform vec2 wear_origin = vec2(0.0);
uniform float wear_tile_m = 16.0;
uniform float wear_pixels = 128.0;

varying vec3 wpos;
varying float fresh;
varying float bites;    // how much of it the ground takes
varying vec3 flat_n;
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

void vertex() {
    wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    float packed = 0.0;
    vec2 t = (wpos.xz - normalize((MODEL_MATRIX * vec4(TANGENT, 0.0)).xz) * UV2.y - wear_origin) / wear_tile_m; ivec2 cell = ivec2(floor(t));
    if (t.x > 0.0 && t.y > 0.0 && all(lessThan(cell, textureSize(wear_where, 0)))) {
        vec2 code = floor(texelFetch(wear_where, cell, 0).rg * 255.0 + 0.5);
        float layer = code.r + mod(code.g, 16.0) * 256.0 - 1.0, px = wear_pixels * 0.25;
        if (layer >= 0.0) packed = smoothstep(0.35, 0.6, textureLod(wear_far, vec3((fract(t) * px + 4.0) / (px + 8.0), layer), 0.0).r);
    }
    fresh = 1.0 - smoothstep(mix(hold_sols, 0.0, packed), mix(gone_sols, packed_gone_sols, packed), now_sol - UV2.x);
    bites = mix(1.0, packed_strength, packed);
    if (UV2.x < storm_sol) fresh *= max(0.0, 1.0 - dust / 0.9);
}

void fragment() {
    float seen = 1.0 - smoothstep(sharp_mpx, gone_mpx, length(fwidth(wpos.xz)));
    if (fresh * seen < 0.02) discard;
    vec4 t = texture(tread, UV);
    // crumbled away here and there, more of it the weaker the print; each way in its own places
    vec2 q = wpos.xz / broken_m + COLOR.r * 97.0;
    float gone = 0.5 * noise(q) + 0.3 * noise(q * 2.7) + 0.2 * noise(q * 7.1);
    float held = COLOR.a * (0.25 + 0.75 * fresh) - broken * smoothstep(0.42, 0.68, gone);
    // the crumbly sides go first
    held -= 0.35 * (1.0 - smoothstep(0.2, 0.9, t.a)) * (0.4 + noise(q * 4.3 + 31.0));
    float here = t.a * smoothstep(0.0, 0.22, held);
    here *= seen * smoothstep(0.0, 0.35, fresh) * bites;
    if (here < 0.02) discard;
    vec3 n = normalize(NORMAL), across = normalize(TANGENT), along = normalize(BINORMAL);
    // no bar is like the next: some deep, some half gone, broken by clods
    float even = 0.45 + 0.85 * smoothstep(0.25, 0.75, 0.6 * noise(wpos.xz * 7.0 + COLOR.r * 31.0) + 0.4 * noise(wpos.xz * 19.0));
    vec2 slope = (t.rg * 2.0 - 1.0) * slope_most * relief * even;
    vec2 g = wpos.xz * 42.0; float clod = noise(g);
    slope += vec2(dot(vec2(noise(g + vec2(0.5, 0.0)) - clod, noise(g + vec2(0.0, 0.5)) - clod), (INV_VIEW_MATRIX * vec4(across, 0.0)).xz),
                  dot(vec2(noise(g + vec2(0.5, 0.0)) - clod, noise(g + vec2(0.0, 0.5)) - clod), (INV_VIEW_MATRIX * vec4(along, 0.0)).xz)) * 0.8 * relief;
    flat_n = n;
    NORMAL = normalize(n - across * slope.x - along * slope.y);
    float shade = mix(1.0, t.b * shade_most, 0.35 + 0.65 * min(1.0, even));
    mark = vec4(vec3(shade), here);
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
