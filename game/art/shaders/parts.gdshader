// The model parts (M1 view): one material per part of a kind, drawn as a MultiMesh (BuildingLayer, CrewLayer).
// Colour: the part's own colour, or its mesh's vertex colours (sRGB; alpha = surface: 0 matte, 0.12 a screen, 0.25 soil, 0.5 glass, 1 painted metal).
// The instance's custom data carries the building's state: r its lights (power, and people awake inside), g the body's brightness (off, worn),
// (plus twice its number among its kind, stencilled on its hull), b warms it toward the cut colour (a part of it got less than it asked), a the level its ground was made to (m).
// Free pass 12-22: panel seams, dust, streaks and soil are worked out here from the model's own metres, so every building gets them for no
// mesh and no texture; the night's light (windows, lit rooms, the glow up the walls) is emission, so 1000 colonists' homes cost no lights.
shader_type spatial;
render_mode cull_back;

global uniform float night;          // 0 by day, 1 at night (WorldLayer)
global uniform float clock;          // seconds of view time; stands still while the game is paused (GameSession)

uniform vec4 base_colour : source_color = vec4(1.0);
uniform float vertex_colour = 0.0;   // 1: take the mesh's vertex colours
uniform float surface = 0.7;         // for a part without vertex colours
uniform float window = 0.0;          // 1: a window, lit by the instance's custom.r
uniform float lamp = 0.0;            // 1: a lamp in its own colour, on while the building runs
uniform float inside = 0.0;          // 1: a floor or furniture: lit by the room's own lights at night
uniform float stateful = 1.0;        // 0: drawn with no custom data (crates, ships): always on
uniform float loose = 0.0;           // 1: a part that moves (BuildingLayer.Move): its dirt sticks to it, not to the place it passes
uniform float hot = 0.0;             // 1: glows with its own heat, custom.r, and is a dark crust when cold
uniform float hoisted = 0.0;         // SITE: comes last, once what carries it stands
uniform vec3 glow_colour : source_color = vec3(1.0, 0.74, 0.44);
uniform float glow_energy = 5.0;
uniform float body = 0.0;            // 1: tints with the building's state
uniform vec4 stencil = vec4(0.0);    // a hull's number: half its width, half its depth, its wall's middle height, the wall number's height (0: none)
#ifdef SITE
// A building going up (or coming down): BuildingLayer swaps this in for the kinds of it that stand on a site, so what is finished never pays
// for it. Nothing is stretched: the model stands at its real size from the first bolt, and this decides which of it is there yet. The first
// half of the work puts up its frame, ribs and stringers on the lines the panels will meet at, from one end to the other; the second half
// closes it panel by panel behind that; its lights and its number come last. custom.b is how far it is, 0 to 1.
const float BAY = 1.2;               // a rib every so many metres
const float FRAMED = 0.5, CLOSED = 0.95, LIT = 0.96;
uniform mat4 part_at = mat4(1.0);    // the part in its model
uniform vec4 span = vec4(1.0, 0.0, 0.0, 10.0);   // the way the work goes along the model, and how many metres of it there are
uniform float span_from = 0.0;       // where it starts
uniform float tall = 3.0;            // its height, m
uniform vec3 old = vec3(0.0);        // an upgrade: half the size and the height of what stands there already
uniform float pad = 0.0;             // 2: the surveyor's stakes and strings, gone once the frame is up
varying flat float built;
varying vec3 bpos;
varying vec3 bnrm;
#endif
uniform float detail = 1.0;          // panel seams and dust
uniform vec3 cut_colour : source_color = vec3(1.0, 0.45, 0.15);
uniform vec3 dust_colour : source_color = vec3(0.66, 0.47, 0.36);

varying vec3 tint;
varying float vsurface;
varying vec3 vcol;
varying float lit;
varying float running;
varying vec3 mpos;
varying vec3 mnrm;
varying float height;
varying vec3 wpos;
varying vec3 wnrm;
varying vec2 fuv;                    // the place on its face, metres from the middle, and the face's half size (MeshMerge.Faces)
varying flat vec2 fhalf;
varying flat float seed;
varying flat float number;

vec3 to_linear(vec3 c) {
    return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c));
}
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

// a 3 by 5 stencil digit, bit 0 its top left; q runs 0..1 right and down
const int DIGITS[10] = int[10](31599, 29850, 29671, 31207, 18925, 31183, 31695, 18727, 31727, 31215);
float digit(vec2 q, int n) {
    if (q.x < 0.0 || q.y < 0.0 || q.x >= 1.0 || q.y >= 1.0) return 0.0;
    ivec2 c = ivec2(q * vec2(3.0, 5.0));
    return float((DIGITS[n] >> (c.x + 3 * c.y)) & 1);
}
float two_digits(vec2 q, float n) {   // q: 0..1 over both, right and down
    int v = int(n + 0.5) % 100;
    return max(digit(vec2(q.x / 0.44, q.y), v / 10), digit(vec2((q.x - 0.56) / 0.44, q.y), v % 10));
}

void vertex() {
    number = floor(INSTANCE_CUSTOM.g * 0.5) * stateful;
    float bright = INSTANCE_CUSTOM.g - 2.0 * number;
    lit = mix(1.0, INSTANCE_CUSTOM.r, stateful);
    running = mix(1.0, step(0.9, bright), stateful);
    vcol = vertex_colour > 0.5 ? to_linear(COLOR.rgb) : base_colour.rgb;
    vsurface = vertex_colour > 0.5 ? COLOR.a : surface;
    tint = body > 0.5 ? mix(vec3(bright), cut_colour * bright, INSTANCE_CUSTOM.b) : vec3(1.0);
    seed = loose > 0.5 ? hash(vec2(number * 1.7 + 3.0, 5.0)) : hash(floor(MODEL_MATRIX[3].xz * 3.0));
#ifdef SITE
    built = INSTANCE_CUSTOM.b;
    tint = vec3(1.0);
    lit = smoothstep(LIT, 1.0, built) * (1.0 - hot);
    running = 0.0;
    bpos = (part_at * vec4(VERTEX, 1.0)).xyz;
    bnrm = mat3(part_at) * NORMAL;
    if (old.y > 0.0) VERTEX += NORMAL * 0.04;       // new sheets go over the old ones
    // with panels still missing one sees what lies back to back in there, two sheets in one plane: each colour of them stands out a millimetre or so of its own
    VERTEX += NORMAL * (0.001 + 0.005 * hash(vcol.rg * 37.0 + vcol.b * 11.0));
#endif
    fuv = UV;
    fhalf = UV2;
    mpos = VERTEX;
    mnrm = NORMAL;
    wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    wnrm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
    height = mix(loose > 0.5 ? VERTEX.y : wpos.y, wpos.y - INSTANCE_CUSTOM.a, stateful);
}

// what a display shows: a header, then a graph, a row of bars, a plan or a table, by the screen's own number. p: the place on it, metres from
// the middle, h: its half size, w: a pixel
vec3 screen(vec2 p, vec2 h, float own, float w) {
    vec2 q = p + h;                       // from the lower left corner
    vec3 bg = vec3(0.010, 0.030, 0.040), cyan = vec3(0.10, 0.62, 0.72), amber = vec3(0.95, 0.42, 0.07), dim = vec3(0.03, 0.13, 0.16);
    float fine = 1.0 - smoothstep(0.006, 0.018, w);
    vec3 c = bg;
    float top = 2.0 * h.y - q.y;
    float what = floor(fract(own * 7.13) * 4.0), t = floor(clock * 1.5);
    vec2 grid = abs(fract(q / 0.05) - 0.5) * 0.05;
    if (what < 2.5) c = mix(c, dim, (1.0 - smoothstep(0.0, max(w, 0.0015), 0.025 - max(grid.x, grid.y))) * 0.6 * fine);
    if (what < 0.5) {                     // a graph crawling along
        float y = 2.0 * h.y * (0.30 + 0.34 * noise(vec2(q.x * 16.0 + clock * 0.12, own * 40.0)));
        c = mix(c, cyan * 0.22, step(q.y, y));
        c = mix(c, cyan * 1.3, 1.0 - smoothstep(0.003, 0.003 + w, abs(q.y - y)));
        float y2 = 2.0 * h.y * (0.18 + 0.2 * noise(vec2(q.x * 9.0 + clock * 0.12, own * 90.0)));
        c = mix(c, amber, 1.0 - smoothstep(0.002, 0.002 + w, abs(q.y - y2)));
    } else if (what < 1.5) {              // bars
        float n = floor(q.x / 0.035);
        float y = 2.0 * h.y * (0.12 + 0.62 * hash(vec2(n, floor(own * 99.0))) + 0.03 * hash(vec2(n, t)));
        float bar = step(abs(fract(q.x / 0.035) - 0.5), 0.33) * step(q.y, y) * step(0.015, q.y);
        c = mix(c, hash(vec2(n, own)) > 0.8 ? amber : cyan, bar * 0.85);
    } else if (what < 2.5) {              // the base's plan, one room blinking
        vec2 r = abs(fract(q / vec2(0.13, 0.10) + 0.2) - 0.5) - vec2(0.36, 0.32);
        vec2 id = floor(q / vec2(0.13, 0.10) + 0.2);
        float there = step(0.4, hash(id + own * 31.0)), rim = max(r.x, r.y);
        c = mix(c, cyan * 0.18, there * step(rim, 0.0));
        c = mix(c, hash(id + own * 7.0) > 0.86 ? amber * (0.4 + 0.6 * step(0.5, fract(clock * 0.7))) : cyan, there * step(abs(rim + 0.02), 0.022));
    } else {                              // lines of text
        vec2 l = vec2(q.x / 0.011, q.y / 0.026);
        float len = 0.35 + 0.6 * hash(vec2(floor(l.y), floor(own * 50.0)));
        float word = step(0.28, hash(vec2(floor(l.x), floor(l.y) + own * 60.0))) * step(0.3, fract(l.y)) * step(fract(l.y), 0.8) * step(q.x, 2.0 * h.x * len) * step(0.012, q.x);
        c = mix(c, hash(vec2(floor(l.y), own)) > 0.85 ? amber : cyan * 0.8, word * mix(0.45, 0.9, fine));
    }
    c = mix(c, cyan * 0.30, step(top, 0.026));
    c = mix(c, vec3(0.7, 0.9, 0.95), step(top, 0.018) * step(0.009, top) * step(q.x, 0.4 * h.x + 0.02) * step(0.01, q.x));
    return c;
}

void fragment() {
    vec3 c = vcol;
    float glass = clamp(1.0 - abs(vsurface - 0.5) * 6.0, 0.0, 1.0);     // 1 at 0.5
    float soil = clamp(1.0 - abs(vsurface - 0.25) * 12.0, 0.0, 1.0);    // 1 at 0.25
    float metal = smoothstep(0.6, 1.0, vsurface);
    float rough = mix(mix(0.92, 0.5, metal), 0.14, glass);
    vec3 n = normalize(wnrm);
    float up = clamp(n.y, 0.0, 1.0);
    vec3 dpos = loose > 0.5 ? mpos + vec3(seed * 40.0) : wpos;   // where its dirt is worked out
    float mpp = length(fwidth(wpos));   // metres a pixel: the fine detail fades before it can shimmer

#ifdef SITE
    bool bare = false;               // the frame, before its panel is on
    float fresh = 0.0;
    if (pad > 1.5) { if (built > FRAMED * 0.6) discard; }

    else {
        vec3 bn = abs(normalize(bnrm)), cell = (floor((bpos - 0.02 * bnrm) / BAY) + 0.5) * BAY;
        float order = 0.74 * clamp((dot(cell, span.xyz) - span_from) / span.w, 0.0, 1.0) + 0.16 * clamp(cell.y / tall, 0.0, 1.0) + 0.10 * hash(cell.xz + cell.y * 3.1);
        if (hoisted > 0.5) order = 0.94;                       // a rotor is hoisted once its tower stands
        if (soil > 0.5) order = 0.55 + 0.45 * order;           // earth goes on over a closed shell
        float closed = (built - FRAMED) / (CLOSED - FRAMED) - order;
        fresh = 1.0 - smoothstep(0.02, 0.10, closed);
        vec2 size = abs(fhalf);
        bool flat_ = fhalf.y > 0.0, sized = size.x + size.y > 0.0005;
        if (inside > 0.5 && old.y > 0.0 && abs(bpos.x) < old.x && abs(bpos.z) < old.z && bpos.y < old.y) discard;   // the room below is still in use
        if (closed < 0.0) {
            if (built / FRAMED < order + 0.02 || soil > 0.5 || window + lamp > 0.5 || glass > 0.5) discard;
            vec2 q = bn.y > max(bn.x, bn.z) ? bpos.xz : bn.x > bn.z ? bpos.zy : bpos.xy;
            vec2 to = (0.5 - abs(fract(q / BAY) - 0.5)) * BAY;
            float wide = max(0.06, 0.75 * mpp);
            bool rib = min(to.x, to.y) < wide;
            if (flat_ && min(size.x, size.y) > 0.35) { vec2 d = size - abs(fuv); rib = rib || min(d.x, d.y) < wide * 1.5; }
            if (sized && fhalf.x < 0.0 && size.x < 0.95) rib = size.y > 0.3 && (size.x < 0.4 || size.y > 2.0 * size.x) && inside < 0.5;   // a pipe is there or it is not; a tank comes later
            if (sized && fhalf.y < 0.0 && size.x > 0.01 && size.x < 0.5) rib = false;              // and so does its lid
            if (sized && !flat_ && fhalf.x > 0.0 && size.x < 0.01) rib = true;                     // the bevel between two sheets is a beam
            if (flat_ && min(size.x, size.y) < 0.13) rib = max(size.x, size.y) > 0.5 && inside < 0.5;   // legs, rails and masts are frame already
            if (fhalf.x < 0.0 && size.y < 0.13 && size.x > 0.05 && size.x < 1.2) rib = false;      // a collar comes with the pipe it goes round
            else if (sized && flat_ && max(size.x, size.y) < 0.8 || inside > 0.5 && min(size.x, size.y) < 1.2) rib = false;   // its fittings come with the panels
            if (!rib) discard;
            bare = true;
        } else if (!FRONT_FACING && sized && !flat_ && size.x > 0.01) discard;   // an end cap often lies against another sheet
    }
#endif
    bool display = abs(vsurface - 0.12) < 0.03;
    if (display) {
        // only the face of it is glass: the edges stay dark
        bool face = min(abs(fhalf.x), abs(fhalf.y)) > 0.012;
        vec3 mn = abs(mnrm);
        c = face ? screen(fuv, abs(fhalf), floor(fract(vcol.r * 91.7 + seed) * 64.0) / 64.0, mpp) : vec3(0.01);
        rough = 0.25;
    } else if (soil > 0.5) {
        // a bank or a cap of regolith: the plain's own dust piled up, with clods and a loose, uneven top
        vec2 q = dpos.xz + dpos.y * vec2(0.8, 1.2);   // one mapping over crown and slope, so no line shows between them
        float a = noise(q * 0.35 + 3.0), b = noise(q * 1.7 + 9.0), d = noise(q * 6.5) * (1.0 - smoothstep(0.05, 0.25, mpp));
        c = mix(c, vec3(dot(c, vec3(0.3, 0.55, 0.15))) * vec3(1.5, 0.86, 0.55), 0.6);
        c *= vec3(0.98, 0.84, 0.74);
        c *= 0.62 + 0.42 * a + 0.28 * b + 0.22 * d;
        float clod = smoothstep(0.62, 0.9, noise(q * 3.1 + 40.0)) * (1.0 - smoothstep(0.06, 0.3, mpp));
        c *= 1.0 - 0.3 * clod;
        rough = 1.0;
        float h = 0.14 * b + 0.05 * d + 0.03 * noise(q * 17.0) * (1.0 - smoothstep(0.01, 0.06, mpp));
        vec3 px = dFdx(VERTEX), py = dFdy(VERTEX);
        vec3 r1 = cross(py, NORMAL), r2 = cross(NORMAL, px);
        float det = dot(px, r1);
        NORMAL = normalize(abs(det) * NORMAL - sign(det) * (dFdx(h) * r1 + dFdy(h) * r2));
    } else if (detail > 0.5) {
        // panels: a grid on the face the surface looks at, each sheet a shade of its own, a dark seam with a lit lip. A face whose size is
        // known takes whole sheets, edge to edge; a leg, a pipe or a blade is too small for any
        vec3 an = abs(mnrm);
        vec2 q = an.y > max(an.x, an.z) ? mpos.xz : an.x > an.z ? mpos.zy : mpos.xy;
        vec2 fsize = abs(fhalf);
        bool known = fsize.x + fsize.y > 0.0005;
        bool plain = known && fhalf.y > 0.0;             // a flat face or a cylinder's side, not a bevel or a cap
        vec2 sheetm = vec2(1.9, 1.15);
        vec2 g = q / sheetm + vec2(0.0, 0.31);
        float big = 1.0;
        if (known) {
            big = plain ? smoothstep(0.35, 0.6, min(fsize.x, fsize.y)) : 0.0;
            vec2 count = max(vec2(1.0), round(2.0 * fsize / sheetm));
            sheetm = 2.0 * fsize / count;
            g = (fuv + fsize) / max(sheetm, vec2(0.001));
        } else {
            g.x += 0.5 * mod(floor(g.y), 2.0) * step(an.y, 0.7);
        }
        vec2 cell = floor(g), f = abs(fract(g) - 0.5);
        vec2 edge = (0.5 - f) * sheetm;
        float e = min(edge.x, edge.y);
        float w = max(0.014, 0.7 * mpp);
        float near = 1.0 - smoothstep(0.08, 0.2, mpp);
        float seam = (1.0 - smoothstep(w * 0.5, w * 1.5, e)) * min(1.0, 0.03 / mpp) * near * big;
        float hard = (1.0 - glass) * (0.35 + 0.65 * metal);
        float weather = hard * (1.0 - inside);           // the outdoors gets at the hull, never at the furniture
        float sheet = hash(cell + floor(seed * 91.0) + fsize * 7.0);
        c *= 1.0 + (sheet - 0.5) * 0.16 * hard * big;
        c *= 1.0 - 0.55 * seam * hard;
        // rivets beside the seams, close in
        if (mpp < 0.012) {
            vec2 rv = fract(q / 0.16) - 0.5;
            float dot_ = (1.0 - smoothstep(0.05, 0.09, length(rv))) * step(0.03, e) * (1.0 - step(0.11, e)) * big;
            c *= 1.0 - 0.28 * dot_ * hard;
        }
        // the face's own edges: a frame bolted round a big one, plates on its corners, the paint worn through to primer and rust along every edge
        float worn = 0.0;
        if (known) {
            vec2 d = mix(vec2(1e3), fsize - abs(fuv), step(vec2(0.0), fhalf));
            float rim = min(d.x, d.y);
            float grand = plain ? smoothstep(0.7, 0.95, min(fsize.x, fsize.y)) : 0.0;
            float px1 = max(0.012, 0.7 * mpp);
            float frame = 1.0 - smoothstep(0.13, 0.13 + px1, rim);
            vec2 cr = d - vec2(0.42);
            float plate = 1.0 - smoothstep(0.0, px1, max(max(cr.x, cr.y), (d.x + d.y) - 0.62));
            float line = max((1.0 - smoothstep(px1 * 0.4, px1 * 1.4, abs(rim - 0.13))) * (1.0 - plate),
                             (1.0 - smoothstep(px1 * 0.4, px1 * 1.4, abs(max(max(cr.x, cr.y), (d.x + d.y) - 0.62)))));
            c = mix(c, c * vec3(0.80, 0.79, 0.78), max(frame, plate) * grand * hard);
            c *= 1.0 - 0.6 * line * grand * hard * near * min(1.0, 0.03 / mpp);
            float bolt = 1.0 - smoothstep(0.022, 0.022 + px1, length(d - vec2(0.17)));
            c = mix(c, vec3(0.10, 0.09, 0.085), 0.8 * bolt * grand * hard * near);
            // wear: ragged, more of it on a bevel, on the corners and low down
            float ragged = noise(q * 7.0 + seed * 31.0) * 0.6 + noise(q * 23.0 + seed * 7.0) * 0.4;
            float reach = fsize.x > 0.01 ? 0.055 : 1.0;   // all of a bevel is edge
            float at_edge = 1.0 - smoothstep(0.0, reach, rim);
            worn = smoothstep(0.60, 0.72, ragged * 0.75 + 0.42 * at_edge - 0.16) * step(0.001, at_edge) * near;
            if (plain) worn *= smoothstep(0.10, 0.45, min(fsize.x, fsize.y));   // on a rail or a kerb it would be all there is
            // rust runs down from the top edge and from the seams
            float from_top = fuv.y > 0.0 && plain ? max(d.y, 0.0) : 1e3;   // seen edge-on, a pixel can lie past the edge: exp() of that burnt a white spot
            float run = smoothstep(0.62, 0.9, noise(vec2(q.x * 9.0 + seed * 50.0, 3.0))) * exp(-from_top * 1.6) * (1.0 - up) * big;
            c = mix(c, vec3(0.20, 0.085, 0.04), 0.5 * run * weather);
            c = mix(c, mix(vec3(0.055, 0.045, 0.042), vec3(0.21, 0.085, 0.035), noise(q * 11.0 + 5.0)), 0.85 * worn * weather);
            rough = mix(rough, 0.85, worn * weather);
        }
        // what years of dust do to paint: nothing stays clean white
        float grime = noise(q * 0.8 + seed * 23.0) * 0.6 + noise(q * 2.9 + seed * 5.0) * 0.4;
        c *= mix(1.0, 0.66 + 0.32 * grime, weather);
        rough = mix(rough, rough + (sheet - 0.5) * 0.25, hard);
        if (stencil.w > 0.0 && number > 0.5
#ifdef SITE
            && built > LIT
#endif
        ) {
            float ink = 0.0;
            if (mnrm.y > 0.75) {          // big on the roof, read from the south
                float hh = min(1.7, stencil.y * 0.7);
                ink = two_digits((mpos.xz - vec2(-stencil.x * 0.62, stencil.y * 0.12 - hh * 0.5)) / vec2(hh * 0.95, hh), number);
            } else if (abs(mnrm.z) > 0.8 && height > 0.3) {   // and on both long walls
                float sx = mnrm.z > 0.0 ? mpos.x : -mpos.x;
                ink = two_digits(vec2(sx - stencil.x * 0.42, stencil.z + stencil.w * 0.5 - mpos.y) / vec2(stencil.w * 0.95, stencil.w), number);
            }
            ink *= 0.55 + 0.45 * smoothstep(0.25, 0.5, noise(q * 5.0 + 60.0));   // worn paint
            c = mix(c, vec3(0.035, 0.045, 0.06), 0.82 * ink);
        }
        // the dust: it lies on what faces up, is thrown against the foot of the walls, and runs down them in streaks
        float broad = noise(dpos.xz * 0.6 + seed * 40.0), fine = noise(q * 3.7 + seed * 17.0);
        float lie = up * smoothstep(0.35, 0.9, 0.6 * broad + 0.4 * fine) * mix(0.55, 0.3, glass) * mix(0.25, 1.0, smoothstep(0.15, 0.6, height));
        float foot = (1.0 - smoothstep(0.1, 1.3 + 0.8 * broad, height)) * (0.20 + 0.36 * fine) * (1.0 - 0.7 * up);   // against walls: a deck is walked and swept
        float streak = (1.0 - up) * smoothstep(0.62, 0.95, noise(vec2((q.x + seed * 9.0) * 4.5, q.y * 0.35))) * 0.2;
        float dust = clamp(lie + foot + streak, 0.0, 0.8) * mix(1.0, 0.35, glass) * (1.0 - inside);
        dust *= mix(0.55, 1.0, max(metal, smoothstep(0.015, 0.06, dot(c, vec3(0.33)))));   // rubber sheds it
        c = mix(c, dust_colour * (0.55 + 0.6 * dot(c, vec3(0.33))), dust);
        rough = mix(rough, 0.95, dust);
    }

#ifdef SITE
    if (bare) { c = vec3(0.36, 0.33, 0.29) * (0.75 + 0.5 * noise(bpos.xz * 2.0 + bpos.y)); rough = 0.6; metal = 0.8; glass = 0.0; }
    else if (soil < 0.5) {
        if (!FRONT_FACING) { c = vec3(0.20, 0.185, 0.165); rough = 0.95; metal = 0.0; }              // the back of a sheet: insulation
        else c = mix(c, vec3(0.30, 0.34, 0.27), 0.7 * fresh * (1.0 - min(1.0, window + lamp + glass)));          // new sheets still wear their primer
    }
#endif
    if (!display) c *= tint;
    float heat = 0.0;
    if (hot > 0.5) {                 // melt: a crust forms, drifts and breaks on it; without heat it is slag
        float skin = noise(mpos.xz * 9.0 + mpos.y * 7.0 + vec2(clock * 0.25, seed * 30.0)) * 0.6 + noise(mpos.xz * 23.0 - vec2(0.0, clock * 0.4)) * 0.4;
        heat = clamp(lit * (0.72 + 0.5 * skin) * (0.94 + 0.06 * sin(clock * 9.0 + seed * 40.0)), 0.0, 1.0);
        c = mix(vec3(0.045, 0.04, 0.038), vcol, heat);
        rough = 0.8;
    }
    ALBEDO = c;
    ROUGHNESS = clamp(rough, 0.05, 1.0);
    METALLIC = mix(0.0, 0.25, metal) * (1.0 - soil) + 0.15 * glass;
    SPECULAR = 0.5;

    // ---- the light it makes
    vec3 warm = glow_colour;
    float on = lit * night;
    vec3 glow = warm * glow_energy * window * on * (0.75 + 0.5 * hash(floor(mpos.xz * 1.3) + seed));   // no two windows quite the same
    // a lamp shines in its own colour: a red beacon flashes, an amber one pulses, the rest burn steady
    float red = step(0.6, vcol.r) * step(vcol.g, 0.25), amber = step(0.6, vcol.r) * step(0.2, vcol.g) * step(vcol.g, 0.55) * step(vcol.b, 0.2);
    float t = clock + seed * 7.0;
    float beat = mix(1.0, 0.08 + 1.4 * smoothstep(0.86, 0.9, fract(t * 0.55)), red);
    beat = mix(beat, 0.45 + 0.55 * sin(t * 2.2), amber);
    glow += vcol * lamp * running * beat * mix(1.6, 7.0, night);
    // a room lit from its ceiling, seen with the roof off; and floodlit walls, brightest at the foot where the lamps stand
    glow += c * vec3(1.0, 0.84, 0.64) * inside * on * 2.6;
    glow += c * warm * (1.0 - inside) * (1.0 - window) * on * (1.0 - 0.75 * up) * (0.2 + 0.85 * exp(-max(height - 0.3, 0.0) * 0.55));
    if (display) glow = c * mix(1.0, 1.7, night) * step(0.05, lit);
    if (hot > 0.5) glow = mix(vec3(0.55, 0.02, 0.0), mix(vcol, vec3(1.0, 0.72, 0.30), heat * heat * 0.6), heat) * heat * heat * mix(4.5, 8.0, night);
    EMISSION = glow;
}
