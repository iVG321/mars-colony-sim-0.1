// The glow round a yard lamp (YardLights): a small soft disc that faces the camera and never gets smaller than a couple of pixels, so from far
// off the ways of a base read as strings of lights.
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

#include "yard_power.gdshaderinc"

uniform float size = 0.3;
uniform float bright = 1.0;
uniform float high = 1.0;
uniform float halo = 6.0;          // a dust storm in the dark: the disc this many times as wide,
uniform float halo_bright = 0.35;  // and its soft part this bright (ViewStyle)
global uniform float murk;
global uniform vec4 veil;          // the haze now: its colour and how thick (WorldLayer.Haze)

varying flat float power;
varying flat float wide;

void vertex() {
    power = burning(INSTANCE_CUSTOM.xy) * bright;
    vec4 at = VIEW_MATRIX * vec4(MODEL_MATRIX[3].xyz + vec3(0.0, high, 0.0), 1.0);
    power *= mix(1.0, exp(-length(at.xyz) * veil.a), smoothstep(0.0, 0.4, murk));   // less what the dust on the way takes: never brighter than in clear air
    float pixel = -at.z * 2.0 / (PROJECTION_MATRIX[1][1] * VIEWPORT_SIZE.y);   // a pixel out there, in metres
    float r = max(size, 2.2 * pixel);
    power *= mix(1.0, 0.55, clamp(r / size - 1.0, 0.0, 1.0));
    wide = 1.0 + (halo - 1.0) * murk;
    r *= wide;
    at.xy += VERTEX.xy * r;
    at.xyz *= 1.0 - min(0.5, (r - r / wide) / max(0.1, -at.z));   // a halo hangs in the air before the ground too: as near as it is wide, on the same line of sight
    at.z += 0.12;                                  // before its own glass, not in it
    POSITION = PROJECTION_MATRIX * at;
}

void fragment() {
    vec2 q = UV * 2.0 - 1.0;
    float d = dot(q, q);
    float glow = max(0.0, exp(-5.0 * d) - 0.0067) + 0.6 * exp(-60.0 * d);
    if (wide > 1.0) {   // the lamp as it was, in the middle of a wide faint glow
        float n = d * wide * wide;
        glow = max(0.0, exp(-5.0 * n) - 0.0067) + 0.6 * exp(-60.0 * n) + murk * halo_bright * pow(1.0 - min(1.0, sqrt(d)), 2.0);
    }
    ALBEDO = colour;
    ALPHA = glow * power;
}
