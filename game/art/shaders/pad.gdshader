// The ground a building will stand on, trodden and graded by hand (BuildingLayer.Pad): it darkens and evens the plain a little, as a print
// or a wheel's track does, so it takes the light and the shadow of where it lies. Its edge frays.
shader_type spatial;
render_mode unshaded, blend_mul, depth_draw_never, cull_back, shadows_disabled, fog_disabled;

varying vec3 wpos;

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

void vertex() { wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }

void fragment() {
    vec2 d = UV2 - abs(UV);   // metres to the edge (MeshMerge.Faces)
    float in_ = UV2.y > 0.0 ? smoothstep(0.0, 0.35, min(d.x, d.y) - 0.35 * noise(wpos.xz * 2.2)) : 0.0;
    float rake = 0.5 + 0.5 * sin(wpos.x * 21.0 + 2.0 * noise(wpos.xz * 0.9));   // the lines a drag bar leaves
    float dark = in_ * (0.20 + 0.10 * noise(wpos.xz * 1.6) + 0.07 * rake * (1.0 - smoothstep(0.03, 0.12, length(fwidth(wpos)))));
    ALBEDO = vec3(1.0) - dark * vec3(1.0, 1.08, 1.12);
}
