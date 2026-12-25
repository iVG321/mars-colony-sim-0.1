// The soft shade under and round something that stands on the ground (LockLayer's platforms): the sky's light does not get in there, whatever the sun does. COLOR.a: how much.
shader_type spatial;
render_mode unshaded, blend_mul, depth_draw_never, fog_disabled, shadows_disabled;

void vertex() {
    // off the ground a little more the further it is, or the two would flicker
    float away = length((MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz);
    VERTEX.y += 0.0002 * away;
}

void fragment() {
    ALBEDO = mix(vec3(1.0), vec3(0.16, 0.12, 0.10), COLOR.a);
}
