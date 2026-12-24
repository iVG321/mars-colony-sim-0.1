// The colonists: one figure mesh for everybody (Models.Crew.cs), moved here, so 1000 people at work cost what 1000 standing do.
// The mesh says what each vertex is (CUSTOM0: its colour, and in alpha what it is made of; UV: the hair style it belongs to, or less than 0 the
// tool, and the limb it is on; UV2: the two joints it moves with, and as the second one's fraction how much goes with that one).
// How the joints stand is a picture: a row per frame of every clip, three pixels per joint (View/Motions.cs).
// The instance's colour is the person's own (suit bands, coverall); alpha: 1 + the tool in their hand + where they look (a share of a turn).
// Its custom data: r the row of the clip they come from (less than 0: -1 - row, a suit with nobody in it), g the row of the one they go to,
// b how far they are over (0 to 1), a their own number (0 to 1), which also picks their skin, hair and build, and in whole numbers over it the
// light of the room they are in (CrewLayer): 0 none of its own, 1 dark to 16 full; 32 more: they have taken the overall off (bed, shower).
shader_type spatial;

global uniform float night;
global uniform float clock;

uniform sampler2D poses : filter_linear, repeat_disable;
uniform float suit = 0.0;       // 1: a suit outside: helmet lamps, the plain's dust
uniform float far = 0.0;        // 1: the figure in few triangles
uniform vec3 room_warm = vec3(1.0);   // the light of a room that has its own (data/inside.json)
uniform vec2 room_dark = vec2(0.0);   // what comes in through its windows, by day and at night
uniform float studio = 0.0;     // 1: for the picture on their card: no light but its own lamps, and nobody blinks
uniform int skins = 1;
uniform int hairs = 1;
uniform float hair_styles = 5.0;
uniform vec3 skin_colour[8];    // sRGB
uniform vec3 hair_colour[8];
uniform vec3 dust_colour : source_color = vec3(0.70, 0.46, 0.31);

varying vec3 vcol;
varying vec3 mpos;
varying float limp;
varying flat vec3 skin;
varying flat vec3 hair;
varying flat vec3 own;          // three numbers of their own
varying flat float kind;        // what the vertex is made of (Models.Skin)
varying flat float part;        // the limb
varying flat float light;        // 1: in a T-shirt and shorts
varying flat float room;        // how brightly the room they are in is lit, with a light of its own; below 0: it has none

const float PLAIN = 0.0, OWN = 1.0, BARE = 2.0, HAIR = 3.0, VISOR = 4.0, LAMP = 5.0, FACE = 6.0;

vec3 to_linear(vec3 c) {
    return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c));
}
float style_of(float mine) { return floor(mine * (hair_styles + 0.6)) + 1.0; }   // one past the last is a shaved head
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
// joint j as it stands in this row, between two frames
void joint(float row, float j, float share, vec2 px, inout vec4 x, inout vec4 y, inout vec4 z) {
    vec2 at = vec2(j * 3.0 + 0.5, row + 0.5) * px;
    x += share * textureLod(poses, at, 0.0);
    y += share * textureLod(poses, at + vec2(px.x, 0.0), 0.0);
    z += share * textureLod(poses, at + vec2(2.0 * px.x, 0.0), 0.0);
}

void vertex() {
    float who = fract(INSTANCE_CUSTOM.a), over = INSTANCE_CUSTOM.b, from = INSTANCE_CUSTOM.r;
    light = step(32.0, INSTANCE_CUSTOM.a);
    room = (floor(INSTANCE_CUSTOM.a) - 32.0 * light - 1.0) / 15.0;
    vec3 v = VERTEX;
    mpos = v;
    kind = floor(CUSTOM0.a * 255.0 / 32.0 + 0.5);
    part = UV.y;
    own = fract(who * vec3(61.7, 23.3, 91.1) + vec3(0.13, 0.41, 0.77));
    skin = to_linear(skin_colour[int(own.x * float(skins))]);
    hair = to_linear(hair_colour[int(own.y * float(hairs))]);
    float arm = step(0.5, part) * step(part, 1.5), head = step(2.5, part);
    // everybody's hair is on the mesh, and every tool: all but their own is folded away
    float style = style_of(own.z), held = floor(COLOR.a) - 1.0;
    if (kind == HAIR && abs(UV.x - (far > 0.5 && style <= hair_styles ? 1.0 : style)) > 0.5) v = vec3(0.0, 1.65, 0.0);
    if (UV.x < -0.5 && abs(-UV.x - held) > 0.5) v = vec3(0.0, 1.2, 0.0);
    // no two built quite the same
    float built = (1.0 - suit) * (own.y - 0.5);
    v.x *= 1.0 + (0.14 * built) * (1.0 - head) * smoothstep(0.85, 1.35, v.y);
    v.xz *= 1.0 - (0.10 * built) * (1.0 - head) * (1.0 - arm) * (1.0 - smoothstep(0.7, 1.15, v.y));
    vec3 n = NORMAL;
    // where they look: the head turns on the neck
    if (head > 0.5) {
        float look = fract(COLOR.a);
        look = (look - step(0.5, look)) * 6.2832;
        float cl = cos(look), sl = sin(look);
        v.xz = vec2(cl * v.x + sl * v.z, cl * v.z - sl * v.x);
        n.xz = vec2(cl * n.x + sl * n.z, cl * n.z - sl * n.x);
    }
    limp = from < 0.0 ? 1.0 - over : 0.0;
    if (from < 0.0) from = -1.0 - from;
    float first = UV2.x, second = floor(UV2.y), share = fract(UV2.y) / 0.99;
    vec2 px = 1.0 / vec2(textureSize(poses, 0));
    vec4 x = vec4(0.0), y = vec4(0.0), z = vec4(0.0);
    if (over < 0.999) {
        joint(from, first, (1.0 - over) * (1.0 - share), px, x, y, z);
        if (share > 0.001) joint(from, second, (1.0 - over) * share, px, x, y, z);
    }
    if (over > 0.001) {
        joint(INSTANCE_CUSTOM.g, first, over * (1.0 - share), px, x, y, z);
        if (share > 0.001) joint(INSTANCE_CUSTOM.g, second, over * share, px, x, y, z);
    }
    v = vec3(dot(x, vec4(v, 1.0)), dot(y, vec4(v, 1.0)), dot(z, vec4(v, 1.0)));
    VERTEX = v * (1.0 + (1.0 - suit) * 0.09 * (own.x - 0.5));   // tall ones and short ones
    NORMAL = normalize(vec3(dot(x.xyz, n), dot(y.xyz, n), dot(z.xyz, n)));
    vec3 c = to_linear(CUSTOM0.rgb);
    vcol = kind == OWN ? c * to_linear(COLOR.rgb) : kind == BARE || kind == FACE ? c * skin : kind == HAIR ? hair : c;
}

// how much of a line or a spot covers the pixel: d its distance (m), w the pixel's size
float ink(float d, float w) { return 1.0 - smoothstep(-0.7 * w, 0.7 * w, d); }

void fragment() {
    vec3 c = vcol;
    vec3 p = mpos;
    float w = max(length(fwidth(p)) * 0.7, 0.0006);
    float close = 1.0 - smoothstep(0.012, 0.03, w);   // the small things fade before they can shimmer
    float rough = 0.85, shine = 0.0;
    if (kind == FACE) {
        float front = smoothstep(0.02, 0.05, p.z);
        vec2 q = vec2(abs(p.x), p.y);
        // the hairline and the stubble under it, the brows, the eyes, the mouth, a beard for some
        float shaved = step(hair_styles + 1.0, style_of(own.z));
        float scalp = max(ink(1.698 - p.y - 0.010 * noise(p.xz * 60.0), w), ink(p.z + 0.012, 0.012) * step(1.585, p.y));
        c = mix(c, hair, scalp * mix(0.9, 0.28, shaved));
        float shade = smoothstep(0.045, 0.0, length((q - vec2(0.031, 1.655)) * vec2(1.0, 1.5))) * 0.22 + 0.25 * ink(p.y - 1.545, 0.02);   // the sockets, under the chin
        c *= 1.0 - shade * front;
        c = mix(c, c * vec3(1.12, 0.86, 0.80), 0.5 * front * (1.0 - smoothstep(0.008, 0.024, length(q - vec2(0.044, 1.612)))));             // the cheeks
        float bearded = step(0.62, fract(own.y * 7.3)) * (1.0 - step(2.5, style_of(own.z)) * step(style_of(own.z), 4.5));
        float beard = ink(p.y - 1.598 + 0.35 * max(0.0, 0.03 - q.x) - 0.6 * max(0.0, q.x - 0.05), 0.006) * front;
        float lips = length((vec2(p.x, p.y) - vec2(0.0, 1.578)) * vec2(1.0, 3.4)) - 0.021;
        c = mix(c, hair, beard * bearded * 0.85 * (1.0 - ink(lips - 0.004, w)));
        c = mix(c, c * vec3(0.72, 0.46, 0.44), 0.75 * ink(lips, w) * front * close);
        c = mix(c, c * 0.35, 0.8 * ink(abs(p.y - 1.578 - 2.0 * p.x * p.x) - 0.0012, w) * ink(q.x - 0.019, w) * front * close);
        float brow = ink(length((q - vec2(0.032, 1.676 - 0.10 * abs(q.x - 0.030))) * vec2(1.0, 4.2)) - 0.020, w);
        c = mix(c, hair * 0.8, 0.9 * brow * front);
        float shut = step(0.985, fract(clock * 0.21 + own.x * 9.0)) * (1.0 - studio);
        vec2 e = (q - vec2(0.031, 1.651)) * vec2(1.0, mix(1.5, 7.0, shut));
        float eye = ink(length(e) - 0.0125, w) * front;
        c = mix(c, vec3(0.62, 0.60, 0.57), eye * (1.0 - shut));
        c = mix(c, vec3(0.035, 0.022, 0.016), eye * max(shut, max(ink(length((q - vec2(0.030, 1.651)) * vec2(1.0, 1.1)) - 0.0082, w), ink(1.6565 - p.y, w))));
        rough = 0.62;
    } else if (kind == BARE) {
        rough = 0.62;
    } else if (kind == HAIR) {
        float strand = noise(vec2(atan(p.x, p.z) * 26.0, p.y * 14.0));
        c *= 0.72 + 0.6 * strand * close + 0.3 * (1.0 - close);
        rough = 0.55;
    } else if (light > 0.5 && part < 2.5) {
        // under the overall: a T-shirt, shorts, bare feet
        float neck = 1.42 + 0.9 * p.x * p.x - 0.03 * step(0.0, p.z);
        float top = part < 0.5 ? ink(p.y - neck, w) : part < 1.5 ? ink(1.225 - p.y, w) : 0.0;
        float shorts = part < 0.5 ? ink(p.y - 0.985, w) : part > 1.5 ? ink(0.60 - p.y, w) : 0.0;
        c = mix(skin, vec3(0.42, 0.41, 0.38), top);
        c = mix(c, vec3(0.055, 0.075, 0.105), shorts);
        c *= 0.90 + 0.18 * noise(p.xy * 30.0 + p.z * 21.0);
        rough = 0.75;
    } else if (kind == OWN && suit < 0.5) {
        // the coverall: a yoke and side panels a shade darker, a zip, two chest pockets, a name tape, a patch on the arm, creases at the joints
        float front = step(0.0, p.z);
        vec2 q = vec2(abs(p.x), p.y);
        if (part < 0.5) {
            c *= 1.0 - 0.32 * ink(1.345 - p.y + 0.25 * q.x * front, w);
            c *= 1.0 - 0.30 * ink(0.030 - abs(p.z), w) * step(0.10, q.x) * step(p.y, 1.30);
            c = mix(c, vec3(0.30, 0.29, 0.27), front * close * ink(q.x - 0.0035, w) * step(1.03, p.y));
            vec2 pk = abs(q - vec2(0.077, 1.245)) - vec2(0.036, 0.042);
            float pocket = max(pk.x, pk.y);
            c *= 1.0 - front * close * (0.38 * ink(abs(pocket) - 0.0018, w) + 0.30 * ink(abs(p.y - 1.268) - 0.0018, w) * step(pocket, 0.0));
            vec2 tape = abs(p.xy - vec2(0.077, 1.315)) - vec2(0.034, 0.009);
            c = mix(c, vec3(0.70, 0.67, 0.60), front * ink(max(tape.x, tape.y), w));
            float patch = length(p.xy - vec2(-0.077, 1.318)) - 0.021;
            c = mix(c, mix(vec3(0.60, 0.13, 0.04), vec3(0.03, 0.05, 0.12), step(p.y, 1.316)), front * ink(patch, w));
            float fold = noise(vec2(p.x * 9.0 + own.x * 30.0, p.y * 42.0));
            c *= 1.0 - 0.28 * smoothstep(0.5, 0.85, fold) * close * (1.0 - smoothstep(0.02, 0.14, abs(p.y - 1.06)));
        } else if (part < 1.5) {
            float patch = max(abs(p.y - 1.275) - 0.022, abs(p.z) - 0.030);
            float stripes = step(0.5, fract((p.y - 1.253) / 0.0147 * 0.5));
            c = mix(c, mix(vec3(0.66, 0.63, 0.58), vec3(0.55, 0.10, 0.05), stripes), ink(patch, w) * step(0.0, p.x));
            c *= 1.0 - 0.30 * smoothstep(0.55, 0.8, noise(vec2(p.z * 18.0, p.y * 55.0 + own.y * 9.0))) * close * (1.0 - smoothstep(0.02, 0.09, abs(p.y - 1.13)));
        } else {
            vec2 kn = vec2(abs(q.x - 0.092) - 0.040, abs(p.y - 0.50) - 0.065);
            float knee = max(kn.x, kn.y);
            c *= 1.0 - front * (0.26 * ink(knee, w) + close * 0.25 * ink(abs(knee) - 0.0018, w));
            c *= 1.0 - 0.22 * ink(0.016 - abs(p.z), w) * step(0.092, q.x);
            c *= 1.0 - 0.28 * smoothstep(0.55, 0.85, noise(vec2(p.x * 12.0, p.y * 40.0 + own.x * 9.0))) * close * (1.0 - smoothstep(0.03, 0.12, min(abs(p.y - 0.42), abs(p.y - 0.19))));
        }
        c *= 0.88 + 0.22 * noise(p.xy * 30.0 + p.z * 21.0);
    }
    float lamp = 0.0, visor = 0.0;
    if (suit > 0.5) {
        visor = kind == VISOR ? 1.0 : 0.0;
        lamp = kind == LAMP ? 1.0 : 0.0;
        if (kind == PLAIN) {
            // pleats at the knees and the elbows, a seam down each sleeve and leg
            float pleat = part > 1.5 && part < 2.5 ? 1.0 - smoothstep(0.03, 0.07, abs(p.y - 0.50)) : part > 0.5 && part < 1.5 ? 1.0 - smoothstep(0.04, 0.08, abs(p.y - 1.08)) : 0.0;
            c *= 1.0 - 0.42 * pleat * close * smoothstep(0.35, 0.65, abs(fract(p.y / 0.026) - 0.5) * 2.0);
            if (part > 0.5 && part < 2.5) c *= 1.0 - 0.25 * close * ink(abs(p.z) - 0.0025, w);
            c *= 0.86 + 0.2 * noise(p.xy * 11.0 + p.z * 9.0 + own.x * 40.0);
        }
        // the plain's dust: boots and shins, the gloves, less further up
        float dust = (1.0 - smoothstep(0.05, 0.75, p.y + 0.14 * noise(p.xz * 17.0 + p.y * 9.0))) * 0.78;
        dust = max(dust, 0.45 * step(0.5, part) * step(part, 1.5) * (1.0 - smoothstep(0.76, 0.92, p.y)));
        c = mix(c, dust_colour * 0.8, dust);
        // nobody in it: the colour drains out of the bands, the white is dull with dust, the visor is dark
        c = mix(c, vec3(dot(c, vec3(0.3, 0.55, 0.15))) * vec3(0.50, 0.43, 0.38), limp);
        c = mix(c, mix(vec3(0.30, 0.16, 0.035), vec3(0.012), limp), visor);
        rough = mix(0.75, 0.10, visor);
        shine = 0.8 * visor * (1.0 - limp);
    }
    ALBEDO = c;
    ROUGHNESS = rough;
    METALLIC = shine;
    EMISSION = vec3(1.0, 0.93, 0.8) * lamp * (9.0 * night + 1.6) * (1.0 - limp) + vec3(1.0, 0.72, 0.42) * visor * 0.22 * night * (1.0 - limp)
        + c * vec3(1.0, 0.84, 0.64) * (1.0 - suit) * night * 1.1 * step(room, -0.001) * (1.0 - studio);   // indoors: the room's lights are on them
    if (room > -0.001) {   // lamps over their heads, and what the walls give back; nothing from outside
        vec3 n = (INV_VIEW_MATRIX * vec4(normalize(NORMAL), 0.0)).xyz, eye = INV_VIEW_MATRIX[2].xyz;
        float falls = 0.42 + 0.40 * max(0.0, n.y) + 0.30 * max(0.0, dot(n, normalize(eye + vec3(0.0, 0.6, 0.0))));
        EMISSION = c * room_warm * falls * room + c * (room_dark.x * 0.9 * (1.0 - night) + vec3(0.55, 0.70, 1.0) * room_dark.y * 1.3 * night);
        ALBEDO = vec3(0.0); SPECULAR = 0.0; AO = 0.0; AO_LIGHT_AFFECT = 1.0;
    }
}
