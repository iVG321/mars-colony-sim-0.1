// The colonists (free pass 12-22): one figure mesh per part for everybody, its limbs swung here by where on the figure a vertex is, so 1000
// people walking cost what 1000 standing do. The instance's colour is the person's own (suit bands, coverall, skin); its custom data:
// r the walk's phase (radians, pi a step), g how much they walk (0 to 1), b at work (0 to 1; -1 asleep or dead: no movement at all; on to -2 a suit with nobody in it), a their own number (0 to 1).
shader_type spatial;

global uniform float night;
global uniform float clock;

uniform float hip = 0.9;        // the figure's joints (m)
uniform float shoulder = 1.33;
uniform float arm_x = 0.22;     // further out than this and above the thigh is an arm
uniform float person = 1.0;     // 1: this part takes the person's colour
uniform float lope = 0.0;       // 1: the long floating steps of a suit outside
uniform float helmet = 0.0;     // 1: the suit: its two helmet lamps burn at night
uniform float visor = 0.0;      // 1: the visor
uniform vec3 dust_colour : source_color = vec3(0.70, 0.46, 0.31);

varying vec3 vcol;
varying vec3 mpos;
varying float lamp;
varying float limp;

vec3 to_linear(vec3 c) {
    return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c));
}
void turn(inout vec3 p, inout vec3 n, vec2 at, float a) {   // about the x axis through (y, z) = at
    float c = cos(a), s = sin(a);
    vec2 q = p.yz - at;
    p.yz = at + vec2(c * q.x - s * q.y, s * q.x + c * q.y);
    n.yz = vec2(c * n.y - s * n.z, s * n.y + c * n.z);
}

void vertex() {
    float phase = INSTANCE_CUSTOM.r, walk = INSTANCE_CUSTOM.g, work = max(INSTANCE_CUSTOM.b, 0.0), who = INSTANCE_CUSTOM.a;
    vec3 v = VERTEX, n = NORMAL;
    mpos = v;
    lamp = helmet * step(1.655, v.y) * step(0.105, abs(v.x)) * step(v.y, 1.705);
    float side = v.x < 0.0 ? -1.0 : 1.0;
    float arm = smoothstep(arm_x - 0.03, arm_x + 0.01, abs(v.x)) * step(hip - 0.22, v.y) * step(-0.14, v.z) * step(v.y, shoulder + 0.13);
    float leg = step(v.y, hip) * (1.0 - step(0.5, arm));
    limp = clamp(-1.0 - INSTANCE_CUSTOM.b, 0.0, 1.0);
    float t = clock * (4.6 + 1.4 * who) + who * 40.0;
    if (leg > 0.5) {
        // the thigh swings from the hip; the shin folds as the leg comes forward
        float swing = sin(phase) * side, knee = max(0.0, cos(phase) * side);
        float fold = smoothstep(0.56, 0.44, v.y);
        turn(v, n, vec2(0.5, 0.0), mix(0.85, 1.05, lope) * knee * walk * fold);
        turn(v, n, vec2(hip, 0.0), -mix(0.45, 0.62, lope) * swing * walk);
    } else if (arm > 0.01) {
        float elbow = smoothstep(shoulder - 0.2, shoulder - 0.32, v.y);
        float swing = -sin(phase) * side * walk;
        // at work both hands are up in front, one busier than the other
        float busy = work * (0.10 * sin(t + side * 1.3) + 0.07 * sin(t * 2.3 + side));
        turn(v, n, vec2(shoulder - 0.26, 0.03), -(mix(0.25, 0.55, lope) * walk + 1.0 * work + 1.2 * busy) * elbow * arm);
        turn(v, n, vec2(shoulder, 0.0), -(0.45 * swing + 0.62 * work + busy) * arm);
    }
    // waiting: they look about, shift their weight, and now and then lift the left wrist to read it. Everybody in their own time
    float idle = (1.0 - walk) * (1.0 - work) * step(-0.5, INSTANCE_CUSTOM.b);
    if (idle > 0.01) {
        float own = clock * (0.8 + 0.4 * who) + who * 300.0;
        float read = smoothstep(0.93, 0.97, sin(own * 0.31)) * idle;
        float head = step(1.455, mpos.y) * step(abs(mpos.x), 0.19) * max(step(1.556, mpos.y), step(-0.152, mpos.z));   // not the pack's lid
        if (head > 0.5) {
            float look = (0.75 * smoothstep(-0.4, 0.4, sin(own * 0.43)) - 0.75 * smoothstep(-0.3, 0.3, sin(own * 0.27 + 2.0))) * (idle - read);
            float cl = cos(look), sl = sin(look);
            v.xz = vec2(cl * v.x + sl * v.z, cl * v.z - sl * v.x);
            n.xz = vec2(cl * n.x + sl * n.z, cl * n.z - sl * n.x);
            turn(v, n, vec2(1.47, 0.0), 0.35 * read);
        }
        if (arm > 0.01 && side > 0.0 && leg < 0.5) {
            turn(v, n, vec2(shoulder - 0.26, 0.03), -1.35 * read * smoothstep(shoulder - 0.2, shoulder - 0.32, mpos.y) * arm);
            turn(v, n, vec2(shoulder, 0.0), -0.5 * read * arm);
        }
        v.x += 0.03 * sin(own * 0.37 + 1.0) * smoothstep(0.1, hip, mpos.y) * idle;
    }
    // an empty suit hangs by its pack: the helmet nods, the arms dangle forward, the knees give
    if (limp > 0.01) {
        float head = step(1.455, mpos.y) * step(abs(mpos.x), 0.19) * max(step(1.556, mpos.y), step(-0.152, mpos.z));
        if (head > 0.5) turn(v, n, vec2(1.47, 0.02), 0.5 * limp);
        else if (leg > 0.5) {
            turn(v, n, vec2(0.5, 0.0), 0.55 * limp * smoothstep(0.56, 0.44, mpos.y));
            turn(v, n, vec2(hip, 0.0), -(0.26 + 0.06 * side) * limp);
        } else if (arm > 0.01) {
            turn(v, n, vec2(shoulder - 0.26, 0.03), -(0.35 + 0.1 * side) * limp * smoothstep(shoulder - 0.2, shoulder - 0.32, mpos.y) * arm);
            turn(v, n, vec2(shoulder, 0.0), -0.12 * limp * arm);
        }
    }
    // a lean into the job, a slow breath when they stand
    float upper = smoothstep(hip - 0.02, hip + 0.1, mpos.y) * (1.0 - leg);
    float lean = (0.16 + 0.05 * sin(t * 0.37)) * work + mix(0.05, 0.13, lope) * walk + 0.012 * sin(clock * 1.1 + who * 50.0) * (1.0 - walk) * step(-0.5, INSTANCE_CUSTOM.b);
    turn(v, n, vec2(hip, 0.0), lean * upper);
    VERTEX = v;
    NORMAL = n;
    // COLOR arrives as the mesh's colour times the instance's; a part that is not the person's own is drawn with a white instance colour
    vcol = to_linear(COLOR.rgb);
}

void fragment() {
    vec3 c = vcol;
    // the plain's dust: boots and shins, less further up
    float dust = helmet * (1.0 - smoothstep(0.05, 0.75, mpos.y)) * 0.7;
    c = mix(c, dust_colour * 0.8, dust);
    // nobody in it: the colour drains out of the bands, the white is dull with dust, the visor is dark
    c = mix(c, vec3(dot(c, vec3(0.3, 0.55, 0.15))) * vec3(0.50, 0.43, 0.38), limp * helmet);
    ALBEDO = mix(c, mix(vec3(0.24, 0.13, 0.03), vec3(0.012), limp), visor);
    ROUGHNESS = mix(0.75, 0.12, visor);
    METALLIC = 0.75 * visor * (1.0 - limp);
    EMISSION = vec3(1.0, 0.93, 0.8) * lamp * (9.0 * night + 1.6) * (1.0 - limp) + vec3(1.0, 0.72, 0.42) * visor * 0.22 * night * (1.0 - limp)
        + c * vec3(1.0, 0.84, 0.64) * (1.0 - helmet) * (1.0 - visor) * night * 1.1;   // indoors: the room's lights are on them
}
