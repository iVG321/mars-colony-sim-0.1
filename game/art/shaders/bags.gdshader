// Regolith bags on a building (Models.Bags.cs): woven sacks, dusty, each with its own place in the stack.
// CUSTOM0: the sack's middle and its turn (0 first, 1 last). COLOR: its cloth; alpha 1 it goes with the roof, 0 its wall sinks as it comes to face the camera (as parts.gdshader, ROOM). UV: metres on its face. UV2: the side of the room it is on.
shader_type spatial;
render_mode cull_disabled;   // past a wall that is cut one sees them from behind

uniform float cut = 0.0;             // 1: roofs off
uniform float site = 0.0;            // 1: the crew are at it: INSTANCE_CUSTOM.b is how far
uniform float sill = 0.26;
uniform vec2 turns = vec2(0.05, 0.30);
varying vec3 cloth;
varying vec3 spot;
varying float own;

vec3 to_linear(vec3 c) { return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c)); }
float hash(vec2 p) { vec3 p3 = fract(vec3(p.xyx) * 0.1031); p3 += dot(p3, p3.yzx + 33.33); return fract((p3.x + p3.y) * p3.z); }
float noise(vec2 p) {
    vec2 i = floor(p), f = fract(p), u = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), u.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), u.x), u.y);
}

void vertex() {
    vec3 middle = CUSTOM0.xyz;
    float there = 1.0;
    if (cut > 0.5) {
        if (COLOR.a > 0.5) there = 0.0;
        else {
            vec3 look = normalize(transpose(mat3(MODEL_MATRIX)) * INV_VIEW_MATRIX[2].xyz);
            float top = mix(9.0, sill, smoothstep(turns.x, turns.y, dot(UV2, look.xz)));
            there = 1.0 - smoothstep(top - 0.12, top, middle.y - 0.1);
            // a room or a passage docked on this side: none inside it (INSTANCE_CUSTOM.r: half its width in quarter metres, five bits a side: +x, +z, -x, -z)
            bool ends = abs(UV2.x) > abs(UV2.y);
            int side = ends ? (UV2.x > 0.0 ? 0 : 2) : (UV2.y > 0.0 ? 1 : 3);
            float wide = float((int(INSTANCE_CUSTOM.r + 0.5) >> (5 * side)) & 31) * 0.25;
            if (wide > 0.0 && abs(ends ? middle.z : middle.x) < wide + 0.1) there = 0.0;
        }
    }
    float up_ = site > 0.5 ? clamp((INSTANCE_CUSTOM.b - CUSTOM0.w) * 60.0, 0.0, 1.0) : 1.0;
    there *= step(0.001, up_);
    VERTEX = mix(middle, VERTEX, there) + vec3(0.0, 0.35 * (1.0 - up_), 0.0) * there;
    cloth = to_linear(COLOR.rgb);
    spot = VERTEX;
    own = hash(middle.xz * 7.0 + middle.y * 3.0);
}

void fragment() {
    float px = length(fwidth(UV));
    // the weave, only where a pixel is finer than it
    vec2 w = UV / 0.012;
    float fine = 1.0 - smoothstep(0.003, 0.010, px);
    float weave = sin(w.x * 6.2832) * sin(w.y * 6.2832);
    vec3 c = cloth * (1.0 + 0.10 * weave * fine);
    c *= 0.82 + 0.36 * noise(UV * 5.0 + own * 60.0);
    // the sewn mouth at one end, and dust: it lies on top and climbs from the ground
    float seam = 1.0 - smoothstep(0.004, 0.010 + px, abs(UV.x - 0.27 * (own > 0.5 ? 1.0 : -1.0)));
    c *= 1.0 - 0.35 * seam * (1.0 - smoothstep(0.01, 0.03, px));
    if (!FRONT_FACING) NORMAL = -NORMAL;
    vec3 n = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
    float dust = clamp(0.25 + 0.55 * max(n.y, 0.0) + 0.45 * smoothstep(0.9, 0.0, spot.y), 0.0, 0.85) * (0.55 + 0.6 * noise(spot.xz * 2.3 + spot.y * 1.7));
    c = mix(c, vec3(0.33, 0.135, 0.058), clamp(dust, 0.0, 0.8));
    ALBEDO = c;
    ROUGHNESS = 0.96;
    SPECULAR = 0.15;
    AO = 0.55 + 0.45 * smoothstep(0.118, 0.055, abs(UV.y));
    AO_LIGHT_AFFECT = 0.7;
}
