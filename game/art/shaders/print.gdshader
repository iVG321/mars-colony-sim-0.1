// A boot print: the sole pressed into the dust (free pass 12-22). COLOR.a: how fresh (1 just made, 0 gone). uv.y runs from heel to toe.
shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled, shadows_disabled, specular_disabled;

void fragment() {
    vec2 p = vec2(UV.x - 0.5, 1.0 - UV.y);
    // the sole: a heel and a ball, joined by the waist
    float half_w = p.y < 0.36 ? 0.30 * sqrt(max(0.0, 1.0 - pow((p.y - 0.18) / 0.19, 2.0))) : 0.40 * sqrt(max(0.0, 1.0 - pow((p.y - 0.68) / 0.33, 2.0)));
    half_w = max(half_w, 0.24 * step(0.18, p.y) * step(p.y, 0.68));
    float in_ = smoothstep(0.03, -0.03, abs(p.x) - half_w);
    float tread = 0.72 + 0.28 * step(0.5, fract(p.y * 9.0));        // the sole's bars
    float lip = smoothstep(0.10, 0.0, abs(abs(p.x) - half_w - 0.03)) * (1.0 - in_) * step(0.02, p.y) * step(p.y, 0.98);   // the dust it pushed up
    ALBEDO = mix(vec3(0.045, 0.024, 0.016), vec3(0.62, 0.40, 0.27), lip);
    ROUGHNESS = 1.0;
    ALPHA = (in_ * tread * 0.8 + lip * 0.10) * COLOR.a;
}
