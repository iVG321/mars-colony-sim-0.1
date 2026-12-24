// Dust, vapour and sparks (free pass 12-22, FxLayer): every puff a quad turned to the camera. COLOR: its colour and how thick it is now.
// custom.r: 0 a puff lit by the day, 1 a spark that shines, -1 a puff in a lit room; g its own number (its shape); b its turn (radians).
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;

global uniform float night;
varying float spark;
varying float indoors;
varying float seed;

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
    spark = max(0.0, INSTANCE_CUSTOM.r);
    indoors = max(0.0, -INSTANCE_CUSTOM.r);
    seed = INSTANCE_CUSTOM.g * 91.0;
    float size = length(MODEL_MATRIX[0].xyz), a = INSTANCE_CUSTOM.b;
    vec2 q = mat2(vec2(cos(a), sin(a)), vec2(-sin(a), cos(a))) * VERTEX.xy * size;
    vec3 at = MODEL_MATRIX[3].xyz + INV_VIEW_MATRIX[0].xyz * q.x + INV_VIEW_MATRIX[1].xyz * q.y;
    POSITION = PROJECTION_MATRIX * (VIEW_MATRIX * vec4(at, 1.0));
}

void fragment() {
    vec2 p = UV * 2.0 - 1.0;
    float r = length(p);
    float cloud = noise(p * 1.7 + seed) * 0.65 + noise(p * 4.1 + seed) * 0.35;
    float puff = smoothstep(1.0, 0.1, r + 0.55 * (cloud - 0.5));
    float dot_ = smoothstep(1.0, 0.0, r);
    ALBEDO = COLOR.rgb * mix(mix(0.8 + 0.3 * cloud, 0.09, night * 0.93 * (1.0 - indoors)), 5.0, spark);
    ALPHA = COLOR.a * mix(puff * puff, dot_ * dot_, spark);
}
