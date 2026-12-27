// The shadow of a loose stone: the same chip laid flat on its bit of ground along the sun. The renderer's own shadows are too coarse for something a hand wide, and every stone in
// them would be drawn once more for each. As the tread does (tyre.gdshader) it takes the sun away in light(), so it is gone by night, in a storm's haze and in a building's shadow.
// It lies along the scene's light (light_way), which stays up a while after the real sun has set: by the real one these shadows went out at once while the buildings still threw long ones.
shader_type spatial;
render_mode blend_mul, depth_draw_never, cull_disabled, ambient_light_disabled, fog_disabled, world_vertex_coords;
stencil_mode read, write, compare_not_equal, 9;
#include "res://art/shaders/stones.gdshaderinc"

global uniform vec3 light_way;
global uniform float shade_now;   // 0 as the sun's shadows give way to the night light's (WorldLayer)
uniform vec3 sky_fill = vec3(0.4);
uniform float shade = 1.0;
uniform float lift_m = 0.006;
uniform float longest = 5.0;
uniform float low_sky = 0.0;        // and this much of the sky's light with it: round a low sun the sky is brightest
varying flat vec3 way;              // light_way as light() sees it

void vertex() {
    vec3 at = MODEL_MATRIX[3].xyz;
    float away = max(0.1, length((VIEW_MATRIX * vec4(at, 1.0)).xyz));
    float left = light_way.y > 0.02 ? left_of(at.xz, length(MODEL_MATRIX[0].xyz), INSTANCE_CUSTOM.w, COLOR.a * 1000.0, away, abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y * 0.5 / away) : 0.0;
    vec3 w = (VERTEX - at) * left;
    vec2 slope = INSTANCE_CUSTOM.xy;
    float up = w.y + INSTANCE_CUSTOM.z * left - dot(slope, w.xz);
    // along the sun until it meets the ground; the foot, in the dust, straight up to it and in under the stone
    if (up > 0.0) w.xz -= light_way.xz * min(up / max(light_way.y - dot(slope, light_way.xz), 0.02), up * longest / max(length(light_way.xz), 0.05));
    else w.xz *= 0.75;
    w.y = dot(slope, w.xz) - INSTANCE_CUSTOM.z * left + lift_m + 0.00015 * away;
    VERTEX = left > 0.0 ? at + w : at - vec3(0.0, 1.0, 0.0);
    NORMAL = normalize(vec3(-slope.x, 1.0, -slope.y));
    way = (VIEW_MATRIX * vec4(light_way, 0.0)).xyz;
}

void fragment() {
    ALBEDO = vec3(1.0);
    ROUGHNESS = 1.0;
    SPECULAR = 0.0;
    EMISSION = vec3(1.0);
}

void light() {
    // only the light the shadow lies along: at dusk and dawn the sun and the night light both shine for a while, and the second one would take low_sky off once more
    if (LIGHT_IS_DIRECTIONAL && dot(LIGHT, way) > 0.999) {
        vec3 sun = LIGHT_COLOR * ATTENUATION / PI * max(dot(NORMAL, LIGHT), 0.0);
        DIFFUSE_LIGHT -= shade * shade_now * (sun + low_sky * sky_fill * ATTENUATION) / max(sky_fill + sun, vec3(1e-4));
    }
}
