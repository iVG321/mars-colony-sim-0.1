// The model parts (M1 view): one material per part of a kind, drawn as a MultiMesh (BuildingLayer, CrewLayer).
// Colour: the part's own colour, or its mesh's vertex colours (sRGB; alpha = surface: 0 matte, 0.12 a screen, 0.25 soil, 0.5 glass, 1 painted metal).
// The instance's custom data carries the building's state: r its lights (power, and people awake inside; plus twice its frost in twentieths, or past
// 20 of those how bright the first lights of a room that has just opened are: BuildingLayer.ColdOf), g the body's brightness (off, worn),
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
uniform float floodlit = 1.0;        // with no building behind it (stateful 0): how far the lamps round it burn (the crates on a pad: YardLights)
uniform float body = 0.0;            // 1: tints with the building's state
uniform vec4 stencil = vec4(0.0);    // a hull's number: half its width, half its depth, its wall's middle height, the wall number's height (0: none)
uniform vec3 hull = vec3(0.0);       // half a room's hull across and along, and its top: where its frost hangs from (0: it takes none)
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
uniform float roomlit = 0.0;         // 1: stands in a room with light of its own (ROOM), with no share in it but this
#ifdef ROOM
// A room with its roof off, cut open from where the camera looks (Models.Room.cs, data/inside.json): one mesh, hull and furniture. A wall sinks to
// its sill as it comes to face the camera; of the roof stays what hides no more than room_hides of the walls behind. All of it follows the view's
// direction alone, so nothing changes while one pans or zooms, and a building may stand at any angle. What is cut shows its dark section: the
// skins are hollow, and the inside of one is drawn as solid. The room takes no light from outside; its lamps are worked out below.
const float HULL = 0.0, GEAR = 1.0, LINER = 2.0, THINGS = 3.0, HUNG = 4.0, WHOLE = 5.0, LEAF = 6.0, FRAME = 7.0, YARD = 8.0;   // CUSTOM0.w, Models.Room.cs has the same
uniform vec3 room_half;              // half its length and depth, and how much its corners are cut
uniform vec2 room_up;                // where its walls end, where its roof is
uniform float room_west;              // the same for its west wall: the one with a lock's suitports stays as high as a suit
uniform float room_ways = 15.0;      // the sides whose hatch is a hole in the inner skin: 1 north, 2 east, 4 south, 8 west
uniform float room_step = 0.0;       // its door spots lie on steps this long (m), four bits of docked a side; 0: one in the middle of each side
uniform vec4 room_neck = vec4(1000.0, 1.0, 0.0, 0.0);   // w 1: a round vessel on its side; from x on it is y times narrower, its axis at z
uniform float room_floor = 0.0;      // how much higher than the first base's its deck lies (the sill's heights have it in them)
uniform float room_hides;
uniform vec4 room_rime = vec4(0.35, 0.3, 0.55, 0.8);   // frost inside a cold room: how far it reaches out over the deck, up the walls and out of the corners (m), and how thick it gets (data/room_opening.json)
uniform vec3 room_rime_colour = vec3(0.8);
uniform float room_fittings;         // 0: nothing hangs under the roof, for the roof that would hold it is cut away
uniform vec2 room_opens;             // sine of the camera's tilt: from here the last of the roof goes, to here
uniform vec2 room_turns;             // cosine between the way a wall looks and the way to the camera: from here it sinks, to here
uniform vec3 room_sill;              // the sill, the dark band's width, how high things at a cut wall may stand
uniform float room_line;             // how far the dark of a sunk wall's cut comes down its faces
uniform vec2 room_dark;              // what comes in through the windows, by day and at night
uniform sampler3D room_light : filter_linear, repeat_disable;
uniform vec3 room_from;
uniform vec3 room_size;
uniform vec3 lamp_a[3];
uniform vec3 lamp_b[3];
uniform vec3 lamp_colour[3];
uniform vec4 spot_at[8];             // and how far it reaches
uniform vec3 spot_colour[8];
uniform float room_bounce;
uniform vec4 room_shape;             // 0 a box whose roof leans in by y; 1 a barrel along x (z 0) or along z (z 1), its roof an arc y wide on either side (below 0: one flat arc of that radius); 2 a drum. w: its middle, along x
uniform vec3 room_section;           // what one sees where it is cut: the dark of a frame, or soil
uniform vec3 room_stripe;            // the stripe round its walls
uniform vec4 room_lane;              // where the deck is walked bare: the way's offset, how far it goes along and across, 1 a second one to the first base's galley
uniform float room_fill;             // what falls in from the side one looks in at, on what faces us
uniform vec2 room_dusty;             // where the dust comes in on people's boots (along x), and how much of it
varying flat vec4 tag;
varying flat vec3 look;              // to the camera, in the room's own frame
varying flat float docked;           // the sides something is docked at: 1 north, 2 east, 4 south, 8 west; then three bits a side: how wide a room (next_door)
#endif
uniform float detail = 1.0;          // panel seams and dust
uniform vec3 cut_colour : source_color = vec3(1.0, 0.45, 0.15);
uniform vec3 dust_colour : source_color = vec3(0.66, 0.47, 0.36);

#ifdef FADE
// A roof on its way off or on (View/Roofs.cs): a share of its pixels is left out, in an even pattern; below 0 it is what lies under one, and just those pixels of it are there.
instance uniform vec2 gone = vec2(0.0);   // how much of it, and how much of its shadow
bool faded(vec2 px, float share) { float at = fract(52.9829189 * fract(dot(floor(px), vec2(0.06711056, 0.00583715)))); return share < 0.0 ? at >= -share : at < share; }
#endif

varying vec3 tint;
varying float vsurface;
varying vec3 vcol;
varying flat vec3 life;              // x its lights; y how thick a cold room's frost is; z its hatches have just opened: its lights show by day too. In one, for ROOM has no varying to spare
#define lit life.x
#define frost life.y
#define opened life.z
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

// how much of a pane the ice covers: it lies thickest in the corners and melts from the middle outward
float iced_pane() {
    vec2 size = max(abs(fhalf), vec2(0.001));
    float corner = fhalf.x + fhalf.y > 0.0005 ? length(fuv / size) * 0.7071 : 0.6;
    float feather = noise(mat2(vec2(0.8, 0.6), vec2(-0.6, 0.8)) * fuv * vec2(34.0, 9.0) + seed * 40.0);
    return smoothstep(-0.10, 0.10, frost * 1.35 - 0.12 - (1.0 - corner) * 0.75 - 0.30 * feather) * step(0.001, frost);
}
// and of a hull: a white brim along the edge of its roof that hangs down over it in tongues, and patches further in
float iced_hull(vec3 half_, float up) {
    float a = noise(mpos.xz * 1.3 + seed * 30.0), b = noise(mpos.xz * 4.7 + mpos.y * 2.0 + seed * 11.0);
    float ragged = a * 0.65 + b * 0.35;
    vec2 in_ = half_.xy - abs(mpos.xz);
    float side = frost * (0.30 + 1.10 * ragged) - (half_.z - mpos.y);
    float top = max(frost * (0.45 + 1.70 * ragged) - min(in_.x, in_.y), (frost * 0.80 - ragged) * 1.5);
    return smoothstep(-0.07, 0.07, mix(side, top, smoothstep(0.30, 0.65, up))) * step(0.001, frost);
}

#ifdef ROOM
float sinks(vec2 way) { return mix(room_up.y + 0.2, way.x < -0.9 ? room_west : room_sill.x, smoothstep(room_turns.x, room_turns.y, dot(way, look.xz))); }
// a spot in the narrow part of a vessel, as if that were as wide as the rest: one rule cuts both
vec3 necked(vec3 p) { return room_neck.w > 0.5 && p.x > room_neck.x ? vec3(p.x, (p.y - room_neck.z) * room_neck.y + room_up.x, p.z * room_neck.y) : p; }
vec2 from_mid(vec2 p) { return p - vec2(room_shape.w, 0.0); }
vec2 side_of(vec2 q) { return vec2(q.x < 0.0 ? -1.0 : 1.0, q.y < 0.0 ? -1.0 : 1.0); }
// how far in from its skin a spot lies, at that height: along x, along z (a drum: the same both ways)
vec2 deep_in(vec2 p, float y) {
    vec2 q = from_mid(p), h = room_half.xy;
    float up_ = clamp((y - room_up.x) / (room_up.y - room_up.x), 0.0, 1.0);
    if (room_shape.x < 0.5) return h - abs(q) - room_shape.y * up_;
    float less = room_shape.y * (1.0 - sqrt(max(0.0, 1.0 - up_ * up_)));
    if (room_neck.w > 0.5 && y < room_up.x) { float down = (room_up.x - y) / room_shape.y; less = room_shape.y * (1.0 - sqrt(max(0.0, 1.0 - down * down))); }
    if (room_shape.y < 0.0) {          // one flat arc from wall to wall, of that radius
        float r = -room_shape.y, rise = max(y, room_up.x) - room_up.y + r;
        less = (room_shape.z > 0.5 ? h.x : h.y) - sqrt(max(0.0, r * r - rise * rise));
    }
    if (room_shape.x > 1.5) return vec2(h.x - less - length(q));
    return h - abs(q) - (room_shape.z > 0.5 ? vec2(less, 0.0) : vec2(0.0, less));
}
bool under_soil() { return room_half.z > 0.6; }   // walls as thick as that are banks of soil: no post at their corners, the cut goes straight across
// how high the wall at p stands; where two meet, as high as the higher one, so their post stands too
float wall_top(vec2 p) {
    p = from_mid(p);
    if (room_shape.x > 1.5) return sinks(p / max(length(p), 1e-3));
    const float by = 0.09;
    vec2 a = abs(p), way = vec2(p.x < 0.0 ? -1.0 : 1.0, p.y < 0.0 ? -1.0 : 1.0), run = room_half.xy - max(room_half.z, 0.22);
    float t = room_sill.x;
    if (a.x <= run.x + by && a.y > run.y) t = max(t, sinks(vec2(0.0, way.y)));
    if (a.y <= run.y + by && a.x > run.x) t = max(t, sinks(vec2(way.x, 0.0)));
    if (a.x >= run.x - by && a.y >= run.y - by && !under_soil()) t = max(t, sinks(way * 0.7071));
    return t;
}
// how much less than it may the roof at p hides of the walls behind it (m); below 0 it is cut away
float roof_left(vec2 p, float y) {
    float flat_ = max(length(look.xz), 1e-3);
    vec2 d = -look.xz / flat_;
    p = from_mid(p);
    vec2 behind = max(mix(p + room_half.xy, room_half.xy - p, step(vec2(0.0), d)), vec2(0.0)) / max(abs(d), vec2(1e-3));
    float run = min(behind.x, behind.y);
    if (room_shape.x > 1.5) { float b = dot(p, d); run = sqrt(max(0.0, b * b - dot(p, p) + room_half.x * room_half.x)) - b; }
    // a round roof comes down to its walls by itself: what counts is how far it reaches into the room
    return room_hides * (1.0 - smoothstep(room_opens.x, room_opens.y, look.y)) - run * look.y / flat_ + (room_shape.x > 0.5 ? 0.0 : y - room_up.y);
}
// on steps: which door spot of a side is a place along it nearest to (from its west or north end), and how far off that one's middle
float spot_at_wall(float along, float half_, out float off) {
    float n = max(1.0, floor(2.0 * half_ / room_step + 0.5)), at_ = clamp(floor(along / room_step + n * 0.5), 0.0, n - 1.0);
    off = along - (at_ + 0.5 - n * 0.5) * room_step;
    return at_;
}
bool in_hatch(vec2 p, float y, bool shut_counts, float wide) {
    if (y - room_floor > 2.06) return false;
    if (room_step > 0.5) {
        vec2 q = from_mid(p), out_ = abs(q) - room_half.xy;
        bool along_x = out_.x < out_.y;
        float off, at_ = spot_at_wall(along_x ? q.x : q.y, along_x ? room_half.x : room_half.y, off);
        float bit = (along_x ? (q.y < 0.0 ? 0.0 : 8.0) : (q.x > 0.0 ? 4.0 : 12.0)) + at_;
        return max(out_.x, out_.y) > -0.8 && abs(off) < wide && (!shut_counts || mod(floor(docked / exp2(bit)), 2.0) > 0.5);
    }
    float side = abs(p.x) < wide && abs(p.y) > 1.0 ? (p.y < 0.0 ? 1.0 : 4.0) : abs(p.y) < wide && abs(p.x - room_shape.w) > room_half.x - 1.0 ? (p.x > 0.0 ? 2.0 : 8.0) : 0.0;
    return side > 0.0 && (!shut_counts || mod(floor(docked / side), 2.0) > 0.5);
}
// is there another room, right against this one's wall? Its floor is no place for this one's bank of soil
bool next_door(vec2 p) {
    vec2 q = from_mid(p), out_ = abs(q) - room_half.xy;
    if (max(out_.x, out_.y) < -0.02) return false;
    bool along_x = out_.x < out_.y;
    float side = along_x ? (q.y < 0.0 ? 0.0 : 2.0) : (q.x > 0.0 ? 1.0 : 3.0);
    float wide = mod(floor(docked / (16.0 * exp2(3.0 * side))), 8.0);
    return wide > 0.5 && (wide > 6.5 || abs(along_x ? q.x : q.y) < 1.42 + 0.5 * wide);
}
// the room's own light on a spot of it: rgb what falls on it, and what of it glints back to the eye
vec3 lamplight(vec3 p, vec3 n, vec3 eye, float gloss, out vec3 glint) {
    vec4 seen = texture(room_light, (p + n * 0.09 - room_from) / room_size);
    vec3 got = vec3(0.0);
    glint = vec3(0.0);
    for (int i = 0; i < 3; i++) {
        vec3 along = lamp_b[i] - lamp_a[i];
        vec3 to = lamp_a[i] + along * clamp(dot(p - lamp_a[i], along) / dot(along, along), 0.0, 1.0) - p;
        float d2 = dot(to, to);
        to /= sqrt(d2);
        float falls = clamp((dot(n, to) + 0.18) / 1.18, 0.0, 1.0) / (0.55 + d2 * 0.55) * seen[i];
        got += lamp_colour[i] * falls;
        glint += lamp_colour[i] * pow(max(dot(n, normalize(to + eye)), 0.0), 46.0) * gloss * seen[i] / (0.6 + 0.4 * d2);
    }
    for (int i = 0; i < 8; i++) {
        vec3 to = spot_at[i].xyz - p;
        float d = length(to), near = max(0.0, 1.0 - d / max(spot_at[i].w, 1e-3));
        got += spot_colour[i] * near * near * (0.35 + 0.65 * max(0.0, dot(n, to / max(d, 1e-3))));
    }
    float open_ = 0.16 + 0.84 * (seen.a * seen.a * 0.6 + seen.a * 0.4);
    got += (lamp_colour[0] + lamp_colour[1] + lamp_colour[2]) * room_bounce * 0.22 * open_ * (0.82 + 0.18 * n.y) * vec3(1.0, 0.97, 0.94);
    got *= lit;
    glint *= lit;
    got += vec3(1.0, 0.90, 0.80) * room_fill * max(0.0, dot(n, eye)) * mix(0.35 + 0.65 * lit, 0.45 * lit, night);
    got += vec3(0.95, 0.78, 0.66) * room_dark.x * (1.0 - night) * open_ + vec3(0.55, 0.70, 1.0) * room_dark.y * night * open_;
    return got;
}
// what the room is made of, close up: worn deck plates, painted wall panels, everything else in its own colour with its edges worn
vec3 room_paint(vec3 c, float kind_, vec3 n, float mpp, inout float gloss) {
    float close_ = 1.0 - smoothstep(0.006, 0.02, mpp);
    if (abs(kind_ - 0.30) < 0.015) {                  // the deck
        vec2 q = mpos.xz, size = vec2(1.52, 1.10);
        vec2 g = q / size + vec2(0.5, 0.5);
        vec2 cell = floor(g), f = (0.5 - abs(fract(g) - 0.5)) * size;
        float e = min(f.x, f.y), w = max(0.009, 0.6 * mpp), own = hash(cell + 3.0);
        c *= 0.90 + 0.14 * own;
        // an inner line round each plate, where its frame is
        c *= 1.0 - 0.22 * (1.0 - smoothstep(0.004, 0.004 + max(0.004, mpp), abs(e - 0.07))) * min(1.0, 0.014 / mpp);
        // the tread: small raised bars, one way and the other
        vec2 t = q / 0.052; float odd = mod(floor(t.x) + floor(t.y), 2.0);
        vec2 tt = fract(t) - 0.5; tt = odd > 0.5 ? tt : tt.yx;
        float bar = (1.0 - smoothstep(0.10, 0.17, abs(tt.x))) * (1.0 - smoothstep(0.32, 0.42, abs(tt.y)));
        float tread = step(0.075, e);
        c *= 1.0 + (0.30 * bar - 0.09) * close_ * tread;
        // where people walk the paint is gone and the metal shines through; elsewhere it is scuffed here and there
        float lane = min(abs(q.y + room_lane.x) + max(0.0, abs(q.x) - room_lane.y), abs(q.x) + max(0.0, abs(q.y) - room_lane.z) * 0.5);
        if (room_lane.w > 0.5) lane = min(lane, length((q - vec2(-2.4, -1.25)) * vec2(0.45, 1.3)));
        float ragged = noise(q * 2.3 + 7.0) * 0.55 + noise(q * 9.0) * 0.45;
        float walked = exp(-lane * lane * 4.5) * smoothstep(0.25, 0.75, ragged + 0.18);
        c = mix(c, vec3(0.44, 0.45, 0.46) * (0.84 + 0.28 * noise(q * vec2(5.0, 40.0))), 0.55 * walked);
        gloss += 0.7 * walked;
        vec2 s = q * mat2(vec2(0.88, 0.47), vec2(-0.47, 0.88));
        float scratch = smoothstep(0.80, 0.92, noise(vec2(s.x * 2.0, s.y * 46.0))) * smoothstep(0.5, 0.8, noise(q * 1.7 + 20.0));
        c *= 1.0 + 0.30 * scratch * close_;
        c *= 1.0 - 0.18 * smoothstep(0.55, 0.85, noise(q * 1.3 + 40.0));   // stains
        // red dust off the boots, thick by the airlock, thinner along the way in
        float dusty = room_dusty.y * exp(-max(0.0, q.x - room_dusty.x) * 0.75) * (0.35 + 0.65 * noise(q * 5.0 + 3.0)) * exp(-q.y * q.y * 0.7);
        c = mix(c, vec3(0.30, 0.135, 0.065), clamp(dusty * 0.85, 0.0, 0.75));
        c = mix(c, vec3(0.045), 0.85 * (1.0 - smoothstep(w * 0.5, w * 1.6, e)) * min(1.0, 0.016 / mpp));
        c *= 1.0 + 0.22 * (1.0 - smoothstep(w * 0.5, w * 1.5, abs(e - 0.016))) * close_;
        float bolt = length(f - vec2(0.055));
        c = mix(c, vec3(0.05), (1.0 - smoothstep(0.012, 0.012 + max(0.004, mpp), bolt)) * close_);
        gloss += 0.35;
        return c;
    }
    if (abs(kind_ - 0.40) < 0.015) {                  // the walls
        vec3 an = abs(n);
        float u = room_shape.x > 1.5 ? atan(mpos.z, mpos.x) * room_half.x : an.x > an.z ? mpos.z : mpos.x, v = mpos.y - room_floor;
        bool ceiling_ = an.y > 0.8;
        if (ceiling_) { u = mpos.x; v = mpos.z * 0.9 + 3.0; }
        float wide = 0.98, g = u / wide + 0.5, id = floor(g), e = (0.5 - abs(fract(g) - 0.5)) * wide;
        float w = max(0.006, 0.6 * mpp), thin = min(1.0, 0.016 / mpp);
        c *= 0.90 + 0.14 * hash(vec2(id, 5.0 + floor(v / 0.98)));
        float rows = min(abs(v - 0.98), abs(v - 2.12));
        c = mix(c, c * vec3(0.66, 0.70, 0.73), step(v, 0.98) * float(!ceiling_));                       // the kick panels, darker
        c = mix(c, room_stripe, (1.0 - smoothstep(0.030, 0.030 + mpp, abs(v - 1.035))) * float(!ceiling_));
        float seam = max(1.0 - smoothstep(w * 0.5, w * 1.6, e), 1.0 - smoothstep(w * 0.5, w * 1.6, rows));
        c = mix(c, vec3(0.06), 0.75 * seam * thin);
        c *= 1.0 + 0.12 * (1.0 - smoothstep(w * 0.5, w * 1.5, abs(e - 0.014))) * close_;
        float bolt = length(vec2(e - 0.05, fract(v / 0.38) * 0.38 - 0.19));
        c = mix(c, vec3(0.16), 0.7 * (1.0 - smoothstep(0.009, 0.009 + max(0.004, mpp), bolt)) * close_);
        c *= 0.84 + 0.22 * noise(vec2(u, v) * 1.4 + 11.0);                                              // hands, shoulders, years
        c = mix(c, vec3(0.20, 0.14, 0.09), 0.20 * smoothstep(0.55, 0.9, noise(vec2(u * 6.0, v * 0.8 + 9.0))) * float(!ceiling_));
        c = mix(c, vec3(0.13, 0.10, 0.08), 0.45 * smoothstep(0.45, 0.05, v) * noise(vec2(u * 3.0, v * 4.0)) * float(!ceiling_));
        gloss += 0.10;
        return c;
    }
    // things: no two of a colour quite alike, a little worn along the edges, grubby low down
    vec2 half_ = abs(fhalf);
    c *= 0.90 + 0.20 * noise(mpos.xz * 2.1 + mpos.y * 3.0);
    if (fhalf.y > 0.0 && min(half_.x, half_.y) > 0.05) {
        vec2 d = half_ - abs(fuv);
        float rim = min(d.x, d.y), worn = (1.0 - smoothstep(0.004, 0.016 + mpp, rim)) * smoothstep(0.35, 0.7, noise(mpos.xy * 14.0 + mpos.z * 11.0));
        c = mix(c, c * 1.5 + 0.03, 0.45 * worn * close_);
        c *= 1.0 - 0.14 * smoothstep(0.55, 0.85, noise(fuv * 6.0 + half_ * 9.0));
    }
    return c;
}
#endif

void vertex() {
    number = floor(INSTANCE_CUSTOM.g * 0.5) * stateful;
    float bright = INSTANCE_CUSTOM.g - 2.0 * number;
    float steps = floor(INSTANCE_CUSTOM.r * 0.5 + 0.001) * stateful * (1.0 - hot);
    frost = steps > 20.5 ? 0.0 : steps / 20.0;
    opened = max(0.0, steps - 20.0) / 20.0;
    lit = mix(floodlit, INSTANCE_CUSTOM.r - 2.0 * steps, stateful);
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
#ifdef ROOM
    tag = CUSTOM0;
    docked = floor(INSTANCE_CUSTOM.b);
    tint = vec3(bright);
    if (tag.w == HULL || tag.w == GEAR || tag.w == YARD) tint = mix(vec3(bright), cut_colour * bright, fract(INSTANCE_CUSTOM.b));
    look = normalize(transpose(mat3(MODEL_MATRIX)) * INV_VIEW_MATRIX[2].xyz);
    if (tag.w == GEAR) {               // a piece on the roof shrinks onto its foot as the roof under it goes
        VERTEX = mix(vec3(tag.x, room_up.y - 0.02, tag.z), VERTEX, smoothstep(-0.25, 0.05, roof_left(tag.xz, room_up.y) - tag.y * 0.35));
    }
    if (tag.w == LEAF && (mod(floor(docked / exp2(tag.x)), 2.0) > 0.5) == (tag.y < 0.5)) VERTEX = vec3(0.0, 0.01, 0.0);   // something is docked there: no leaf
    if (room_step > 0.5 && tag.y > 0.5 && (tag.w == HUNG || tag.w == THINGS || tag.w == YARD) && mod(floor(docked / exp2(tag.y - 1.0)), 2.0) > 0.5) VERTEX = vec3(0.0, 0.01, 0.0);   // it makes way for the door
#endif
#ifdef FADE
    if (gone.x >= 0.0) VERTEX += NORMAL * 0.01;           // the room under it has the same walls
#endif
    VERTEX *= 1.0;   // the card then lays its depth down with this very shader: with the engine's plain one (no corner shade, from 135 m out) it came out a hair nearer, and walls had holes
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
#ifdef FADE
    if (faded(FRAGCOORD.xy, IN_SHADOW_PASS ? gone.y : gone.x)) discard;
#endif
    vec3 c = vcol;
    float glass = clamp(1.0 - abs(vsurface - 0.5) * 6.0, 0.0, 1.0);     // 1 at 0.5
    float soil = clamp(1.0 - abs(vsurface - 0.25) * 12.0, 0.0, 1.0);    // 1 at 0.25
    float metal = smoothstep(0.6, 1.0, vsurface);
    float rough = mix(mix(0.92, 0.5, metal), 0.14, glass);
    vec3 n = normalize(wnrm);
    float up = clamp(n.y, 0.0, 1.0);
    vec3 dpos = loose > 0.5 ? mpos + vec3(seed * 40.0) : wpos;   // where its dirt is worked out
    float mpp = length(fwidth(wpos));   // metres a pixel: the fine detail fades before it can shimmer
    float shines = lamp, pane = window;
#ifdef ROOM
    // ---- is it there?
    vec3 at = necked(mpos);
    bool section = false, own_light = tag.w > 1.5 && tag.w < 7.5;
    float side_top = 99.0;
    if (tag.w == HULL || tag.w == LINER || tag.w == LEAF) {
        float top = wall_top(at.xz);
        vec2 deep_ = deep_in(at.xz, at.y);
        bool wall = at.y < room_up.x;
        // the end of a barrel is a wall to its very top; of a cut one stays the arch its roof ends in
        if (!wall && abs(room_shape.x - 1.0) < 0.5) {
            vec2 way = side_of(from_mid(at.xz));
            bool along_z = room_shape.z > 0.5;
            float skin = max(room_half.z, 0.22) + 0.02;
            bool end = (along_z ? deep_.y : deep_.x) < skin && (along_z ? deep_.x : deep_.y) > skin;
            if (under_soil() && max(deep_.x, deep_.y) < skin && at.y > min(sinks(vec2(way.x, 0.0)), sinks(vec2(0.0, way.y)))) discard;
            if (end && at.y > sinks(along_z ? vec2(0.0, way.y) : vec2(way.x, 0.0))) discard;
        }
        // a hatch in a wall that curves in stands out from it: it goes with that wall, all of it or none
        if (tag.w != HULL && room_ways > 0.5 && abs(room_shape.x - 1.0) < 0.5) {
            vec2 q = from_mid(at.xz), way = side_of(q), deep0 = deep_in(at.xz, room_up.x);
            bool along_z = room_shape.z > 0.5;
            float t = sinks(along_z ? vec2(way.x, 0.0) : vec2(0.0, way.y));
            if (abs(along_z ? q.y : q.x) < 0.75 && (along_z ? deep0.x : deep0.y) > max(room_half.z, 0.22) && at.y < room_floor + 2.25) {
                top = t;
                if (at.y > t || t < room_up.x) discard;
            }
        }
        if (wall ? at.y > top : roof_left(at.xz, at.y) < 0.0) discard;
        if (tag.w == LINER && room_step > 0.5 && abs(vsurface - 0.40) < 0.015 && in_hatch(at.xz, at.y, true, 0.51)) discard;
        if (tag.w == LINER && room_step < 0.5 && abs(vsurface - 0.40) < 0.015 && room_ways > 0.5 && in_hatch(at.xz, at.y, false, 0.51)) discard;
        if (tag.w == HULL && in_hatch(at.xz, at.y, true, under_soil() && min(deep_.x, deep_.y) < 0.0 ? 1.06 : 0.51)) discard;   // a passage lies in its own way through the bank
        if (tag.w == HULL && under_soil() && next_door(at.xz)) discard;
        // the way in through a bank of soil goes with the bank, down to its foot
        if (tag.w == HULL && under_soil() && min(deep_.x, deep_.y) < -0.05 && abs(vsurface - 0.25) > 0.05 && top < room_up.x) discard;
        // the rings of the hull have lids of their own, lying across the room: only the skin counts
        if (tag.w == HULL && at.y < room_up.y - 0.03 && min(deep_.x, deep_.y) > 0.16 && deep_.x + deep_.y > room_half.z + 0.24) discard;
        // the dark band along the cut, inside and out
        float band = room_sill.y;
        if (top < room_up.x) section = wall ? at.y > top - room_line : at.y < room_up.x + band;
        if (wall && !section && at.y > room_up.x - band) section = roof_left(at.xz, room_up.x + 0.02) < 0.0;
        if (!wall && !section) section = roof_left(at.xz, at.y) < band * max(look.y / max(length(look.xz), 1e-3), 0.35);
    } else if (tag.w == HUNG) {
        side_top = sinks(tag.xz);
        if (at.y > max(side_top, room_sill.x)) discard;
    } else if (tag.w == THINGS) {
        // what stands along a cut wall is cut too, lest it hides the room
        vec2 q = from_mid(at.xz), way = side_of(q), off = deep_in(at.xz, room_up.x);
        float near = 0.95 + (room_shape.x > 0.5 ? max(0.0, room_half.z - 0.18) : 0.0);   // from the outer skin, however thick the wall
        if (room_shape.x > 1.5) { if (off.x < near) side_top = sinks(normalize(q)); }
        else {
        if (off.x < near) side_top = min(side_top, sinks(vec2(way.x, 0.0)));
        if (off.y < near) side_top = min(side_top, sinks(vec2(0.0, way.y)));
        }
        side_top = max(side_top, room_sill.z);
        if (at.y > side_top) discard;
        section = at.y > side_top - 0.025;
    }
    else if (tag.w == FRAME) {
        if (room_fittings < 0.5) discard;
        // the frame of the roof stays with the walls that stand, and an arm reaches as far as its lamp
        float flat_ = dot(tag.xz, tag.xz);
        if (abs(at.x) > room_half.x * (1.0 - smoothstep(room_opens.x, room_opens.y, look.y))) discard;   // from above they would lie across the plan
        if (flat_ > 0.5 ? sinks(tag.xz) < room_up.y : (at.z - tag.y) * sign(look.z) > 0.12 + 5.0 * (1.0 - smoothstep(0.02, 0.25, abs(look.z)))) discard;
    }
    if (!FRONT_FACING) section = true;
    if (section) own_light = true;
    if ((tag.w == GEAR || tag.w == YARD) && under_soil() && next_door(at.xz)) discard;   // the stones on that bank
    if (tag.w == GEAR || tag.w == HULL || tag.w == YARD) {
        shines = step(abs(vsurface - 0.36), 0.015);
        pane = step(abs(vsurface - 0.44), 0.015);
        if (shines > 0.5) own_light = false;
    }
#endif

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
        // what stands there already is still in use and draws itself: of the bigger one only what goes past it shows, till that opens and takes its place
        if (old.y > 0.0 && abs(bpos.x) < old.x + 0.4 && abs(bpos.z) < old.z + 0.4 && bpos.y < old.y) discard;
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
#ifdef ROOM
    float gloss = 0.05 + 0.5 * metal + 0.9 * glass;
    if (section) {
        // soil shows where a bank of it is cut, or the roof under it: a barrel or a thin wall in such a room is dark inside like any other
        bool earth = room_section.r > 0.05 && (tag.w == HULL || tag.w == LINER || tag.w == LEAF) && (under_soil() || at.y > room_up.x - 0.02);
        c = (room_section.r > 0.05 && !earth ? vec3(0.034, 0.031, 0.029) : room_section) * (0.8 + 0.4 * noise(vec2(mpos.x + mpos.z, mpos.y) * 5.0));
        if (earth) {        // clods and small stones in it, whichever way it is cut
            vec2 q = mpos.xz * 1.7 + mpos.y * vec2(2.3, 1.1);
            c = room_section * (0.74 + 0.30 * noise(q) + 0.24 * noise(q * 4.3 + 9.0) + 0.45 * smoothstep(0.78, 0.88, noise(q * 6.1 + 30.0)) * (1.0 - smoothstep(0.02, 0.10, mpp)));
        } display = false; }
    else if (own_light && !display) c = room_paint(c, vsurface, n, mpp, gloss);
    if (own_light && !display) {}
    else
#endif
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
#ifdef ROOM
    if (!section)
#endif
    if (!display) c *= tint;
    float rime = 0.0;
    bool inner = false;
#ifndef SITE
    if (frost > 0.0) {
        bool small = max(abs(fhalf.x), abs(fhalf.y)) < 1.0;           // a porthole; a sheet of glass bigger than that is a solar panel
        if (pane > 0.5 || glass > 0.5 && small && hull.z > 0.0) rime = iced_pane();
        else if (hull.z > 0.0) rime = iced_hull(hull, up) * (1.0 - 0.6 * soil) * (1.0 - glass);
#ifdef ROOM
        if (abs(vsurface - 0.56) < 0.015 && own_light && !section) rime = iced_pane();
        else if (tag.w == HULL && !section) rime = max(rime, iced_hull(vec3(room_half.xy, room_up.y), up) * (1.0 - 0.6 * soil));
        else if (own_light || section) {
            // inside, seen with the roof off: rime along the foot of the walls and out of the corners, over the deck and up the walls; what stands about stays clear (Ivo, 2026-12-28)
            float ragged = noise(mpos.xz * 2.1 + mpos.y * 1.7) * 0.6 + noise(mpos.xz * 7.0 + mpos.y * 5.0) * 0.4;
            vec2 in_ = max(deep_in(mpos.xz, 0.0), vec2(0.0));
            float near_ = room_shape.x > 1.5 ? in_.x : min(in_.x, in_.y), corner = room_shape.x > 1.5 ? 9.0 : max(in_.x, in_.y);   // to the nearest wall, and to the one across from it
            bool deck = abs(vsurface - 0.30) < 0.015;
            float off = deck ? near_ : min(max(mpos.y - room_floor, 0.0), corner * room_rime.y / room_rime.z);
            float reach = frost * (deck ? room_rime.x : room_rime.y) * (0.35 + 1.3 * ragged) + (deck ? frost * room_rime.z * (1.0 - smoothstep(0.0, 2.5 * room_rime.z, corner)) : 0.0);
            inner = true;
            rime = section || !(deck || tag.w == LINER) ? 0.0 : (1.0 - smoothstep(0.25, 1.0, off / max(reach, 0.001))) * room_rime.w;
        }
#endif
#ifdef ROOM
        if (inner) {      // dry and white, thinning out into single crystals
            float fine = 1.0 - smoothstep(0.006, 0.03, mpp);
            vec2 at_ = abs(mnrm.y) > 0.7 ? mpos.xz : vec2(mpos.x + mpos.z, mpos.y);
            float crystals = mix(0.5, noise(at_ * 95.0) * 0.6 + noise(at_ * 41.0) * 0.4, fine);
            rime *= mix(1.0, smoothstep(0.0, 0.45, rime + 0.75 * crystals - 0.45), 0.85);
            c = mix(c, room_rime_colour * (0.88 + 0.24 * crystals), rime);
            rough = mix(rough, 0.9, rime); metal *= 1.0 - rime; glass *= 1.0 - rime;
        } else
#endif
        {
        vec2 grain = vec2(mpos.x + mpos.z, mpos.y + mpos.z * 0.6);
        float feather = mix(0.55, noise(grain * vec2(9.0, 26.0) + noise(grain * 7.0) * 3.0), 1.0 - smoothstep(0.03, 0.12, mpp)) * 0.65 + noise(grain * 1.9 + 7.0) * 0.35;
        c *= 1.0 - 0.45 * smoothstep(0.0, 0.35, rime) * (1.0 - smoothstep(0.35, 0.8, rime));   // wet, right at its edge
        c = mix(c, mix(vec3(0.24, 0.50, 0.76), vec3(0.58, 0.79, 0.95), smoothstep(0.15, 0.75, feather)), smoothstep(0.25, 0.8, rime) * 0.94);
        rough = mix(rough, 0.75, rime); metal *= 1.0 - rime; glass *= 1.0 - rime;
        }
    }
#endif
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
    vec3 glow = warm * pane * max(glow_energy * on, opened * 2.0) * mix(vec3(1.0), vec3(1.0, 0.80, 0.55), opened * (1.0 - night)) * (0.75 + 0.5 * hash(floor(mpos.xz * 1.3) + seed));   // no two windows quite the same
    // a lamp shines in its own colour: a red beacon flashes, an amber one pulses, the rest burn steady
    float red = step(0.6, vcol.r) * step(vcol.g, 0.25), amber = step(0.6, vcol.r) * step(0.2, vcol.g) * step(vcol.g, 0.55) * step(vcol.b, 0.2);
    float t = clock + seed * 7.0;
    float beat = mix(1.0, 0.08 + 1.4 * smoothstep(0.86, 0.9, fract(t * 0.55)), red);
    beat = mix(beat, 0.45 + 0.55 * sin(t * 2.2), amber);
    glow += vcol * shines * running * beat * mix(1.6, 7.0, night);
    // a room lit from its ceiling, seen with the roof off; and floodlit walls, brightest at the foot where the lamps stand
    glow += c * vec3(1.0, 0.84, 0.64) * inside * on * 2.6;
    glow += c * warm * (1.0 - inside) * (1.0 - pane) * on * (1.0 - 0.75 * up) * (0.2 + 0.85 * exp(-max(height - 0.3, 0.0) * 0.55));
    glow += c * vec3(1.0, 0.86, 0.68) * roomlit * lit * (1.0 - night) * 0.9;
    if (display) glow = c * mix(1.0, 1.7, night) * step(0.05, lit);
    if (hot > 0.5) glow = mix(vec3(0.55, 0.02, 0.0), mix(vcol, vec3(1.0, 0.72, 0.30), heat * heat * 0.6), heat) * heat * heat * mix(4.5, 8.0, night);
    EMISSION = glow;
#ifdef ROOM
    if (own_light) {
        vec3 rn = normalize(mnrm);
        ALBEDO = vec3(0.0); METALLIC = 0.0; SPECULAR = 0.0; ROUGHNESS = 1.0;
        if (abs(vsurface - 0.36) < 0.015 && !section) EMISSION = vcol * (0.05 + 3.2 * lit);
        else if (abs(vsurface - 0.56) < 0.015 && !section) {
            // the plain through a window: haze over a dark line of hills; at night the dark, and the room in the glass
            float up_ = fuv.y / max(abs(fhalf.y), 0.1);
            vec3 day_ = mix(mix(vec3(0.62, 0.34, 0.18), vec3(0.80, 0.55, 0.36), smoothstep(0.0, 1.0, up_)), vec3(0.36, 0.15, 0.07), smoothstep(0.02, -0.03, up_ - 0.10 * noise(vec2(mpos.x + mpos.z, 1.0) * 5.0) + 0.02));
            EMISSION = mix(day_, vec3(0.62, 0.72, 0.80), rime * 0.9) * (1.0 - night) + vec3(0.012, 0.014, 0.022) * night + vec3(0.05, 0.035, 0.02) * lit * night;
        } else if (display) EMISSION = c * 1.5 * step(0.05, lit);
        else {
            vec3 glint, eye = normalize(look);
            vec3 fell = lamplight(mpos, rn, eye, gloss, glint);
            EMISSION = section ? c * mix(0.95, 0.30 + 0.25 * lit, night) : c * fell + glint * 0.35;
        }
        AO = 0.0; AO_LIGHT_AFFECT = 1.0;
    }
#endif
}
