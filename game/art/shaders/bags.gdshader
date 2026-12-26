// Regolith bags (Models.Bags.cs): woven sacks, faded and dusty, each with its own place in the pile.
// CUSTOM0: the sack's middle and its turn in the laying (0 first, 1 last). COLOR: its cloth; alpha: how much light gets there between its neighbours. UV: x along it (-0.5 to 0.5, its sewn ends), y metres across.
shader_type spatial;

uniform float site = 0.0;            // 1: the crew are at it: INSTANCE_CUSTOM.b is how far
uniform float bank_first = 0.5;      // the bank of soil is up at this share of the work, the sacks come after
#ifdef FADE
// A roof on its way off or on (View/Roofs.cs): a share of its pixels is left out, in an even pattern; below 0 it is what lies under one, and just those pixels of it are there.
instance uniform vec2 gone = vec2(0.0);   // how much of it, and how much of its shadow
bool faded(vec2 px, float share) { float at = fract(52.9829189 * fract(dot(floor(px), vec2(0.06711056, 0.00583715)))); return share < 0.0 ? at >= -share : at < share; }
#endif

varying vec3 cloth;
varying vec3 spot;
varying flat float own;
varying float lit;

vec3 to_linear(vec3 c) { return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c)); }
float hash(vec2 p) { vec3 p3 = fract(vec3(p.xyx) * 0.1031); p3 += dot(p3, p3.yzx + 33.33); return fract((p3.x + p3.y) * p3.z); }
float noise(vec2 p) {
    vec2 i = floor(p), f = fract(p), u = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), u.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), u.x), u.y);
}

void vertex() {
    float up_ = site > 0.5 ? clamp((INSTANCE_CUSTOM.b - mix(bank_first, 0.98, CUSTOM0.w)) * 60.0, 0.0, 1.0) : 1.0;
    VERTEX = mix(CUSTOM0.xyz, VERTEX, up_);   // it fills out where it lies: let down from above it would come through a solar panel
    cloth = to_linear(COLOR.rgb);
    lit = COLOR.a;
    spot = VERTEX;
    own = hash(CUSTOM0.xz * 7.0 + CUSTOM0.y * 3.0);
}

// the cloth's own shape: gathers that run in from the sewn ends, creases fanning out of the corners, dents where it settled
float folds(vec2 q, float from_end) {
    vec2 c = vec2(from_end, 0.29 - abs(q.y));
    float gathers = noise(vec2(q.y * 30.0 + own * 50.0, q.x * 4.0)) - 0.5;
    float fan = noise(vec2(atan(c.y + 0.03, c.x + 0.03) * 5.0 + own * 30.0 + step(0.0, q.x) * 9.0 + step(0.0, q.y) * 5.0, 2.0 + 2.0 * length(c))) - 0.5;
    return exp(-from_end * 13.0) * gathers * 0.020 + exp(-dot(c, c) * 26.0) * fan * 0.022 + (noise(q * vec2(5.0, 7.0) + own * 90.0) - 0.5) * 0.030 + (noise(q * vec2(12.0, 17.0) + own * 40.0) - 0.5) * 0.010;
}

void fragment() {
#ifdef FADE
    if (faded(FRAGCOORD.xy, IN_SHADOW_PASS ? gone.y : gone.x)) discard;
#endif
    vec2 q = vec2(UV.x * 0.75, UV.y);   // metres, about
    float px = max(length(fwidth(q)), 1e-4), from_end = (0.5 - abs(UV.x)) * 0.75;
    vec2 w = q / 0.011;
    float fine = 1.0 - smoothstep(0.003, 0.009, px);
    vec3 c = cloth * (1.0 + 0.09 * sin(w.x * 6.2832) * sin(w.y * 6.2832) * fine);
    c *= 0.84 + 0.24 * noise(q * vec2(4.0, 6.0) + own * 60.0) + 0.10 * noise(q * 45.0);
    // the seam a finger from each end, stitch by stitch
    float seam = 1.0 - smoothstep(0.004, 0.009 + px, abs(from_end - 0.045)), near = 1.0 - smoothstep(0.008, 0.025, px);
    c *= 1.0 - 0.42 * seam * near * (0.6 + 0.4 * step(0.4, fract(q.y / 0.03)));
    vec3 n = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
    float dust = clamp(0.05 + 0.13 * max(n.y, 0.0), 0.0, 1.0) * (0.3 + 1.3 * noise(spot.xz * 2.1 + spot.y * 1.7)) + 0.35 * (1.0 - lit);
    c = mix(c, vec3(0.33, 0.145, 0.066), clamp(dust, 0.0, 0.7));
    float relief = 1.0 - smoothstep(0.012, 0.036, px);
    if (relief > 0.0) {
        float h = folds(q, from_end) * relief;
        vec3 dx = dFdx(VERTEX), dy = dFdy(VERTEX), r1 = cross(dy, NORMAL), r2 = cross(NORMAL, dx);
        float det = dot(dx, r1);
        NORMAL = normalize(abs(det) * NORMAL - sign(det) * (dFdx(h) * r1 + dFdy(h) * r2));
    }
    ALBEDO = c * mix(0.45, 1.0, smoothstep(0.15, 0.95, lit));
    ROUGHNESS = 0.97;
    SPECULAR = 0.1;
    AO = mix(0.35, 1.0, lit);
    AO_LIGHT_AFFECT = 0.45;
}
