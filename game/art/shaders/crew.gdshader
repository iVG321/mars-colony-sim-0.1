// The colonists: one figure mesh for everybody (Models.Crew.cs), its limbs swung here, so 1000 people walking cost what 1000 standing do.
// The mesh says what each vertex is (CUSTOM0: its colour, and in alpha what it is made of; UV2: the limb it hangs on and how firmly).
// The instance's colour is the person's own (suit bands, coverall); its custom data:
// r the walk's phase (radians, pi a step), g how much they walk (0 to 1; on to 2 they sit), b at work (0 to 1; -1 asleep or dead: no movement
// at all; on to -2 a suit with nobody in it), a their own number (0 to 1), which also picks their skin, hair and build.
shader_type spatial;

global uniform float night;
global uniform float clock;

uniform float hip = 0.9;        // the figure's joints (m)
uniform float shoulder = 1.33;
uniform float suit = 0.0;       // 1: a suit outside: long floating steps, helmet lamps, the plain's dust
uniform float far = 0.0;        // 1: the figure in few triangles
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
void turn(inout vec3 p, inout vec3 n, vec2 at, float a) {   // about the x axis through (y, z) = at
    float c = cos(a), s = sin(a);
    vec2 q = p.yz - at;
    p.yz = at + vec2(c * q.x - s * q.y, s * q.x + c * q.y);
    n.yz = vec2(c * n.y - s * n.z, s * n.y + c * n.z);
}

void vertex() {
    float phase = INSTANCE_CUSTOM.r, who = INSTANCE_CUSTOM.a, work = max(INSTANCE_CUSTOM.b, 0.0);
    float sit = clamp(INSTANCE_CUSTOM.g - 1.0, 0.0, 1.0), walk = INSTANCE_CUSTOM.g * step(INSTANCE_CUSTOM.g, 1.0);
    vec3 v = VERTEX, n = NORMAL;
    mpos = v;
    kind = floor(CUSTOM0.a * 255.0 / 32.0 + 0.5);
    part = UV2.x;
    own = fract(who * vec3(61.7, 23.3, 91.1) + vec3(0.13, 0.41, 0.77));
    skin = to_linear(skin_colour[int(own.x * float(skins))]);
    hair = to_linear(hair_colour[int(own.y * float(hairs))]);
    float hold = UV2.y;
    float arm = step(0.5, part) * step(part, 1.5) * hold, leg = step(1.5, part) * step(part, 2.5), head = step(2.5, part);
    float side = v.x < 0.0 ? -1.0 : 1.0;
    // everybody's hair is on the mesh: all but their own is folded away inside the head
    float style = style_of(own.z);
    if (kind == HAIR && abs(UV.x - (far > 0.5 && style <= hair_styles ? 1.0 : style)) > 0.5) v = vec3(0.0, 1.65, 0.0);
    // no two built quite the same
    float built = (1.0 - suit) * (own.y - 0.5);
    v.x *= 1.0 + (0.14 * built) * (1.0 - head) * smoothstep(0.85, 1.35, v.y);
    v.xz *= 1.0 - (0.10 * built) * (1.0 - head) * (1.0 - arm) * (1.0 - smoothstep(0.7, 1.15, v.y));

    limp = clamp(-1.0 - INSTANCE_CUSTOM.b, 0.0, 1.0);
    float t = clock * (4.6 + 1.4 * who) + who * 40.0;
    float forearm = smoothstep(shoulder - 0.2, shoulder - 0.32, v.y);
    if (leg > 0.5) {
        // the thigh swings from the hip; the shin folds as the leg comes forward
        float swing = sin(phase) * side, knee = max(0.0, cos(phase) * side);
        float fold = smoothstep(0.56, 0.44, v.y);
        turn(v, n, vec2(0.5, 0.0), (mix(0.85, 1.05, suit) * knee * walk + 1.5 * sit) * fold);
        turn(v, n, vec2(hip, 0.0), -mix(0.45, 0.62, suit) * swing * walk - 1.5 * sit);
    } else if (arm > 0.01) {
        float swing = -sin(phase) * side * walk;
        // at work both hands are up in front, one busier than the other
        float busy = work * (0.10 * sin(t + side * 1.3) + 0.07 * sin(t * 2.3 + side));
        turn(v, n, vec2(shoulder - 0.26, 0.03), -(mix(0.25, 0.55, suit) * walk + 1.0 * work + 1.2 * busy + 0.9 * sit * (1.0 - work)) * forearm * arm);
        turn(v, n, vec2(shoulder, 0.0), -(0.45 * swing + 0.62 * work + busy + 0.42 * sit * (1.0 - work)) * arm);
    }
    // waiting: they look about, shift their weight, and now and then lift the left wrist to read it. Everybody in their own time
    float idle = (1.0 - walk) * (1.0 - work) * step(-0.5, INSTANCE_CUSTOM.b);
    if (idle > 0.01) {
        float mine = clock * (0.8 + 0.4 * who) + who * 300.0;
        float read = smoothstep(0.93, 0.97, sin(mine * 0.31)) * idle * (1.0 - sit);
        if (head > 0.5) {
            float look = (0.75 * smoothstep(-0.4, 0.4, sin(mine * 0.43)) - 0.75 * smoothstep(-0.3, 0.3, sin(mine * 0.27 + 2.0))) * (idle - read);
            float cl = cos(look), sl = sin(look);
            v.xz = vec2(cl * v.x + sl * v.z, cl * v.z - sl * v.x);
            n.xz = vec2(cl * n.x + sl * n.z, cl * n.z - sl * n.x);
            turn(v, n, vec2(1.50, 0.0), 0.35 * read + 0.12 * sit);
        }
        if (arm > 0.01 && side > 0.0) {
            turn(v, n, vec2(shoulder - 0.26, 0.03), -1.35 * read * forearm * arm);
            turn(v, n, vec2(shoulder, 0.0), -0.5 * read * arm);
        }
        v.x += 0.03 * sin(mine * 0.37 + 1.0) * smoothstep(0.1, hip, mpos.y) * idle * (1.0 - sit);
    }
    // an empty suit hangs by its pack: the helmet nods, the arms dangle forward, the knees give
    if (limp > 0.01) {
        if (head > 0.5) turn(v, n, vec2(1.47, 0.02), 0.5 * limp);
        else if (leg > 0.5) {
            turn(v, n, vec2(0.5, 0.0), 0.55 * limp * smoothstep(0.56, 0.44, mpos.y));
            turn(v, n, vec2(hip, 0.0), -(0.26 + 0.06 * side) * limp);
        } else if (arm > 0.01) {
            turn(v, n, vec2(shoulder - 0.26, 0.03), -(0.35 + 0.1 * side) * limp * forearm * arm);
            turn(v, n, vec2(shoulder, 0.0), -0.12 * limp * arm);
        }
    }
    // a lean into the job, a slow breath when they stand
    float upper = smoothstep(hip - 0.02, hip + 0.1, mpos.y) * (1.0 - leg);
    upper = max(upper, max(arm, head));
    float lean = (0.16 + 0.05 * sin(t * 0.37)) * work + mix(0.05, 0.13, suit) * walk + 0.012 * sin(clock * 1.1 + who * 50.0) * (1.0 - walk) * step(-0.5, INSTANCE_CUSTOM.b);
    turn(v, n, vec2(hip, 0.0), lean * upper);
    v.y -= (hip - 0.53) * sit;   // down onto the seat (Models.Chair)
    VERTEX = v * (1.0 + (1.0 - suit) * 0.09 * (own.x - 0.5));   // tall ones and short ones
    NORMAL = n;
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
        float shut = step(0.985, fract(clock * 0.21 + own.x * 9.0));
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
        + c * vec3(1.0, 0.84, 0.64) * (1.0 - suit) * night * 1.1;   // indoors: the room's lights are on them
}
