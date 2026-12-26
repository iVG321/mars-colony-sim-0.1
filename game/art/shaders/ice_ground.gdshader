shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, shadows_disabled, fog_disabled, depth_draw_never;
// The soft shade or outline an ice tag has on the ground (ScoutLayer). It lies on the ground's coarse shape, so it is drawn as if it were a
// little nearer to the camera than it is: the finer ground never pokes through it, while a hill in front still hides it.
uniform vec4 ink : source_color = vec4(1.0);

void vertex() {
    vec4 seen = MODELVIEW_MATRIX * vec4(VERTEX, 1.0);
    float far = length(seen.xyz);
    seen.xyz *= 1.0 - min(0.5, (1.0 + far * 0.012) / far);
    POSITION = PROJECTION_MATRIX * seen;
}

void fragment() {
    ALBEDO = ink.rgb;
    ALPHA = ink.a * COLOR.a;
}
