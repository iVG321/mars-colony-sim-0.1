// A pool of lamp light on the ground at night (helmet lamps, headlights), one quad each, added to what is under it: no real light, so 1000 cost
// little. The quad lies flat, the lamp at its near edge (uv.y = 1), the light spreading away from it. COLOR: its colour, alpha its strength.
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

global uniform float night;

void fragment() {
    vec2 p = vec2((UV.x - 0.5) * 2.0, 1.0 - UV.y);                 // across -1..1, along 0..1 from the lamp
    float wide = 0.16 + 0.84 * smoothstep(0.0, 0.75, p.y);
    float across = 1.0 - smoothstep(0.15, 1.0, abs(p.x) / wide);
    float along = smoothstep(0.0, 0.22, p.y) * (1.0 - smoothstep(0.35, 1.0, p.y));
    ALBEDO = COLOR.rgb * vec3(0.50, 0.38, 0.28);                    // off rust ground
    ALPHA = across * along * COLOR.a * night;
}
