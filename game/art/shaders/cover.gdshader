// The blanket over a sleeper and the curtain before a shower (View/CoverLayer.cs). The mesh is a flat sheet; its folds are made here.
// COLOR: the cloth. Custom data, r: how far the blanket is pulled up; g: the side its sleeper lies on (-1, 0 on the back, 1); b: a number of its own;
// a: the light of the room, as in crew.gdshader (0 none of its own, 1 dark to 16 full).
shader_type spatial;
render_mode cull_disabled;

global uniform float night;
global uniform float clock;

uniform float blanket = 1.0;
uniform vec3 room_warm = vec3(1.0);   // as crew.gdshader has them (data/inside.json)
uniform vec2 room_dark = vec2(0.0);

varying vec3 cloth;
varying float fold;
varying vec2 weave;
varying flat float room;

vec3 to_linear(vec3 c) {
    return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c));
}
float bump(float x, float at, float wide) { float d = (x - at) / wide; return exp(-d * d); }

const float LONG = 1.27, HEEL = 0.12, WIDE = 0.475;   // metres: from under the heels to the chest, and half across

// the blanket at x (-1 to 1 across) and z (0 at the feet, 1 at the chest), metres over the mattress
float lies(float x, float z, float side, float own) {
    // on the back: the feet stick up, the legs lie low, then the body
    float back = 0.185 + 0.125 * bump(z, 0.09, 0.085) + 0.05 * smoothstep(0.50, 0.80, z);
    back *= 1.0 - smoothstep(0.42, 0.86, abs(x));
    // on the side: narrow and high over the hip, the knees pushed out before them
    float s = sign(side);
    float knees = max(0.78 * bump(z, 0.57, 0.17), 0.62 * bump(z, 0.27, 0.17));   // and the feet
    float turned = mix(0.28, 0.395, smoothstep(0.20, 0.50, z));
    turned *= (1.0 - smoothstep(0.36 + knees, 0.72 + knees * 0.8, x * s)) * (1.0 - smoothstep(0.38, 0.80, -x * s));
    float h = mix(back, turned, abs(side));
    // folds run away from the body
    float away = smoothstep(0.25, 0.8, abs(x));
    h += 0.014 * away * sin(z * 34.0 + own * 40.0 + x * 5.0) + 0.008 * sin(z * 13.0 + x * 9.0 + own * 20.0);
    h += 0.054 - 0.108 * smoothstep(0.95, 1.0, abs(x));                 // it hangs over the edge of the bed
    return h - 0.22 * (1.0 - smoothstep(0.0, 0.035, z)) * (1.0 - smoothstep(0.5, 0.8, abs(x))) + 0.018 * bump(z, 0.965, 0.03);   // tucked in at the feet, turned back at the chest
}

void vertex() {
    cloth = to_linear(COLOR.rgb);
    room = (floor(INSTANCE_CUSTOM.a) - 1.0) / 15.0;
    weave = UV;
    if (blanket > 0.5) {
        float x = VERTEX.x, z = VERTEX.z * INSTANCE_CUSTOM.r, side = INSTANCE_CUSTOM.g, own = INSTANCE_CUSTOM.b;
        float y = lies(x, z, side, own), e = 0.02;
        float dx = (lies(x + e, z, side, own) - lies(x - e, z, side, own)) / (2.0 * e * WIDE), dz = (lies(x, z + e, side, own) - lies(x, z - e, side, own)) / (2.0 * e * LONG);
        y += 0.004 * sin(clock * 1.3 + own * 6.3) * smoothstep(0.6, 0.9, z) * (1.0 - abs(x));   // they breathe
        VERTEX = vec3(x * WIDE, y, z * LONG - HEEL);
        NORMAL = normalize(vec3(-dx, 1.0, -dz));
        fold = 0.0;
    } else {
        // hung on the rail: tight pleats at the top, looser and moving a little further down
        float down = 1.0 - UV.y, a = UV.x * 69.0 + 0.6 * sin(UV.x * 21.0) + 0.25 * down * sin(clock * 1.1 + UV.x * 9.0);
        VERTEX.z += 0.022 * sin(a) * (0.6 + 0.6 * down);
        NORMAL = normalize(vec3(-cos(a) * 1.2, 0.0, 1.0));
        fold = sin(a);
    }
}

void fragment() {
    vec3 c = cloth;
    if (blanket > 0.5) {
        c = mix(c, vec3(0.60, 0.57, 0.50), smoothstep(0.925, 0.935, weave.y));                           // the sheet, turned back over it
        c *= 1.0 - 0.35 * (smoothstep(0.80, 0.81, weave.y) - smoothstep(0.84, 0.85, weave.y));            // a woven stripe
        c *= 0.94 + 0.06 * sin(weave.x * 260.0) * sin(weave.y * 330.0) * (1.0 - smoothstep(0.002, 0.012, fwidth(weave.x)));
    } else {
        c *= 0.82 + 0.18 * fold;
        c = mix(c, c * vec3(0.35, 0.62, 0.68), smoothstep(0.075, 0.08, weave.y) - smoothstep(0.125, 0.13, weave.y));   // a band along its hem
    }
    vec3 n = normalize(NORMAL);
    ALBEDO = c;
    ROUGHNESS = 0.9;
    EMISSION = c * vec3(1.0, 0.84, 0.64) * night * 1.1 * step(room, -0.001);   // indoors: the room's lights are on it (crew.gdshader)
    if (room > -0.001) {
        n = (INV_VIEW_MATRIX * vec4(n, 0.0)).xyz;
        float falls = 0.42 + 0.40 * max(0.0, n.y) + 0.30 * max(0.0, dot(n, normalize(INV_VIEW_MATRIX[2].xyz + vec3(0.0, 0.6, 0.0))));
        EMISSION = c * room_warm * falls * room + c * (room_dark.x * 0.9 * (1.0 - night) + vec3(0.55, 0.70, 1.0) * room_dark.y * 1.3 * night);
        ALBEDO = vec3(0.0); SPECULAR = 0.0; AO = 0.0; AO_LIGHT_AFFECT = 1.0;
    }
}
