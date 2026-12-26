// The lamps' light at night on what lies on the ground, as the ground itself has it (ground.gdshader's EMISSION; BaseSheet's picture, g): no lamp is a real light.
uniform sampler2D lamp_map : filter_linear, repeat_disable, hint_default_black;
uniform vec2 lamp_origin = vec2(0.0);
uniform vec2 lamp_size = vec2(0.0001);
uniform vec3 lamp_colour : source_color = vec3(1.0, 0.86, 0.66);
global uniform float night;

vec3 lamplight(vec3 c, vec2 at) {
    vec2 uv = (at - lamp_origin) / lamp_size;
    if (night <= 0.0 || any(lessThan(uv, vec2(0.0))) || any(greaterThan(uv, vec2(1.0)))) return vec3(0.0);
    return mix(c, vec3(dot(c, vec3(0.3, 0.55, 0.15))), 0.55) * lamp_colour * texture(lamp_map, uv).g * night * 2.9;
}
