// A pool of lamp light on the ground at night (helmet lamps, headlights), one quad each, added to what is under it: no real light, so 1000 cost
// little. The quad lies flat, the lamp at its near edge (uv.y = 1), the light spreading away from it. COLOR: its colour, alpha its strength.
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

global uniform float night;
global uniform float murk;
global uniform vec4 veil;   // the haze now: its colour and how thick (WorldLayer.Haze)

varying flat float through;

void vertex() {
    through = mix(1.0, exp(-length((MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz) * veil.a), smoothstep(0.0, 0.4, murk));   // a storm in the dark takes its share
}

void fragment() {
    vec2 p = vec2((UV.x - 0.5) * 2.0, 1.0 - UV.y);                 // across -1..1, along 0..1 from the lamp
    float wide = 0.14 + 0.86 * p.y;
    float off = p.x / wide;
    float across = exp(-3.2 * off * off) * (1.0 - smoothstep(0.7, 1.0, abs(p.x)));
    float along = smoothstep(0.0, 0.10, p.y) * exp(-2.4 * p.y) * (1.0 - smoothstep(0.45, 1.0, p.y));   // brightest close by, fades out: no edge
    ALBEDO = COLOR.rgb * vec3(0.62, 0.37, 0.23);                    // off rust ground
    ALPHA = across * along * COLOR.a * night * through;
}
