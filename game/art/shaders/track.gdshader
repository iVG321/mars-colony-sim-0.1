// A wheel's mark on the ground (VehicleLayer): one quad a stretch, soft at its edges, the tyre's cleats across it. uv.x across, uv.y along.
shader_type spatial;
render_mode depth_draw_never, cull_disabled, shadows_disabled, specular_disabled;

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
    ALBEDO = mix(vec3(0.115, 0.060, 0.038), vec3(0.34, 0.19, 0.12), lip * 0.5);
    ROUGHNESS = 1.0;
    ALPHA = edge * (0.36 + 0.26 * cleat) * (1.0 - 0.4 * lip);
}
