// A wheel's mark on the ground (VehicleLayer): one quad a stretch, soft at its edges, the tyre's cleats across it. uv.x across, uv.y along.
// It darkens the ground under it, so it sits right in sun, shadow and lamp light. Each
// spot darkens once (the stencil), so a much used way does not turn black.
shader_type spatial;
render_mode unshaded, blend_mul, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
stencil_mode read, write, compare_not_equal, 7;

varying float along;

void vertex() {
    along = VERTEX.z * length(MODEL_MATRIX[2].xyz);   // metres
}

void fragment() {
    float x = abs(UV.x - 0.5) * 2.0;
    float edge = 1.0 - smoothstep(0.72, 1.0, x);
    float px = fwidth(along);
    float cleat = mix(0.5 + 0.5 * sin((along + 0.09 * x) * 38.0), 0.5, smoothstep(0.03, 0.12, px));
    float lip = smoothstep(0.62, 0.86, x) * edge;
    float deep = edge * (0.30 + 0.24 * cleat) * (1.0 - 0.7 * lip);
    if (deep < 0.06) discard;
    ALBEDO = mix(vec3(1.0), vec3(0.42, 0.36, 0.33), deep);
}
