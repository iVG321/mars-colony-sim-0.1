// The light of a yard lamp (YardLights): a box over what it reaches, drawn over the finished picture. For every pixel it asks how far what is
// seen there is from the lamp and turns it up by that, in the lamp's colour: the ground keeps its grain, a crate its paint, and whoever walks
// through is lit on the side toward the lamp. No real light and no shadow, so a thousand people's yards are one draw. What is dark stays dark.
shader_type spatial;
render_mode unshaded, blend_mul, depth_draw_never, depth_test_disabled, cull_front, shadows_disabled, fog_disabled;

#include "yard_power.gdshaderinc"

uniform sampler2D depth : hint_depth_texture, filter_nearest, repeat_disable;
uniform float strength = 8.0;
uniform float reach = 5.0;       // nothing past this, from the middle of what it lights (m)
uniform float soft = 2.0;        // half as bright this far from the lamp (m)
uniform float on_things = 1.0;   // the share of it that what stands up from the ground gets
uniform float high = 1.0;        // the lamp over the ground (m)
uniform float flood = 0.0;       // 1: floodlights on a mast; 0: a lamp under a hood, which throws its light down and out
global uniform float night;
global uniform float murk;
global uniform vec2 dust_blown;   // how far the storm's dust has blown (m, TerrainLayer.Blow)
uniform vec2 dust_wind = vec2(9.0, 4.0);
uniform float dust_shade = 0.45;   // the share of the light a thick streak of blowing dust keeps, in a storm in the dark
global uniform vec4 veil;          // the haze now: its colour (linear) and how thick (1/m, WorldLayer.Haze)
global uniform vec3 ground_throw;  // what the plain shows of itself now, and on a clear night (WorldLayer)
global uniform vec3 ground_clear;

// where the storm's dust is now: the very streaks the ground has (ground.gdshader, storm), so what dims a lamp is what blows
float hash(vec2 p) {
    vec3 p3 = fract(vec3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return fract((p3.x + p3.y) * p3.z);
}
float noise(vec2 p) {
    vec2 i = floor(p), f = fract(p);
    vec2 u = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), u.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), u.x), u.y);
}
float dust_at(vec2 p) {
    vec2 wd = normalize(dust_wind);
    vec2 sp = mat2(vec2(wd.x, -wd.y), vec2(wd.y, wd.x)) * (p - dust_blown);
    return smoothstep(0.2, 0.8, noise(sp * vec2(0.012, 0.07) + 3.0)) * smoothstep(0.3, 0.75, noise(sp * vec2(0.05, 0.35) + 9.0));
}

varying flat vec3 middle;
varying flat vec3 lamp;
varying flat float power;

void vertex() {
    middle = MODEL_MATRIX[3].xyz;
    lamp = middle + vec3(INSTANCE_CUSTOM.z, high, INSTANCE_CUSTOM.w);
    power = burning(INSTANCE_CUSTOM.xy) * strength * night * night;   // squared: in the half dark of dusk or a dust storm there is less to add to
    if (power <= 0.0) POSITION = vec4(2.0, 2.0, 2.0, 1.0);   // out: nothing to draw
    else POSITION = PROJECTION_MATRIX * (MODELVIEW_MATRIX * vec4(VERTEX, 1.0));
}

// What is seen at a place on the screen, from the camera (m).
vec3 seen(vec2 uv, mat4 back) {
    vec4 v = back * vec4(uv * 2.0 - 1.0, texture(depth, uv).r, 1.0);
    return v.xyz / v.w;
}

// Of the steps to the pixels either side the one that stays on the same surface: at an edge the other one jumps.
vec3 along(vec3 before, vec3 at, vec3 after) {
    vec3 a = at - before, b = after - at;
    return dot(a, a) < dot(b, b) ? a : b;
}

void fragment() {
    vec2 px = 1.0 / VIEWPORT_SIZE;
    vec3 v = seen(SCREEN_UV, INV_PROJECTION_MATRIX);
    vec3 p = (INV_VIEW_MATRIX * vec4(v, 1.0)).xyz;
    float d_eye = length(v);
    vec2 out_ = (p.xz - middle.xz) / reach;
    float edge = clamp(1.0 - dot(out_, out_), 0.0, 1.0);
    if (edge <= 0.0) discard;
    vec3 to = lamp - p;
    float d = length(to);
    vec3 right = along(seen(SCREEN_UV - vec2(px.x, 0.0), INV_PROJECTION_MATRIX), v, seen(SCREEN_UV + vec2(px.x, 0.0), INV_PROJECTION_MATRIX));
    vec3 down = along(seen(SCREEN_UV - vec2(0.0, px.y), INV_PROJECTION_MATRIX), v, seen(SCREEN_UV + vec2(0.0, px.y), INV_PROJECTION_MATRIX));
    vec3 n = normalize(mat3(INV_VIEW_MATRIX) * cross(down, right));
    to /= max(d, 0.001);
    float fade = 1.0 / (1.0 + d * d / (soft * soft));
    float faces = mix(0.25, 1.0, clamp(dot(n, to), 0.0, 1.0));
    float hood = flood > 0.5 ? 1.0 : 1.0 - 0.7 * smoothstep(-0.1, 1.0, p.y - lamp.y);
    float deep = smoothstep(-1.5, -0.5, p.y - middle.y);
    deep *= mix(1.0, on_things, smoothstep(0.35, 0.9, p.y - middle.y));
    float share = 1.0;
    if (murk > 0.01) {
        // a storm in the dark: the picture has the haze in it already, and turning that up made a lamp a bonfire. So: the light this lamp throws on a clear night,
        // less what the dust on the way to the eye takes, as a share of what is seen here. Never more than without the storm
        float through = exp(-d_eye * veil.a);
        const vec3 bright = vec3(0.2126, 0.7152, 0.0722);   // by brightness, not colour by colour: the clear night is blue, and its share of the red would leave the light pink
        float lit = dot(ground_clear, bright) * through / max(dot(ground_throw * through + veil.rgb * (1.0 - through), bright), 0.0001);
        share = mix(1.0, min(lit, 1.0), smoothstep(0.0, 0.4, murk));
        share *= 1.0 - murk * dust_shade * dust_at(p.xz) * (1.0 - smoothstep(0.3, 1.2, p.y - middle.y));   // it blows low: walls and windows keep still
    }
    ALBEDO = vec3(1.0) + colour * power * edge * edge * fade * faces * hood * deep * share;
}
