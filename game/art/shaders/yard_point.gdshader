// The glow round a yard lamp (YardLights): a small soft disc that faces the camera and never gets smaller than a couple of pixels, so from far
// off the ways of a base read as strings of lights.
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

#include "yard_power.gdshaderinc"

uniform float size = 0.3;
uniform float bright = 1.0;
uniform float high = 1.0;

varying flat float power;

void vertex() {
    power = burning(INSTANCE_CUSTOM.xy) * bright;
    vec4 at = VIEW_MATRIX * vec4(MODEL_MATRIX[3].xyz + vec3(0.0, high, 0.0), 1.0);
    float pixel = -at.z * 2.0 / (PROJECTION_MATRIX[1][1] * VIEWPORT_SIZE.y);   // a pixel out there, in metres
    float r = max(size, 2.2 * pixel);
    power *= mix(1.0, 0.55, clamp(r / size - 1.0, 0.0, 1.0));
    at.xy += VERTEX.xy * r;
    at.z += 0.12;                                  // before its own glass, not in it
    POSITION = PROJECTION_MATRIX * at;
}

void fragment() {
    vec2 q = UV * 2.0 - 1.0;
    float d = dot(q, q);
    float glow = max(0.0, exp(-5.0 * d) - 0.0067) + 0.6 * exp(-60.0 * d);
    ALBEDO = colour;
    ALPHA = glow * power;
}
