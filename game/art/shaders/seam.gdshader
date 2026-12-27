// The soft dark seam where a stone meets the ground (Stones.Seat): a ring round its foot, dark at the stone and gone a little way out. The sky does not get in there, whatever the sun
// does. BLOCK: round the map's own rocks (TerrainLayer), else the loose stones (LooseStones); each goes as its stone goes, and gives way to the seam in the picture of them all (FarStones).
shader_type spatial;
render_mode unshaded, blend_mul, depth_draw_never, cull_disabled, fog_disabled, shadows_disabled, world_vertex_coords;
#include "res://art/shaders/stones.gdshaderinc"

global uniform vec3 light_way;
global uniform float shade_now;
global uniform float seat_now;      // how much of it shows in the light of this hour (WorldLayer)
uniform vec2 seam_px = vec2(0.8, 6.0);   // stones of this radius in pixels, from and to: a dark line round every little one looks inked
uniform vec3 seam_tone = vec3(0.16, 0.10, 0.08);   // what is left of the ground's colour in the dark of it
uniform float seam = 0.8;           // how much of that
uniform float seam_lee = 0.25;      // how far it leans away from the light, in the stone's radii
uniform vec2 far_stones_seen = vec2(0.10, 0.26);
uniform float lift_m = 0.001;

void vertex() {
    vec3 at = MODEL_MATRIX[3].xyz;
    float away = max(0.1, length((VIEW_MATRIX * vec4(at, 1.0)).xyz)), r = length(MODEL_MATRIX[0].xyz), px_a_m = abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y * 0.5 / away;
#ifdef BLOCK
    r *= 0.5;
    float left = 1.0 - smoothstep(0.16, 0.3, worn_at(at.xz));
#else
    float left = left_of(at.xz, r, INSTANCE_CUSTOM.w, COLOR.a * 1000.0, away, px_a_m);
#endif
    vec3 w = (VERTEX - at) * left;
    vec2 slope = INSTANCE_CUSTOM.xy;
    float low = 1.0 - smoothstep(0.2, 0.75, light_way.y);
    w.xz -= light_way.xz * (seam_lee * low * shade_now * r * left * (1.0 - UV.x));
    w.y = dot(slope, w.xz) - INSTANCE_CUSTOM.z * left + lift_m + 0.00015 * away;
    // as the stone shrinks to a pixel, and as the far picture comes in
    float dark = left * seat_now * smoothstep(seam_px.x, seam_px.y, r * px_a_m) * (1.0 - smoothstep(far_stones_seen.x, far_stones_seen.y, 1.0 / px_a_m));
    VERTEX = dark > 0.004 ? at + w : at - vec3(0.0, 1.0, 0.0);
    COLOR = vec4(dark, 0.0, 0.0, 1.0);
}

void fragment() {
    float t = clamp(UV.x, 0.0, 1.0);
    ALBEDO = mix(vec3(1.0), seam_tone, seam * COLOR.r * t * t * (1.6 - 0.6 * t));
}
