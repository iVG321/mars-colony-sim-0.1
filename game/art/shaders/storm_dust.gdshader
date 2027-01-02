// Dust a storm tears off an edge (StormDust.cs): a veil as wide as the edge, x along it, z down the wind, y the edge's height. What is drawn in it moves with the
// storm's own way blown, as the snakes on the ground do (ground.gdshader), and the same gusts run through both. custom.r: how squarely the wind leaves over this edge, g its length, b the veil's (m).
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

global uniform vec2 dust_blown;
global uniform vec4 veil;             // the haze now: its colour (linear), so the dust is as bright as the air it blows in
uniform vec2 storm_wind = vec2(9.0, 4.0);
uniform float storm = 0.0;
uniform float far = 0.0;              // 1: too far off to show
uniform float thick = 0.60;           // how much of what is behind it the thickest of it hides

varying vec3 wpos;
varying vec2 on;                      // x across it -1 to 1, y down the wind 0 to 1
varying flat vec3 own;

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
    own = INSTANCE_CUSTOM.rgb;
    on = vec2(VERTEX.x * 2.0, VERTEX.z + 0.5);
    // it leaves level with the edge and sinks behind it
    wpos = (MODEL_MATRIX * vec4(VERTEX.x, 1.02 - 0.62 * on.y * on.y, on.y, 1.0)).xyz;
    POSITION = PROJECTION_MATRIX * (VIEW_MATRIX * vec4(wpos, 1.0));
}

void fragment() {
    vec2 wd = normalize(storm_wind);
    mat2 to_wind = mat2(vec2(wd.x, -wd.y), vec2(wd.y, wd.x));
    vec2 p = wpos.xz;
    float blow = smoothstep(0.30, 0.72, noise(to_wind * (p - dust_blown * 1.3) * vec2(0.0065, 0.0040) + 27.0));
    vec2 q = to_wind * (p - dust_blown * 1.25);
    q.y += 0.9 * (noise(vec2(dot(p, wd) * 0.30, dot(p, vec2(-wd.y, wd.x)) * 0.20) + 7.0) - 0.5) * on.y;
    float body = noise(q * vec2(0.16, 0.55) + 11.0), torn = noise(q * vec2(0.42, 1.9) + 35.0);
    float dust = smoothstep(0.34, 0.86, 0.62 * body + 0.38 * torn);
    // it thins down the wind, and is soft at both ends of the edge
    float ends = smoothstep(0.0, 1.0, (1.0 - abs(on.x)) * own.g * 0.5 / 1.1);
    float runs = smoothstep(0.0, 0.10, on.y) * (1.0 - smoothstep(0.25, 1.0, on.y));
    ALBEDO = veil.rgb * vec3(1.55, 1.75, 2.05);
    ALPHA = clamp(dust * ends * runs * mix(0.45, 1.25, blow) * own.r * thick * storm * (1.0 - far), 0.0, 1.0);
}
