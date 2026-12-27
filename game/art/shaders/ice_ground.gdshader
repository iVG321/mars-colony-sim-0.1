shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, shadows_disabled, fog_disabled, depth_draw_never;
// The outline an ice tag has on the ground (ScoutLayer). It lies on the ground's coarse shape, so it is drawn as if it were a
// little nearer to the camera than it is: the finer ground never pokes through it, while a hill in front still hides it.
// Its width is told in pixels (of a 1080 line screen), so it is a thin line at any zoom: UV is the way out from the line on the ground,
// COLOR.r 1 at the glow's edge.
uniform vec4 ink : source_color = vec4(1.0);
uniform float line_px = 1.1;
uniform float glow_px = 5.0;

void vertex() {
    vec3 mid = (MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
    float metres = -mid.z * 2.0 / (abs(PROJECTION_MATRIX[1][1]) * 1080.0);   // one such pixel at that depth
    float wide = max(metres, 0.0) * mix(line_px, glow_px, COLOR.r);
    vec4 seen = MODELVIEW_MATRIX * vec4(VERTEX + vec3(UV.x, 0.0, UV.y) * wide, 1.0);
    float far = length(seen.xyz);
    seen.xyz *= 1.0 - min(0.5, (1.0 + far * 0.012) / far);
    POSITION = PROJECTION_MATRIX * seen;
}

void fragment() {
    ALBEDO = ink.rgb;
    ALPHA = ink.a * COLOR.a;
}
