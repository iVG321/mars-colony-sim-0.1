// The ground (terrain slice 2, 2026-12-08): the game's first shader file. One material draws the whole 4 km plain: the regolith
// textures, the crater rims and ejecta blended into the dust, and the ground worn where wheels and boots really went (WearLayer's tiles).
// No extra meshes: the wear is a look of the ground itself. Loaded by TerrainView; the skirt past the map edge uses it too.
shader_type spatial;
render_mode cull_disabled;

uniform vec3 rock_colour : source_color;
uniform vec3 crack_colour : source_color;
uniform vec3 haze_colour : source_color;
// the regolith: four mean colours, linear (dusty everywhere, the others by patch, rock and slope), and one grain over them all, a height with 0.5 its mean (tools/ground/grain.py).
// Four pictures with pebbles in them stood here: the same little heaps came back every few metres. The stones are meshes now (LooseStones)
uniform sampler2D tex_grain : filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec3 soil_dusty = vec3(0.311, 0.081, 0.029);
uniform vec3 soil_sparse = vec3(0.312, 0.082, 0.029);
uniform vec3 soil_gravel = vec3(0.275, 0.074, 0.030);
uniform vec3 soil_rocky = vec3(0.386, 0.097, 0.034);
uniform vec3 grit_tile_m = vec3(5.0, 13.0, 34.0);   // the grit is laid three times, each size where it is a few pixels big
uniform vec2 grit_much = vec2(0.3, 1.0);      // how many of its crumbs lie on bare dust and in a stony drift
uniform float grit_tone = 1.0;
uniform float grit_stands = 0.8;
uniform float grit_shade = 0.5;
uniform vec2 dip_m = vec2(0.75, 0.23);        // shallow ups and downs of two sizes
uniform vec2 dip_high_m = vec2(0.045, 0.012);
uniform float fine_ripple_m = 0.34;
uniform float fine_ripple_high_m = 0.016;
uniform vec2 fine_ripple_from = vec2(0.52, 0.74);
uniform vec2 stony_from = vec2(0.02, 0.08);   // metres a pixel: from where to where the stones' own meshes give way to their tone
uniform vec3 stony_tone = vec3(0.72, 0.74, 0.80);
uniform vec3 stony_bare = vec3(1.05, 1.04, 1.02);
uniform vec3 ground_ref;          // plain ground's vertex colour (ViewStyle.Ground, raw): the features tint the texture by their ratio to it
uniform float tex_gain = 1.0;     // brightness of the textured ground
uniform float tex_on = 1.0;       // 0: the old untextured look
// the trodden cells round the base: R = the wear level / 3, G = the highest level a few cells round, B = the soft level, read bicubic
uniform sampler2D wear_zone : filter_linear, repeat_disable;
uniform vec2 zone_origin = vec2(0.0);                          // its north-west corner in the scene
uniform vec2 zone_size = vec2(0.0001);                         // the zone in metres (FootSnap: where the crew walk, 1 m texels)
// the worn ways (WearLayer, WearBake): wear_where says for each tile of the map which layers hold it (r, g the coarse one, b the fine one, a its paths, 0 none). A layer: r how
// dark, g the height (0.5 flat), b how clean of the wind's dust, a how far past a road it is
uniform sampler2D wear_where : filter_nearest, repeat_disable, hint_default_transparent;
uniform sampler2DArray wear_near : filter_linear_mipmap, repeat_disable;
uniform sampler2DArray wear_far : filter_linear_mipmap, repeat_disable;
// the paths alone, for the tiles near the camera that have one (WearBake.Bake): r how far inside (0.5 its edge), g how far along the stages, b how dark and a how high the path makes the ground
uniform sampler2DArray wear_boots : filter_linear_mipmap, repeat_disable;
uniform float boot_edge_m = 0.25;
uniform float boot_ragged_m = 0.13;
uniform float boot_scuff[9];           // how rough the dust in a path is, by stage
uniform float pressed_high_m = 0.02;   // and how high that stands
uniform float wear_grain = 0.3;        // pressed ground's own fine grain
uniform vec2 wear_origin = vec2(0.0);
uniform float wear_tile_m = 16.0;
uniform float wear_pixels = 128.0;
uniform float wear_on = 1.0;
uniform float wear_dark = 0.45;
uniform float wear_high_m = 0.16;
uniform float wear_dust = 0.0;         // how thick the wind's dust lies: 0.95 after a storm
uniform vec3 dust_colour = vec3(0.05, 0.09, 0.13);
uniform float dust_grain = 0.1;
uniform float wear_soft_light = 0.45;
uniform float wear_relief = 1.0;
uniform float wear_crust = 0.7;
uniform float wear_crust_m = 0.42;
uniform float path_crust_m = 0.45;
uniform float path_crust_turn = 1.1;   // how far aslant of the path the long breaks run
uniform vec2 path_patch_m = vec2(0.9, 0.28);   // how long and how wide the rock lies open in a path
uniform float path_whole = 0.1;         // how much less of the rock in a path has gone to pieces
uniform float crust_high_m = 0.012;    // how far one slab lies above the next
uniform float crust_sand = 0.75;       // how much sand lies in the cracks, and over what way it thins out
// the plain's own open bedrock (View/Bedrock.cs, data/stones.json): the same slabs, bigger
uniform float bed_slab_m = 1.7;
uniform float bed_whole = 0.04;
uniform float bed_high_m = 0.045;
uniform vec3 bed_colour = vec3(1.16, 1.34, 1.5);
uniform float bed_sand = 0.62;
uniform vec2 bed_seen = vec2(0.18, 0.5);   // metres a pixel: from where to where its height and shade fade
global uniform vec3 sky_sun;
// the ice map (2026-12-10): the survey's ground ice over the whole map (map_origin, map_size), one texel per 10 m: r the water share on a log
// ramp (1% to 90%), g surveyed, b a deposit. ice_on: the faint frost tint of mapped deposits, always; ice_full: the Ice overlay's heatmap
uniform sampler2D ice_map : filter_linear, repeat_disable;
uniform vec2 ice_origin = vec2(-1500.0);
uniform vec2 ice_size = vec2(4000.0);
uniform float ice_on = 0.0;
uniform float ice_full = 0.0;
// what the base does to its ground (free pass 12-22, BaseSheet), read past its edge as nothing: r the shade under and against the buildings, g their
// lights' reach at night, b the yard scuffed about them, a an ice field (0.5 at its edge)
uniform sampler2D base_map : filter_linear, repeat_disable, hint_default_black;
uniform vec2 base_origin = vec2(0.0);
uniform vec2 base_size = vec2(0.0001);
uniform vec3 base_light : source_color = vec3(1.0, 0.86, 0.66);
global uniform float night;
global uniform float murk;     // a dust storm in the dark (WorldLayer)
uniform float murk_shade = 0.45;   // the share of a lamp's light a thick streak of blowing dust keeps then (yard_light.gdshader has the same)
// the morning frost (shader pass 2): 0 to 1 from the outside air's temperature (TerrainView.SetFrost), a look only
uniform float frost = 0.0;
uniform vec3 frost_colour : source_color = vec3(0.86, 0.86, 0.9);
// the broad patterns and the land's shape, baked (View/GroundSheets.cs). soil: gravel, rocky, pale drifts, thick sand; tone: brighter and darker, the same finer, butterscotch to basalt, the
// bands seen from high up; lie: where the wind's ripples lie, how thick the stones, what frays a crater's rim. land_look: the vertex colour, a open bedrock; land_rise: how the ground rises
uniform sampler2D sheet_soil : filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D sheet_tone : filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D sheet_lie : filter_linear_mipmap_anisotropic, repeat_disable;
uniform vec2 sheet_corner;
uniform float sheet_m = 4800.0;
uniform sampler2D land_look : filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D land_rise : filter_linear_mipmap_anisotropic, repeat_disable;
uniform vec2 land_corner;
uniform vec2 land_m = vec2(4000.0);
// from high up (data/stones.json from_high_up): how much of the patches stays, how dark the ways are, the clumps that take over from the grit
uniform float far_keep = 0.5;
uniform float cluster_soft = 1.8;
uniform float far_paths = 0.72;
uniform vec3 cluster_tile_m = vec3(88.0, 230.0, 600.0);
uniform vec3 cluster_tone = vec3(0.9, 0.8, 0.65);
uniform vec4 cluster_seen_1 = vec4(0.10, 0.24, 0.5, 1.1);
uniform vec4 cluster_seen_2 = vec4(0.38, 0.85, 1.5, 3.0);
uniform vec4 cluster_seen_3 = vec4(1.1, 2.4, 6.0, 12.0);
uniform vec3 track_relief = vec3(0.10, 0.30, 1.8);
// the loose stones pressed into one picture of the plain (View/FarStones.cs, data/stones.json from_far): r how much they cover, g how high they stand; and how far each chunk of it has come in
uniform sampler2D far_stones : filter_linear_mipmap, repeat_disable, hint_default_black;
uniform sampler2D far_stones_in : filter_nearest, repeat_disable, hint_default_black;
uniform vec2 far_stones_corner;
uniform vec2 far_stones_m = vec2(4000.0);
uniform float far_stones_px = 0.488;
uniform vec2 far_stones_seen = vec2(0.10, 0.26);
uniform vec3 far_stones_tone = vec3(0.66, 0.68, 0.74);
uniform vec2 far_stones_stand = vec2(1.0, 0.9);
uniform vec2 far_stones_keep = vec2(0.55, 2.2);
uniform vec3 far_stones_lag = vec3(0.7);
uniform vec2 far_stones_lag_from = vec2(0.012, 0.075);
uniform vec3 far_stones_lag_seen = vec3(0.25, 1.3, 0.45);
uniform vec3 far_stones_bare = vec3(1.08);
uniform vec3 far_stones_seam = vec3(0.5, 0.35, 0.8);   // the dark about their feet: how dark, how far it falls away from the light (m for each metre a metre throws), how much wider than they are (levels of the picture)
global uniform vec3 light_way;
global uniform float seat_now;
uniform sampler2D sheet_camp : filter_linear, repeat_disable;   // the base: 1 among its buildings, 0 out on the plain
// the wind's ripples (data/stones.json ripples)
uniform vec2 ripple_m = vec2(1.9, 6.4);
uniform vec4 ripple_seen_1 = vec4(0.05, 0.13, 0.42, 0.85);
uniform vec4 ripple_seen_2 = vec4(0.35, 0.75, 1.5, 2.9);
uniform vec2 ripple_old = vec2(0.5, 1.3);
uniform float ripple_close = 0.35;
uniform float ripple_steep = 0.3;
uniform float ripple_lee = 0.2;
uniform float ripple_crest = 0.1;
uniform float ripple_stand = 0.5;
// a dust storm on the ground (shader pass 2): 0 to 1 with the dust in the air (TerrainView.SetWeather); streaks drift along the wind, storm_blown metres so far (TerrainLayer.Blow)
uniform float storm = 0.0;
uniform vec3 storm_dust : source_color = vec3(0.78, 0.45, 0.26);
uniform vec2 storm_wind = vec2(9.0, 4.0);
uniform vec2 storm_blown = vec2(0.0);
uniform float storm_aloft = 3.2;   // the big plumes ride higher up, where it blows this many times harder

// the plan view (12-22): while a building is being placed, contours every half metre, amber on ground that slopes, red where it is too steep
// or rocky to build on (COLOR.a = 0, from the same rules as the sim's check)
uniform float plan_on = 0.0;

// soil banked up against a building (View/Banks.cs) is this shader with BANK defined (TerrainLayer.BankMaterial), so the plain pays nothing for it. UV.x: how high over the ground, UV2 the side
// of the building. Cut down where a wall is cut open
#ifdef BANK
uniform float bank_cut = 0.0;
instance uniform float bank_open = 0.0;   // its own building's roof is off
uniform float bank_cut_m = 0.24;
uniform vec2 bank_turns = vec2(0.05, 0.30);
#endif

varying vec3 world_pos;
varying vec2 pattern;
varying float skirt;    // past the map's edge above 0; below 0 how far inside open bedrock: -0.5 its edge
varying float graded;   // ground levelled for a building: 1 on its pad, less on its banks

// hashes without sin(): sin() of kilometre coordinates loses its precision and repeats in stripes
float hash(vec2 p) {
    vec3 p3 = fract(vec3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return fract((p3.x + p3.y) * p3.z);
}
vec2 hash2(vec2 p) {
    vec3 p3 = fract(vec3(p.xyx) * vec3(0.1031, 0.1030, 0.0973));
    p3 += dot(p3, p3.yzx + 33.33);
    return fract((p3.xx + p3.yz) * p3.zy);
}

float noise(vec2 p) {
    vec2 i = floor(p), f = fract(p);
    vec2 u = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), u.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), u.x), u.y);
}

// x: distance to the nearest polygon edge, in cells (F2 - F1 of cellular noise); y: the nearest cell's own random number
vec2 cell_edge(vec2 p) {
    vec2 i = floor(p), f = fract(p);
    float f1 = 8.0, f2 = 8.0;
    vec2 near_cell = i;
    for (int y = -1; y <= 1; y++)
        for (int x = -1; x <= 1; x++) {
            vec2 g = vec2(float(x), float(y));
            vec2 o = 0.15 + 0.7 * hash2(i + g);
            float d = length(g + o - f);
            if (d < f1) { f2 = f1; f1 = d; near_cell = i + g; } else if (d < f2) { f2 = d; }
        }
    return vec2(f2 - f1, hash(near_cell + 2.7));
}

// a line that runs straight, kinks, and runs straight again
float kinked(float x, float seed) { float i = floor(x); return mix(hash(vec2(i, seed)), hash(vec2(i + 1.0, seed)), x - i); }
// the i-th of the long breaks at u along them, and how much of it there is: many die out on the way
float long_break(float i, float u) { return i + 0.42 * (hash(vec2(i, 3.1)) - 0.5) + 0.50 * (kinked(u * 0.55, i * 7.3 + 1.0) - 0.5) + 0.10 * (kinked(u * 3.1, i * 5.9 + 2.0) - 0.5); }
float runs_on(float i, float u) { return smoothstep(0.30, 0.50, kinked(u * 0.33, i * 11.7 + 40.0)); }
// slabs of broken rock: long breaks that run roughly one way, shorter ones snapping off between them at a slant, unevenly far apart. x how much crack is here, y how high this
// slab lies (-0.5 to 0.5; it eases to 0 where a break dies out, as the two are one there), z how near a broken edge
vec3 slabs(vec2 q, float px, float seed, float amount) {
    q += seed * 13.7;
    float k = floor(q.y), a = long_break(k, q.x);
    if (q.y < a) { k -= 1.0; a = long_break(k, q.x); }
    float b = long_break(k + 1.0, q.x);
    if (q.y >= b) { k += 1.0; a = b; b = long_break(k + 1.0, q.x); }
    float up = q.y - a, down = b - q.y;
    // across it: every band has its own slant and its own pieces, some slabs four times as long as others
    float r = hash(vec2(k, seed + 21.0)), long_ = mix(0.7, 3.4, r * r);
    float u = (q.x + (hash(vec2(k, 9.7)) - 0.5) * 2.4 * q.y + 0.16 * (kinked(q.y * 2.7, k + 60.0) - 0.5)) / long_, j = floor(u);
    float l = j + 0.75 * (hash(vec2(j, k + 0.3)) - 0.5);
    if (u < l) { j -= 1.0; l = j + 0.75 * (hash(vec2(j, k + 0.3)) - 0.5); }
    float h = j + 1.0 + 0.75 * (hash(vec2(j + 1.0, k + 0.3)) - 0.5);
    if (u >= h) { j += 1.0; l = h; h = j + 1.0 + 0.75 * (hash(vec2(j + 1.0, k + 0.3)) - 0.5); }
    vec4 d = vec4(up, down, (u - l) * long_, (h - u) * long_);
    // a short break starts at one of the long ones and may not reach the other
    float s0 = hash(vec2(j, k + 7.7)), s1 = hash(vec2(j + 1.0, k + 7.7)), t = up / max(up + down, 0.01);
    float t0 = fract(s0 * 17.0) < 0.5 ? t : 1.0 - t, t1 = fract(s1 * 17.0) < 0.5 ? t : 1.0 - t;
    vec4 there = amount * vec4(runs_on(k, q.x), runs_on(k + 1.0, q.x), 1.0 - smoothstep(s0 * 1.7 - 0.25, s0 * 1.7, t0), 1.0 - smoothstep(s1 * 1.7 - 0.25, s1 * 1.7, t1));
    float gape = noise(q * 1.3 + 40.0); gape *= gape;
    vec4 wide = (0.006 + 0.085 * gape * gape + 0.020 * noise(q * 6.1) + 0.012 * noise(q * 17.0)) * there;   // a hairline here, a hand wide there
    vec4 cut = (1.0 - smoothstep(wide * 0.55, wide + 0.012 + px, d)) * there * min(vec4(1.0), wide / max(px, 0.001) + 0.25);
    vec4 ease = mix(there, vec4(1.0), smoothstep(vec4(0.0), vec4(0.16), d)), edge = (1.0 - smoothstep(vec4(0.05), vec4(0.22), d)) * there;
    float along = (u - l) / max(h - l, 0.01), leans = hash(vec2(j + 3.5, k * 5.0 + seed)) - 0.5;
    float high = clamp(hash(vec2(j + 0.5, k * 3.0 + seed)) - 0.5 + 0.9 * leans * (along - 0.5) + 0.7 * (fract(leans * 57.0) - 0.5) * (t - 0.5), -0.6, 0.6) * ease.x * ease.y * ease.z * ease.w;
    return vec3(max(max(cut.x, cut.y), max(cut.z, cut.w)), high, max(max(edge.x, edge.y), max(edge.z, edge.w)));
}
// the same again three times smaller where the rock has gone to pieces, mostly along the big slabs' edges
vec3 bedrock(vec2 q, float px, float whole) {
    vec3 big = slabs(q, px, 0.0, 1.0);
    float shattered = smoothstep(0.52, 0.66, 0.70 * noise(q * 0.7 + 7.0) + 0.24 * noise(q * 2.1) + 0.10 * big.z - whole) * (1.0 - smoothstep(0.06, 0.15, px));
    if (shattered <= 0.0) return big;
    vec3 small = slabs(mat2(vec2(0.80, 0.60), vec2(-0.60, 0.80)) * q * 3.3, px * 3.3, 1.0, shattered);
    return vec3(max(big.x, 0.8 * small.x), big.y + 0.7 * small.y * shattered, max(big.z, 0.8 * small.z));
}

// a B-spline bicubic read from four bilinear taps: the wear texels are 2 to 4 m, and a bilinear read draws their squares as kinks
vec4 bspline(float v) {
    vec4 n = vec4(1.0, 2.0, 3.0, 4.0) - v;
    vec4 s = n * n * n;
    float x = s.x, y = s.y - 4.0 * s.x, z = s.z - 4.0 * s.y + 6.0 * s.x;
    return vec4(x, y, z, 6.0 - x - y - z) * (1.0 / 6.0);
}
vec4 texture_bicubic(sampler2D t, vec2 uv) {
    vec2 size = vec2(textureSize(t, 0));
    vec2 st = uv * size - 0.5;
    vec2 f = fract(st);
    st -= f;
    vec4 xc = bspline(f.x), yc = bspline(f.y);
    vec4 c = st.xxyy + vec2(-0.5, 1.5).xyxy;
    vec4 sw = vec4(xc.xz + xc.yw, yc.xz + yc.yw);
    vec4 o = (c + vec4(xc.yw, yc.yw) / sw) / size.xxyy;
    float sx = sw.x / (sw.x + sw.y), sy = sw.z / (sw.z + sw.w);
    return mix(mix(texture(t, o.yw), texture(t, o.xw), sx), mix(texture(t, o.yz), texture(t, o.xz), sx), sy);
}

// a turn by r of a whole circle
mat2 turn(float r) {
    float a = r * 6.2832, co = cos(a), si = sin(a);
    return mat2(vec2(co, si), vec2(-si, co));
}

// noise with its slope: x the value, yz how it rises
vec3 noise_up(vec2 p) {
    vec2 i = floor(p), f = fract(p), u = f * f * (3.0 - 2.0 * f), du = 6.0 * f * (1.0 - f);
    float a = hash(i), b = hash(i + vec2(1.0, 0.0)), c = hash(i + vec2(0.0, 1.0)), d = hash(i + vec2(1.0, 1.0));
    return vec3(mix(mix(a, b, u.x), mix(c, d, u.x), u.y), du * vec2(mix(b - a, d - c, u.y), mix(c - a, d - b, u.x)));
}
// the grit's picture without its repeat: a slow noise (v) cuts the ground into patches, each with a turn and an offset of its own. slope: how it rises there
vec4 grit_at(vec2 p, float v, float tile, vec2 dx, vec2 dy, out vec2 slope) {
    float i = floor(v); mat2 r = turn(hash(vec2(i, 8.3)));
    vec4 t = textureGrad(tex_grain, r * p / tile + hash2(vec2(i, 3.7)), r * dx / tile, r * dy / tile);
    slope = (t.rg - 0.5) * 3.0 * r;
    return t;
}
// a layer of grit laid on the ground: g its tone, taken on the way. much: how many of its crumbs lie here
vec2 grit(vec2 p, float v, float tile, float much, vec2 dx, vec2 dy, float vis, inout float tone) {
    vec2 slope, no; float level = 1.0 - 0.75 * much;
    vec4 t = grit_at(p, v, tile, dx, dy, slope);
    float on = smoothstep(level - 0.10, level + 0.02, t.a), dust = 1.0 - smoothstep(0.0, 0.2, t.a), show = max(on, dust);   // a crumb left out leaves flat dust
    tone *= 1.0 + vis * grit_tone * 2.0 * (t.b - 0.5) * show;
    float al = length(sky_sun.xz);
    if (sky_sun.y > 0.05 && al > 1e-3) {   // the shadows of the bigger ones
        float off = tile * 0.0045 * min(al / sky_sun.y, 2.5);
        tone *= 1.0 - vis * grit_shade * (1.0 - night) * smoothstep(level - 0.05, level + 0.05, grit_at(p + sky_sun.xz / al * off, v, tile, dx, dy, no).a) * (1.0 - on);
    }
    return slope * show * vis * grit_stands;
}

// how much of something shows at a pixel's size: in over the first two, out over the last two
float seen(vec4 s, float mpx) { return smoothstep(s.x, s.y, mpx) * (1.0 - smoothstep(s.z, s.w, mpx)); }
// one size of the wind's ripples, q along the wind and across it: x how it rises along the wind, y its lee side, z its crest, each 0 where a crest dies out
vec3 blown(vec2 q, float len) {
    vec2 u = q / len;
    float f = u.x + 1.7 * noise(u * vec2(0.10, 0.13) + 7.0) + 0.42 * noise(u * vec2(0.24, 0.46) + 31.0);   // the crests bow and wander
    float k = floor(f), t = f - k;
    float there = smoothstep(0.32, 0.75, noise(vec2(k * 5.3 + 2.0, u.y * 0.17 + 0.37 * k)));               // each a few of its lengths long, then the next one begins
    // a long gentle back up to the crest, then a short steep lee: both ends of it lie flat, so where a crest dies out there is no step
    float back = t < 0.72 ? t / 0.72 : (1.0 - t) / 0.28, up = 6.0 * back * (1.0 - back);
    return vec3(t < 0.72 ? up / 0.72 : -up / 0.28, t < 0.72 ? 0.0 : up / 1.5, smoothstep(0.55, 0.95, back) * step(t, 0.72)) * there;
}

// noise that is only worth its price while its own size covers a few pixels: past that it is its mean
float fine(vec2 q, float px) {
    float k = smoothstep(0.35, 0.8, px);
    return k >= 1.0 ? 0.5 : mix(noise(q), 0.5, k);
}

// how far inside a path p is, its edge bitten by soles: r as wear_boots has it
float boot_in(vec2 p, float r, float mpx) {
    float bite = 0.62 * noise(p * vec2(5.2, 4.4)) + 0.38 * noise(p * 11.0 + 7.0) - 0.5;
    float w = max(0.045, mpx) / boot_edge_m * 0.5;
    return smoothstep(0.5 - w, 0.5 + w, r + bite * boot_ragged_m / boot_edge_m);
}
// ground pressed flat: crumbs, lug marks worn small and dust shaken down between them, 0 to 1. Each size lies turned, so no rows of them show, and goes to its mean before it can shimmer
float crumbs(vec2 p, float mpx) {
    return 0.30 * fine(mat2(vec2(0.81, 0.59), vec2(-0.59, 0.81)) * p * 7.0, mpx * 7.0) + 0.36 * fine(mat2(vec2(0.36, 0.93), vec2(-0.93, 0.36)) * p * 19.0, mpx * 19.0) + 0.34 * fine(mat2(vec2(0.95, 0.31), vec2(-0.31, 0.95)) * p * 47.0, mpx * 47.0);
}
// the trodden dust in it: heels, scuffs, crumbs
float scuffed(vec2 p) { return 0.5 * noise(p * 7.0 + 3.0) + 0.32 * noise(p * 17.0) + 0.18 * noise(p * 37.0 + 5.0); }

// the worn ground at q (0 to 1 across its tile) as a pixel mpx metres wide needs it. The fine picture's third size is the coarse one's first
vec4 worn(vec2 q, float near, float far_, float lod) {
    if (near >= 0.0 && lod < 2.0) return textureLod(wear_near, vec3((q * wear_pixels + 4.0) / (wear_pixels + 8.0), near), lod);
    float px = wear_pixels * 0.25;
    return textureLod(wear_far, vec3((q * px + 4.0) / (px + 8.0), far_), clamp(lod - 2.0, 0.0, 2.0));
}

// the rock's height, in how far slabs stand apart: its slabs, broken down along their edges, and the cracks between them
float rock_high(vec3 rk) { return rk.y - 0.75 * rk.x - 0.08 * rk.z * rk.z; }
// thin beds flaked off a slab's top: low ledges with a broken outline
float flaked(vec2 q, float px) {
    float t = 3.4 * (0.62 * noise(q * vec2(1.5, 2.6) + 3.0) + 0.28 * fine(q * vec2(4.6, 7.3) + 11.0, px * 6.0) + 0.10 * fine(q * 23.0, px * 23.0)), i = floor(t);
    return 0.17 * (i + smoothstep(0.90 - px * 2.0, 1.0, t - i) - 1.7);
}
vec3 rock_at(vec2 p, mat2 so, float slab_m, float px, float whole) {
    vec2 q = so * p / slab_m;
    q += 0.030 * (vec2(noise(q * 5.0), noise(q * 5.0 + 31.0)) - 0.5) + 0.012 * (vec2(noise(q * 19.0), noise(q * 19.0 + 7.0)) - 0.5);   // broken, not cut
    vec3 rk = bedrock(q, px, whole);
    rk.y = 1.55 * rk.y + flaked(q, px);
    return rk;
}
// open rock with the wind's dust lying in it, level as water: level is how high it stands, in the same measure as rock_high. What lies lower is a smooth floor of dust, what stands out is
// rough bare rock with a step and a shadow at its edge. c: the ground there, plain: it without its grit; slope: how the surface rises. Gives how much bare rock is here (x), how smooth
// the dust (y), the shattered edge (z). seen: metres a pixel, from where to where its height and shade fade; its skin goes sooner
vec3 lay_rock(vec2 p, mat2 so, float slab_m, float high_m, float whole, float level, vec3 plain, vec3 tint, float mpx, vec2 seen, inout vec3 c, out vec2 slope) {
    float px = mpx / slab_m; slope = vec2(0.0);
    vec3 rk = rock_at(p, so, slab_m, px, whole);
    float h = rock_high(rk), deep = level - h, top = max(h, level);
    float bare = 1.0 - smoothstep(-0.05 - px * 1.5, 0.05 + px * 1.5, deep);
    // thin dust on the rock just above the level, less on its edges: they are swept
    float film = 0.75 * smoothstep(0.55, 0.02, -deep + 0.5 * (fine(p * 7.0, mpx * 7.0) - 0.5) + 0.25 * (fine(p * 31.0, mpx * 31.0) - 0.5) + 0.25 * rk.z);
    float smooth_ = (1.0 - bare) * (1.0 - smoothstep(0.25, 1.1, deep));
    vec2 q = so * p / slab_m; float close = 1.0 - smoothstep(0.05, 0.15, mpx);
    float beds = 0.55 * fine(q * vec2(1.7, 17.0), px * 17.0) + 0.45 * fine(q * vec2(4.7, 51.0) + 9.0, px * 51.0) - 0.5;
    vec3 rock = plain * tint * (1.0 + 0.24 * rk.y + 0.22 * (noise(p * 0.9 + 3.0) - 0.5) + 0.16 * beds);
    if (close > 0.0) {
        // its own rough skin
        vec2 rs; vec4 t = grit_at(p + 3.3, noise(p * 0.21 + 5.0) * 8.0, slab_m * 4.0 + 2.0, dFdx(p), dFdy(p), rs);
        rock *= 1.0 + 1.3 * (t.b - 0.5) * close;
        vec2 bs = noise_up(q * 3.1 + 5.0).yz + 0.9 * noise_up(q * vec2(6.0, 11.0)).yz + 0.7 * noise_up(q * vec2(17.0, 25.0)).yz;
        slope += (0.45 * rs + 0.17 * bs * so) * bare * (1.0 - 0.7 * film) * close;
    }
    c = mix(c, plain * (0.95 + 0.10 * (fine(p * 23.0, mpx * 23.0) - 0.5) + 0.08 * (noise(p * 2.3) - 0.5)), 0.8 * smooth_);
    c = mix(c, rock, bare * (1.0 - film));
    c *= 1.0 - 0.50 * bare * smoothstep(0.35, 1.0, rk.x);                     // an empty crack is dark
    float al = length(sky_sun.xz), stands = 1.0 - smoothstep(seen.x, seen.y, mpx);
    if (stands > 0.0) {
        float st = 0.010 + 0.7 * mpx;
        float hx = max(rock_high(rock_at(p + vec2(st, 0.0), so, slab_m, px, whole)), level), hy = max(rock_high(rock_at(p + vec2(0.0, st), so, slab_m, px, whole)), level);
        slope += clamp((vec2(hx, hy) - top) * high_m / st, -0.45, 0.45) * stands;
        if (al > 1e-3) {
            c *= clamp(1.0 - dot(slope, sky_sun.xz / al) * wear_soft_light * (1.0 - night), 0.55, 1.08);
            if (sky_sun.y > 0.05) {
                // the shadow what stands higher throws, felt for at two distances towards the sun
                float rise = sky_sun.y / al, reach = min(high_m * 0.9 / rise, 0.45), lit = 1.0;
                for (int i = 1; i <= 2; i++) {
                    float off = reach * (i == 1 ? 0.35 : 0.85);
                    lit = min(lit, 1.0 - smoothstep(0.03, 0.22, rock_high(rock_at(p + sky_sun.xz / al * off, so, slab_m, px, whole)) - top - off * rise / high_m));
                }
                c *= 1.0 - 0.55 * (1.0 - lit) * stands * (1.0 - night);
            }
        }
    }
    // chips broken off the edges, lying in the dust and on the rock beside them
    float chips = 1.0 - smoothstep(0.02, 0.06, mpx);
    if (chips > 0.0) {
        float m = 0.16 * slab_m; vec2 g = p / m, gi = floor(g), gf = fract(g) - 0.5, r2 = hash2(gi + 5.0);
        if (deep < 0.9 && hash(gi + 1.7) < 0.10 + 0.55 * rk.z) {
            mat2 lies = turn(r2.x); vec2 o = lies * (gf - 0.45 * (r2 - 0.5)); float big = 0.08 + 0.26 * r2.y * r2.y, fuzz = 0.03 + mpx / m;
            float on = (1.0 - smoothstep(-fuzz, fuzz, max(max(abs(o.x) * 1.25, abs(o.y) * 1.9), abs(o.x * 0.8 + o.y)) - big)) * chips, facet = sign(o.x * 0.6 + o.y);
            vec2 os = lies * (gf + normalize(sky_sun.xz + 1e-4) * 0.10 - 0.45 * (r2 - 0.5));   // its shadow: the chip again, a little away from the sun
            float es = max(max(abs(os.x) * 1.25, abs(os.y) * 1.9), abs(os.x * 0.8 + os.y)) - big;
            c *= 1.0 - 0.5 * (1.0 - smoothstep(-fuzz, fuzz * 2.0, es)) * (1.0 - on) * chips * (1.0 - night);
            c = mix(c, plain * tint * (0.96 + 0.12 * (r2.x - 0.5) + 0.26 * facet * sign(dot(lies * -sky_sun.xz, vec2(0.6, 1.0)))), on);
            slope *= 1.0 - 0.8 * on;
        }
    }
    return vec3(bare, smooth_, rk.z);
}

void vertex() {
#ifdef BANK
    VERTEX.y -= max(bank_cut, bank_open) * smoothstep(bank_turns.x, bank_turns.y, dot(UV2, INV_VIEW_MATRIX[2].xz)) * max(0.0, UV.x - bank_cut_m);
#endif
    world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
#ifdef BANK
    world_pos.xz -= 0.5 * UV2 * UV.x;   // laid out down its face, or the grain would run down it in streaks
    pattern = vec2(0.0, 10.0); skirt = 0.0; graded = 0.42;   // loose
#else
    pattern = UV2;
    skirt = UV.x;   // the skirt past the map's edge (AddSkirt); 0 on the terrain itself
    graded = UV.y;
#endif
}

void fragment() {
    vec2 p = world_pos.xz;
    float mpx = length(fwidth(p));   // metres per pixel: the fine detail fades out before it can shimmer
    vec3 painted = COLOR.rgb;
    float bedded = 0.0;
#ifdef OWN_CORNERS
    bedded = max(0.0, -skirt);   // a chunk with buildings on it keeps corners finer than the land's picture: small craters by the base hold their rims
#elif defined(FAR)
    vec2 land = (p - land_corner) / land_m;
    vec4 look = texture(land_look, land);
    vec2 rise = texture(land_rise, land).rg;
    painted = look.rgb; bedded = look.a;
    NORMAL = normalize((VIEW_MATRIX * vec4(-rise.x, 1.0, -rise.y, 0.0)).xyz);
#endif
    vec2 suv = (p - sheet_corner) / sheet_m;
    vec4 soil = texture(sheet_soil, suv), tones = texture(sheet_tone, suv), lies_ = texture(sheet_lie, suv);
    vec3 c = painted;
    // how far the camera has gone up: 0 close in (the ground as it is underfoot), 1 where a pixel is a metre. From up there the patches of a
    // few metres to a hundred all come out one size, like camouflage, so they calm down (far_keep), and a few broad shifts along the wind join them
    float far = smoothstep(0.16, 0.9, mpx), calm = far * (1.0 - far_keep);
    vec2 wd = normalize(storm_wind);
    vec2 wind_p = vec2(dot(p, wd), dot(p, vec2(-wd.y, wd.x)));   // x along the wind, y across it
    vec3 up0 = (INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz;
    float slope0 = 1.0 - normalize(up0).y;
    float tex_lum = 0.5, tex_mean = 0.5; vec2 grit_slope = vec2(0.0); float grained = 1.0, thick = 0.0;   // what the grain did to the tone: bare rock takes it back
    if (tex_on > 0.5) {
        // regolith: dusty everywhere, sparse and gravel in patches tens of metres across, rocky on rock, rims and slopes
        float ws = 0.4, wg = mix(soil.r, 0.2, calm), wr = mix(soil.g, 0.15, calm);
        wr = max(wr * 0.8, smoothstep(0.04, 0.2, slope0));
        vec3 g = mix(mix(mix(soil_dusty, soil_sparse, ws), soil_gravel, wg * 0.85), soil_rocky, wr);
#ifndef FAR
        // the grit: crumbs of all sizes and rough dust between, thick where the stones are, and shallow dips and small wind ripples under it
        float near = 1.0 - smoothstep(0.15, 0.50, mpx);
        if (near > 0.0) {
            vec2 gx = dFdx(p), gy = dFdy(p); thick = lies_.g; float lie = noise(p * 0.9 + 13.0);
            float much = mix(grit_much.x, grit_much.y, clamp(thick + 0.35 * wg + 0.5 * wr + 0.9 * (lie - 0.5) + 0.7 * (noise(p * 2.7 + 41.0) - 0.5), 0.0, 1.0));
            // small ripples, where the dust lies smooth
            float r_on = smoothstep(fine_ripple_from.x, fine_ripple_from.y, noise(p * 0.13 + 37.0) + 0.55 * (lie - 0.5) + 0.3 * (noise(p * 2.1 + 5.0) - 0.5) - 0.3 * thick) * (1.0 - smoothstep(0.03, 0.09, mpx));
            if (r_on > 0.0) {
                float phase = 6.2832 * dot(wind_p, vec2(1.0, 0.12)) / fine_ripple_m + 13.0 * noise(p * 0.45 + 3.0) + 4.5 * noise(p * 1.7);
                grit_slope += wd * (cos(phase) - 0.35 * sin(2.0 * phase)) * 3.1416 * fine_ripple_high_m / fine_ripple_m * r_on;
                grained *= 1.0 + 0.10 * r_on * sin(phase);
                much *= 1.0 - 0.6 * r_on * (0.5 + 0.5 * sin(phase));   // crumbs gather in the troughs
            }
            vec3 d1 = noise_up(p / dip_m.x), d2 = noise_up(p / dip_m.y + 9.0);
            grit_slope += d1.yz * dip_high_m.x / dip_m.x * (1.0 - smoothstep(0.06, 0.22, mpx)) + d2.yz * dip_high_m.y / dip_m.y * (1.0 - smoothstep(0.03, 0.1, mpx));
            float f_vis = 1.0 - smoothstep(0.018, 0.05, mpx), v = noise(p * 0.21) * 8.0, m_vis = 0.8 * smoothstep(0.018, 0.055, mpx) * near;
            float rough = mix(0.4, 1.0, smoothstep(0.30, 0.62, 0.55 * noise(p * 0.19 + 71.0) + 0.45 * lie + 0.25 * thick));   // smoother dust lies in drifts between
            if (f_vis > 0.0) grit_slope += grit(p, v, grit_tile_m.x, much, gx, gy, f_vis * rough, grained);
            grit_slope += grit(p, v + 0.5, grit_tile_m.y, much * 0.8, gx, gy, rough * (1.0 - smoothstep(0.04, 0.16, mpx)), grained);
            if (m_vis > 0.0) grit_slope += grit(p, v * 0.5 + 0.3, grit_tile_m.z, much * 0.75, gx, gy, m_vis * rough, grained);
            float al = length(sky_sun.xz);   // the sheet's soft light, as on the worn ways: at noon the sun itself shows no relief
            if (al > 1e-3) grained *= clamp(1.0 - dot(grit_slope, sky_sun.xz / al) * wear_soft_light * (1.0 - night), 0.5, 1.45);
            g *= grained;
        }
#endif
        // further out clumps of stones and hollows take the grit's place, each size where it is a few pixels big, thick in the same drifts
        {
            float much = mix(grit_much.x, grit_much.y, clamp(lies_.g + 0.35 * wg + 0.5 * wr, 0.0, 1.0)), clumps = 1.0;
            vec3 vis = cluster_tone * vec3(seen(cluster_seen_1, mpx), seen(cluster_seen_2, mpx), seen(cluster_seen_3, mpx)) * (0.55 + 0.45 * lies_.g);
            vec2 gx = cluster_soft * dFdx(p), gy = cluster_soft * dFdy(p), rises = vec2(0.0);   // from a blurrier picture than the grit: nothing in it as small as a pixel, so it holds still as the camera moves
            if (vis.x > 0.0) rises += grit(p, noise(p * 0.031 + 3.0) * 8.0, cluster_tile_m.x, much, gx, gy, vis.x, clumps);
            if (vis.y > 0.0) rises += grit(p, noise(p * 0.012 + 11.0) * 8.0, cluster_tile_m.y, much, gx, gy, vis.y, clumps);
            if (vis.z > 0.0) rises += grit(p, noise(p * 0.0045 + 17.0) * 8.0, cluster_tile_m.z, much, gx, gy, vis.z, clumps);
            float al = length(sky_sun.xz);
            if (al > 1e-3) clumps *= clamp(1.0 - dot(rises, sky_sun.xz / al) * wear_soft_light * (1.0 - night), 0.6, 1.35);
            grit_slope += rises; grained *= clumps; g *= clumps;
        }
        tex_lum = dot(g, vec3(0.3, 0.55, 0.15));
        tex_mean = dot(soil_dusty, vec3(0.3, 0.55, 0.15));
        // crater floors darker, rims lighter, ejecta a shade off the plain (vertex colours are raw sRGB). The vertex colours change only
        // every few metres, so the feature's strength is frayed by noise: rims and ejecta break into the dust instead of a smooth smear
        float fray = 0.55 * lies_.b + 0.3 * fine(p * 0.45 + 5.0, mpx * 0.45) + 0.15 * fine(p * 2.1, mpx * 2.1);
        vec3 feature = pow(max(painted / ground_ref, vec3(0.0)), vec3(2.2 * mix(0.45, 1.55, fray)));
        c = g * feature * tex_gain;
    }
    // the patches of a few metres to a hundred, half as strong from high up; sand: darker and coarser, the ripples (below) lie on it; drift: pale fine dust
    float sand = soil.a, drift = mix(soil.b, 0.2, calm);
    float n = mix(0.5 * tones.g + 0.3 * fine(p * 0.15, mpx * 0.15) + 0.2 * fine(p * 0.9, mpx * 0.9), 0.5, calm);
    c *= (0.84 + 0.32 * n) * mix(0.7 + 0.6 * tones.r, 1.0, calm);
    c *= mix(vec3(1.0), vec3(1.15, 1.09, 1.03), drift * 0.8);
    c *= mix(vec3(1.0), vec3(0.78, 0.75, 0.77), mix(sand, 0.15, calm) * 0.65);
    float speck = tex_on < 1.0 && mpx < 0.2 ? step(0.93, noise(p * 6.0)) * (1.0 - smoothstep(0.05, 0.2, mpx)) * (1.0 - tex_on) : 0.0;
    c *= 1.0 - 0.35 * speck;
    vec3 up = (INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz;
    float slope = 1.0 - normalize(up).y;
    float bare = smoothstep(0.06, 0.3, slope) * (1.0 - 0.7 * tex_on);
    if (bare > 0.0) c = mix(c, rock_colour * (0.85 + 0.3 * (0.5 * tones.g + 0.3 * noise(p * 0.15) + 0.2 * noise(p * 0.9))), bare);
    // terrain slice 3: relief. A scarp's face (past ~15 deg) shows layered bedrock under the dust, darker and banded by height like the
    // scalloped-depression walls in HiRISE; the lows hold pale wind-blown fines, the crests are scoured a shade darker
#ifndef BANK
    float face = smoothstep(0.03, 0.12, slope);
    if (face > 0.01) {
        // the bands break up along the face (a broken phase and a patchy strength), so they never read as contour lines
        float strata = 0.5 + 0.5 * sin(world_pos.y * 3.1 + 9.0 * noise(p * 0.11 + 13.0) + 3.0 * noise(p * 0.7));
        float show = smoothstep(0.35, 0.75, noise(p * 0.05 + 29.0));
        c = mix(c, c * vec3(0.76, 0.70, 0.67) * (0.9 + 0.2 * strata * show), face * 0.8);
    }
#endif
    float low = smoothstep(1.5, -6.0, world_pos.y), crest = smoothstep(3.0, 10.0, world_pos.y);
    c *= mix(vec3(1.0), vec3(1.07, 1.05, 1.02), low * 0.6) * (1.0 - 0.08 * crest);
    if (far > 0.0) {
        // from high up the land shows: pale dust lies in the lows, the crests are swept darker
        float lie = smoothstep(-5.0, 7.0, world_pos.y);
        c *= mix(vec3(1.0), mix(vec3(1.09, 1.07, 1.04), vec3(0.87, 0.86, 0.87), lie), far);
    }

    // free pass 12-22: the textures' orange is nearly pure, so it went flat at noon, blood red in the evening and black under a blue night. Real
    // regolith is a dull rust: pull it towards its own grey, then give the plain a slow drift between pale butterscotch dust, rust and dark
    // basalt sand, tens to hundreds of metres across, so no zoom level is one colour
    {
        float glum = dot(c, vec3(0.3, 0.55, 0.15));
        c = mix(c, vec3(glum) * vec3(1.27, 1.03, 0.80), 0.72);
        float pale = 0.0, dark = 0.0;
        {
            float mac = 0.85 * tones.b + 0.15 * noise(p * 0.08 + 19.0);
            pale = smoothstep(0.55, 0.75, mac); dark = smoothstep(0.46, 0.26, mac);
        }
        if (far > 0.0) {
            // the broad shifts: several hundred metres along the wind, a third of that across, soft-edged. In a storm they make way for what really blows
            float broad = tones.a, bands = 1.0 - 0.85 * smoothstep(0.01, 0.15, storm);
            pale = mix(pale, max(0.95 * smoothstep(0.48, 0.8, broad) * bands, far_keep * pale), far);
            dark = mix(dark, max(0.9 * smoothstep(0.52, 0.2, broad) * bands, far_keep * dark), far);
        }
        c = mix(c, vec3(glum) * vec3(1.45, 1.20, 0.94) * 1.12, 0.6 * pale);
        c = mix(c, vec3(glum) * vec3(1.04, 0.89, 0.76) * 0.72, 0.65 * dark);
        c = (c - glum) + glum * mix(1.0, smoothstep(0.02, 0.42, glum) * 1.5 + 0.3, 0.35);
    }

    // open bedrock: flat pale slabs snapped apart, dark grime down the cracks, sand creeping over it from the edge in tongues and lying in the hollows
    vec2 bed_slope = vec2(0.0);
    float bed_open = 0.0;
#ifdef BEDROCK   // TerrainLayer draws the triangles that have any with this defined
    if (skirt < -0.02) {
        float fray = 0.46 * (noise(p * 0.21 + 91.0) - 0.5) + 0.34 * (noise(p * 0.63 + 17.0) - 0.5) + 0.16 * (fine(p * 2.3 + 5.0, mpx * 2.3) - 0.5);
        float lies = -skirt + fray;
        if (lies > 0.12) {
            mat2 lie_so = mat2(vec2(0.94, 0.34), vec2(-0.34, 0.94));
            // the dust's level: over all of it past the edge, further in it lies in the cracks and over the low and leaning slabs, here more, there less
            float level = max(bed_sand - 1.0 - (lies - 0.55) * 2.6, bed_sand - 1.0) + 1.1 * (noise(p * 0.37 + 5.0) - 0.5) + 0.5 * (noise(p * 1.3 + 9.0) - 0.5);
            vec3 l = lay_rock(p, lie_so, bed_slab_m, bed_high_m, bed_whole, level, c / grained, bed_colour, mpx, bed_seen, c, bed_slope);
            bed_open = l.x;
            grit_slope *= 1.0 - 0.75 * l.y;
            grit_slope *= 1.0 - bed_open;
        }
    }
#endif

#ifdef FAR
    if (bedded > 0.02) {
        // from out here the open rock is a pale stain with a frayed edge
        float lies = bedded + 0.46 * (noise(p * 0.21 + 91.0) - 0.5) + 0.34 * (noise(p * 0.63 + 17.0) - 0.5);
        bed_open = 0.62 * smoothstep(0.12, 0.62, lies);
        c = mix(c, c / grained * bed_colour * mix(0.95, 1.45, smoothstep(0.35, 0.65, fine(p * 0.33 + 3.0, mpx * 0.33))), bed_open);   // slabs swept clean and sand between them
    }
#endif

    // the yard: a broad, soft scuffing wherever people work about, the bright dust kicked off. What took a way
    // over the ground, wheels or boots, is drawn from the ways themselves, below
    float road = 0.0, track = 0.0, frost_cover = 0.0;
    vec2 buv = (p - base_origin) / base_size;
    vec4 base = buv.x > 0.0 && buv.y > 0.0 && buv.x < 1.0 && buv.y < 1.0 ? texture(base_map, buv) : vec4(0.0);
#ifdef BANK
    base.rb *= vec2(0.25, 0.0);   // nobody walks on a bank, and it stands out of the shade under the hull
    float feet = 0.0;
#endif
    {
        vec2 fq = p;
        if (mpx < 1.2) fq += (vec2(noise(p * 0.31 + 2.0), noise(p * 0.31 + 8.3)) - 0.5) * 1.1 * (1.0 - smoothstep(0.6, 1.2, mpx));
        vec2 zuv = (fq - zone_origin) / zone_size;
        bool in_zone = zuv.x >= 0.0 && zuv.y >= 0.0 && zuv.x <= 1.0 && zuv.y <= 1.0;
#ifndef BANK
        float feet = in_zone ? texture(wear_zone, zuv).g * 3.0 : 0.0;
#endif
        float yard = base.b * 1.15;   // round the buildings the ground was never left alone: crates dragged, legs levelled, boots
        float swept = 0.0;
        if (max(feet, yard) > 0.01) {
            float lvl = yard;
            swept = lvl;
            if (feet > 0.01) lvl = max(lvl, min(texture_bicubic(wear_zone, zuv).b * 3.0, 1.5));
            lvl *= 1.0 - 0.75 * smoothstep(0.35, 0.95, wear_dust);
            float wn = 0.6 * noise(p * 0.8 + 3.0) + 0.4 * noise(p * 2.7);
            float s = lvl + (wn - 0.5) * 0.45;
            c *= mix(vec3(1.0), vec3(0.70, 0.655, 0.64), smoothstep(0.25, 1.9, s) * mix(1.0, far_paths, far));
            float prints = smoothstep(0.1, 0.8, s) * (1.0 - smoothstep(1.2, 1.8, s));
            c *= 1.0 - 0.025 * prints;   // the prints themselves are where people really stepped: the ways' and PrintLayer's
            track = smoothstep(1.15, 1.45, s);
        }
        // further out the stones are too small to draw (LooseStones): what is left of them is the tone they give the ground together, a stony drift darker and greyer, dust bare and pale
        float together = smoothstep(stony_from.x, stony_from.y, mpx) * (1.0 - 0.85 * smoothstep(0.15, 0.8, mpx));   // from high up they are one with the plain
        if (together > 0.0) {
            thick = lies_.g;
            float flecks = clamp(thick * (0.25 + 0.9 * fine(p * 0.6 + 21.0, mpx * 0.6) + 0.6 * fine(p * 2.3, mpx * 2.3)), 0.0, 1.0);
            c *= mix(vec3(1.0), mix(stony_bare, stony_tone, flecks), together * (1.0 - smoothstep(0.15, 1.1, swept)) * (1.0 - 0.8 * bed_open));
        }
    }

    // ground levelled for a building (12-22): cut, filled and rolled, so its stones are pressed in, it is a shade browner than the bright dust,
    // and the blade's passes show as faint lines close in; the banks round it are the same soil lying loose
    float pad = 0.0;
    if (graded > 0.01) {
        float fg = graded + (noise(p * 1.7 + 19.0) - 0.5) * 0.25;
        pad = smoothstep(0.55, 0.8, fg);
        float loose = smoothstep(0.1, 0.4, fg) * (1.0 - pad);
        vec3 rolled = mix(vec3(tex_gain * 0.42) * ground_ref * ground_ref * vec3(1.9, 1.75, 1.7), c, 0.45);
        float pass = sin(p.y * 9.0 + 0.6 * noise(p * 0.8)) * (1.0 - smoothstep(0.03, 0.14, mpx));
        c = mix(c, rolled * (0.96 + 0.05 * pass + 0.08 * noise(p * 0.7)), 0.85 * pad);
        c = mix(c, c * vec3(0.8, 0.74, 0.72), 0.8 * loose);
    }

    // the ways wheels and boots took (real tracks, 24 Dec; docs/art-target/ground-wear-seven-stages.png): pressed into the same ground, one soft light, soft edges into the
    // grain. The wind's dust lies over it by wear_dust, thinner where something has gone by since; under it the hollows stay, softened
    vec2 worn_slope = vec2(0.0);
    vec2 crumb_slope = vec2(0.0);
    float pressed = 0.0;   // ground pressed flat close in: it has its own fine grain
#ifndef BANK
    vec2 wt = (p - wear_origin) / wear_tile_m;
    ivec2 wcell = ivec2(floor(wt));
    if (wear_on > 0.5 && wt.x > 0.0 && wt.y > 0.0 && all(lessThan(wcell, textureSize(wear_where, 0)))) {
        vec4 code = floor(texelFetch(wear_where, wcell, 0) * 255.0 + 0.5);
        float wfar = code.r + mod(code.g, 16.0) * 256.0 - 1.0, wnear = code.b - 1.0, wboot = code.a - 1.0;
        if (wfar >= 0.0) {
            float texel = wear_tile_m / wear_pixels;
            float lod = max(0.0, log2(max(mpx * 0.6, 1e-4) / texel));
            vec2 q = wt - vec2(wcell);
            float crisp = 1.0 - smoothstep(0.05, 0.2, mpx);
            if (crisp > 0.0) q += (vec2(noise(p * 9.0), noise(p * 9.0 + 31.0)) - 0.5) * (0.09 / wear_tile_m) * crisp;   // the edges crumble into the grain
            vec4 w0 = worn(q, wnear, wfar, lod);
            // a path close in: its edge cut sharp and ragged by the soles, its dust scuffed; further out the baked one is as good
            float path = 0.0, b_in = 0.0; vec2 path_slope = vec2(0.0);
#ifndef FAR
            float cut_in = wboot >= 0.0 ? 1.0 - smoothstep(0.05, 0.11, mpx) : 0.0;
            if (cut_in > 0.0) {
                vec2 bq = ((wt - vec2(wcell)) * wear_pixels + 4.0) / (wear_pixels + 8.0);
                vec4 b0 = textureLod(wear_boots, vec3(bq, wboot), lod);
                b_in = b0.r;
                if (b0.r > 0.02) {
                    float e = texel, be = e / wear_tile_m * wear_pixels / (wear_pixels + 8.0);
                    vec2 to = vec2(textureLod(wear_boots, vec3(bq + vec2(be, 0.0), wboot), lod).r - b0.r, textureLod(wear_boots, vec3(bq + vec2(0.0, be), wboot), lod).r - b0.r) / e;
                    float stage = b0.g * 7.0; int st = int(stage);
                    float rough = mix(boot_scuff[st], boot_scuff[st + 1], fract(stage)) * cut_in;
                    path = boot_in(p, b0.r, mpx) * cut_in;
                    float alone = b0.b * wear_dark, whole = min(0.32, alone / max(0.12, 1.0 / (1.0 + exp(-(b0.r - 0.5) * 2.0 * boot_edge_m / 0.04))));
                    float sc = scuffed(p);
                    float mine = mix(alone, whole * boot_in(p, b0.r, mpx) * (1.0 + 1.1 * rough * (0.5 - sc)), cut_in);
                    w0.r = (1.0 - (1.0 - w0.r * wear_dark) / max(0.5, 1.0 - alone) * (1.0 - mine)) / wear_dark;
                    float s = max(0.008, mpx);
                    float there = -0.006 * path + 0.014 * rough * path * sc;
                    vec2 px = p + vec2(s, 0.0), py = p + vec2(0.0, s);
                    float ix = boot_in(px, b0.r + to.x * s, mpx) * cut_in, iy = boot_in(py, b0.r + to.y * s, mpx) * cut_in;
                    path_slope = vec2(-0.006 * ix + 0.014 * rough * ix * scuffed(px), -0.006 * iy + 0.014 * rough * iy * scuffed(py)) - there;
                    path_slope *= clamp(stage - 1.0, 0.0, 1.0) * smoothstep(0.04, 0.12, whole) / s;   // no edge where there is no trodden ground to end
                }
            }
#endif
            float lies = smoothstep(0.01, 0.10, w0.r + abs(w0.g - 0.5));
            if (lies > 0.0) {
                float dust = wear_dust * (1.0 - w0.b), late = w0.a, dark = w0.r * wear_dark;
                // a track goes from relief to a soft dark line while it is still a few pixels wide: its lit and shaded edges were what broke into dashes
                float relief = 1.0 - smoothstep(track_relief.x, track_relief.y, mpx);
                // (only the faint ones: a trodden path is dark enough), and every way eases as the ground about it calms down
                dark *= (1.0 + track_relief.z * (1.0 - relief) * (1.0 - smoothstep(0.12, 0.50, w0.r))) * mix(1.0, far_paths, smoothstep(0.10, 0.45, mpx));
#ifndef FAR
                if (relief > 0.0) {
                    float e = max(texel, mpx) * 0.5 / wear_tile_m;
                    vec4 dx = worn(q + vec2(e, 0.0), wnear, wfar, lod) - worn(q - vec2(e, 0.0), wnear, wfar, lod);
                    vec4 dy = worn(q + vec2(0.0, e), wnear, wfar, lod) - worn(q - vec2(0.0, e), wnear, wfar, lod);
                    float per = 1.0 / (2.0 * e * wear_tile_m);
                    worn_slope = vec2(dx.g, dy.g) * wear_high_m * per + path_slope;
                    if (wear_dust > 0.35) {
                        // under the dust only the softened hollow; what went by since cut its own sharp edge into the dust
                        float e2 = 0.5 / wear_tile_m;
                        vec2 soft = vec2(worn(q + vec2(e2, 0.0), -1.0, wfar, 2.0).g - worn(q - vec2(e2, 0.0), -1.0, wfar, 2.0).g, worn(q + vec2(0.0, e2), -1.0, wfar, 2.0).g - worn(q - vec2(0.0, e2), -1.0, wfar, 2.0).g) * wear_high_m;
                        float k = smoothstep(0.35, 0.9, wear_dust);
                        // boots only scuff it aside: no wall of dust stands beside a path
                        float feet = smoothstep(0.02, 0.2, b_in);
                        worn_slope = mix(worn_slope, soft * mix(3.0, 2.3, feet), dust * k) - vec2(dx.b, dy.b) * mix(0.03, 0.013, feet) * per * k;
                    }
                    worn_slope *= relief * min(1.0, 0.3 / max(length(worn_slope), 1e-4)) * mix(1.0, 0.55, smoothstep(0.02, 0.10, mpx));   // no edge in dust stands steeper
                }
#endif
                float packed = smoothstep(0.12, 0.5, w0.r) * (1.0 - dust);
                c *= mix(1.0, clamp(tex_mean / max(tex_lum, 0.02), 0.6, 1.7), 0.55 * packed * tex_on);   // ground pressed flat shows less of the loose stones
#ifndef FAR
                pressed = smoothstep(0.02, 0.12, w0.r) * (1.0 - smoothstep(0.06, 0.16, mpx)) * (1.0 - 0.6 * dust);
                if (pressed > 0.0) {
                    float cr = crumbs(p, mpx) - 0.5, cs = max(0.012, mpx);
                    crumb_slope = (vec2(crumbs(p + vec2(cs, 0.0), mpx), crumbs(p + vec2(0.0, cs), mpx)) - 0.5 - cr) * pressed_high_m * pressed * (1.0 - 0.75 * path) / cs;
                    c *= 1.0 + wear_grain * pressed * (1.0 - 0.5 * late) * cr;
                    // half worn, the tone goes crumb by crumb, not in one soft smear: that is what an edge is made of. A path has its own
                    dark *= max(0.0, 1.0 + (1.0 - path) * 5.0 * cr * pressed * (1.0 - smoothstep(0.35, 0.60, w0.r)));
                }
#endif
                vec3 bare = c;
                c *= 1.0 - vec3(0.9, 1.0, 1.05) * dark * (1.0 - dust);
                // the dust: its own sharp grain, a shade paler than the ground
                float grain = mpx < 0.09 ? (noise(p * 31.0) + noise(p * 14.0 + 7.0) - 1.0) * (1.0 - smoothstep(0.02, 0.09, mpx)) : 0.0;
                c *= 1.0 + (dust_colour + dust_grain * grain) * dust * lies;
                // and the bed under it lies a little in its own shade
                c *= 1.0 - 0.14 * dust * smoothstep(0.35, 0.9, wear_dust) * clamp((0.5 - w0.g) * wear_high_m / 0.035, 0.0, 1.0);
                if (late > 0.01) {
                    // past a road: fine dust drifts over the bed, and at the end the old hard crust shows, worn bare in patches
                    float drift2 = 0.6 * noise(p * 0.55 + 3.0) + 0.4 * noise(p * 1.7 + 9.0);
                    float lie = smoothstep(0.42, 0.75, drift2 + 0.12 * late) * late * (1.0 - dust);
                    c = mix(c, bare * vec3(0.90, 0.95, 0.99) * (1.0 + 0.6 * dust_grain * grain), 0.42 * lie);
#ifndef FAR
                    // bedrock (Ivo, 24 Dec: broken rock, not dried mud): flat slabs snapped apart, a hair higher or lower than one another, the sand lying in the gaps and
                    // creeping over whole parts of them. In a path it is finer
                    bool in_path = b_in > 0.02;
                    float open = (in_path ? smoothstep(0.05, 0.25, late) : smoothstep(0.40, 0.90, late)) * (1.0 - dust);
                    if (open > 0.0) {
                        float crust_m = in_path ? path_crust_m : wear_crust_m, cpx = mpx / crust_m, high_m = crust_high_m * (in_path ? 0.75 : 1.0);
                        // where the rock lies above the sand: on a road in patches of its own, in a path in long ones that follow it, more of them the older it is (WearBake.RockOf)
                        float runs = -floor(code.g / 16.0) * 0.19635;   // the way the path runs (WearLayer.Runs): its patches stretch along it, the breaks cross it aslant
                        vec2 along = in_path ? mat2(vec2(cos(runs), -sin(runs)), vec2(sin(runs), cos(runs))) * p : p;
                        float where_ = in_path ? 0.585 + 0.70 * (late - 0.5) + 0.42 * (noise(along / path_patch_m + 23.0) - 0.5) + 0.14 * (noise(along * 3.1 / path_patch_m + 3.0) - 0.5)
                            : 0.60 * noise(p * 0.45 + 57.0) + 0.28 * noise(p * 1.4 + 23.0) + 0.12 * noise(p * 5.0 + 3.0) + 0.16 * late - 0.03;
                        if (where_ > 0.50) {
                            float lie_at = runs + path_crust_turn, torn = in_path ? path_whole : 0.0;
                            mat2 lies_so = in_path ? mat2(vec2(cos(lie_at), -sin(lie_at)), vec2(sin(lie_at), cos(lie_at))) : mat2(vec2(0.88, 0.47), vec2(-0.47, 0.88));
                            float level = -(where_ - 0.585) * 4.5 + crust_sand - 0.75 + 0.5 * (noise(p * 0.9 / crust_m + 5.0) - 0.5) + 0.3 * (noise(p * 2.6 / crust_m) - 0.5);
                            vec3 was = c, plain = bare / grained; vec2 sl;
                            vec3 l = lay_rock(p, lies_so, crust_m, high_m, torn, level, plain, vec3(1.04, 1.16, 1.29), mpx, vec2(0.05, 0.15), c, sl);
                            float bare_ = open * l.x;
                            c = mix(was, c, open * max(l.x, l.y) * wear_crust);
                            crumb_slope *= 1.0 - 0.75 * bare_;
                            bed_slope = sl * open; grit_slope *= 1.0 - open * max(l.x, 0.85 * l.y);
                        }
                    }
#endif
                }
                // the sheet's one soft light, from where the sun stands: at noon the sun itself throws no relief
                float al = length(sky_sun.xz);
                if (al > 1e-3) c *= clamp(1.0 - dot(worn_slope + crumb_slope, sky_sun.xz / al) * wear_soft_light * (1.0 - night), 0.6, 1.4);
                road = max(road, smoothstep(0.10, 0.36, w0.r) * (1.0 - 0.5 * dust));
            }
        }
    }

#endif
    // patterned ground (polygon troughs over ground ice): wobbly, soft, broken troughs with a little mound in each polygon, never a paving of
    // straight lines. The patch's edge is frayed by noise so it melts into the plain instead of stopping on a circle
    float trough = 0.0, poly_w = 0.0;
    vec2 poly = vec2(1.0, 0.5);
    float flat_wear = 1.0 - max(max(road, 0.6 * track), 0.9 * pad);
    if (pattern.x > 0.01) {
        vec2 q = p / pattern.y;
        q += (vec2(noise(q * 1.3 + 5.0), noise(q * 1.3 + 9.0)) - 0.5) * 0.45 + (vec2(noise(q * 4.7), noise(q * 4.7 + 3.0)) - 0.5) * 0.1;
        float px = length(fwidth(q));
        poly = cell_edge(q);
        float wid = mix(0.05, 0.13, noise(q * 1.9 + 1.0));                    // the trough's width wanders along it (1-2 m on a 10-20 m polygon)
        float gap = smoothstep(0.18, 0.45, noise(q * 0.9 + 17.0));            // and some troughs silt up and fade out
        // seen from further out the trough is drawn as wide as a pixel or two but no darker in sum (its ink is kept, spread over the
        // pixel), and the polygons lean on their tint and mounds instead: from orbit patterned ground reads as a soft mottle, not cracks
        float spread = max(wid, 1.5 * px);
        float ink = wid / spread;
        float far_poly = smoothstep(0.01, 0.08, px);                          // ~100 px a cell down to ~12: the lines hand over to the mottle
        // a swale, not a crack: a soft floor and a wide shallow shoulder
        trough = (0.4 * (1.0 - smoothstep(0.0, spread, poly.x)) * ink + 0.6 * (1.0 - smoothstep(0.0, 2.5 * wid + 2.0 * px, poly.x)) * mix(1.0, ink, 0.5))
            * gap * mix(1.0, 0.45, far_poly) * (1.0 - smoothstep(0.2, 0.5, px));
        poly_w = smoothstep(0.1, 0.55, pattern.x + (noise(p * 0.04 + 2.0) - 0.5) * 0.5) * flat_wear;
        // each polygon a shade apart and its middle a touch paler (its mound catches the light); stronger from afar, where it carries the pattern
        float mound = smoothstep(0.05, 0.35, poly.x);
        c *= 1.0 + ((poly.y - 0.5) * mix(0.07, 0.1, far_poly) + mix(0.04, 0.07, far_poly) * mound) * poly_w;
        // the trough: shade and a little darker fill, never a black line
        c = mix(c, c * mix(vec3(0.74, 0.7, 0.68), crack_colour / max(ground_ref, vec3(0.05)), 0.3), trough * poly_w * 0.85);
    }

#ifndef BANK
    // the loose stones once they are too small to draw: the same ones, in the same places, from the picture of them all. It holds their shape only: the light is the sun's of the moment
    {
        float there = smoothstep(far_stones_seen.x, far_stones_seen.y, mpx);
        vec2 at = (p - far_stones_corner) / far_stones_m;
        if (there > 0.0 && at.x > 0.0 && at.y > 0.0 && at.x < 1.0 && at.y < 1.0) {
            there *= textureLod(far_stones_in, at, 0.0).r * flat_wear * (1.0 - smoothstep(0.15, 1.0, base.b * 1.15)) * (1.0 - 0.7 * bed_open);
            float lod = max(0.0, log2(mpx * 1.15 / far_stones_px));
            float al = length(sky_sun.xz), step_m = 0.55 * far_stones_px * exp2(lod);
            vec2 sun = al > 1e-3 ? sky_sun.xz / al : vec2(0.0), off = sun * step_m / far_stones_m;
            vec2 to_sun = textureLod(far_stones, at + off, lod).rg, from_sun = textureLod(far_stones, at - off, lod).rg, about = textureLod(far_stones, at, clamp(4.6, lod + 1.5, lod + 3.0)).rg;
            // as the picture shrinks its stones melt together: what is left of them against the ground about them is raised again
            float raise = min(1.0 + far_stones_keep.x * lod, far_stones_keep.y);
            float cover = clamp(about.r + (0.5 * (to_sun.r + from_sun.r) - about.r) * raise, 0.0, 1.0), rises = (to_sun.g - from_sun.g) * raise / (2.0 * step_m);
            c *= mix(vec3(1.0), mix(far_stones_bare, far_stones_lag, smoothstep(far_stones_lag_from.x, far_stones_lag_from.y, about.r * (1.0 + 0.35 * smoothstep(1.0, 2.3, lod)) * (0.55 + 0.9 * fine(p * 0.23 + 7.0, mpx * 0.23)))), there * mix(far_stones_lag_seen.z, 1.0, smoothstep(far_stones_lag_seen.x, far_stones_lag_seen.y, mpx)));
            c *= mix(vec3(1.0), far_stones_tone, there * cover);
            // the seam about their feet and their shadow in one: the picture again, moved away from the light by as far as it stands low. Less of it from high up, or the plain turns spotty
            vec2 lee = light_way.xz * (far_stones_seam.y / max(light_way.y, 0.2)) * (1.0 - night) / far_stones_m;
            float under = clamp(about.r + (textureLod(far_stones, at + lee, lod + far_stones_seam.z).r - about.r) * raise, 0.0, 1.0);
            c *= mix(vec3(1.0), vec3(0.16, 0.10, 0.08), far_stones_seam.x * seat_now * there * (1.0 - 0.65 * smoothstep(0.3, 2.0, lod)) * smoothstep(0.02, 0.75, under) * (1.0 - 0.6 * cover));
            c *= clamp(1.0 - rises * (rises > 0.0 ? far_stones_stand.y : far_stones_stand.x) * there * (1.0 - night), 0.35, 1.5);
        }
    }
#endif

    // wind ripples in the coarse sand: low crests a few metres apart, bending and forking, their tops pale with dust (Curiosity's Rocknest and
    // the bright ripples on every orbital picture of a plain). Only where the sand lies thick, and never on trodden ground
    float ripples = 0.0;
    float level = flat_wear * (1.0 - bed_open) * (1.0 - smoothstep(0.02, 0.08, slope));
    float sandy = smoothstep(0.25, 0.8, sand) * level * (1.0 - smoothstep(ripple_old.x, ripple_old.y, mpx));
    if (sandy > 0.01) {
        float along = wind_p.y, across = wind_p.x;   // the one wind
        float phase = across * 1.75 + 5.0 * noise(vec2(along * 0.045, across * 0.09)) + 1.6 * noise(p * 0.23 + 3.0);
        ripples = pow(0.5 + 0.5 * sin(phase), 1.7) * sandy * (0.35 + 0.65 * smoothstep(0.25, 0.6, noise(p * 0.16 + 9.0)));
        c *= mix(vec3(1.0), vec3(1.30, 1.22, 1.12), ripples) * (1.0 - 0.10 * sandy);
    }
    // and all over the open ground the wind's own, one direction, two sizes: gentle backs, steep dark lee sides (NASA PIA20755, Curiosity at Namib dune)
    vec2 ripple_slope = vec2(0.0);
#ifndef BANK
    if (lies_.r * level > 0.02) {
        vec2 much = vec2(max(seen(ripple_seen_1, mpx), ripple_close * (1.0 - smoothstep(ripple_seen_1.x, ripple_seen_1.y, mpx))), seen(ripple_seen_2, mpx))
            * smoothstep(0.10, 0.60, lies_.r + 0.45 * (fine(p * 0.19 + 41.0, mpx * 0.19) - 0.5)) * level * (1.0 - 0.6 * smoothstep(0.1, 0.9, base.b))
            * (1.0 - texture(sheet_camp, suv).r) * (0.2 + 0.8 * smoothstep(0.35, 0.7, noise(p * 0.028 + 23.0))) * (1.0 - smoothstep(0.1, 0.5, pattern.x));
        vec3 r = vec3(0.0);
        if (much.x > 0.01) r += blown(wind_p, ripple_m.x) * much.x;
        if (much.y > 0.01) r += blown(wind_p + 37.0, ripple_m.y) * much.y;
        float al = length(sky_sun.xz), lit = al > 1e-3 ? dot(wd, sky_sun.xz / al) : 0.0;
        // fake depth: the soft light by where the sun stands, and whatever it does a dark lee and a pale crest
        c *= clamp(1.0 - r.x * 0.16 * lit * ripple_steep * (1.0 - night), 0.55, 1.45);
        c *= mix(vec3(1.0), vec3(0.62, 0.58, 0.58), min(1.0, r.y) * ripple_lee * (1.0 - 0.5 * night));
        c *= mix(vec3(1.0), vec3(1.30, 1.24, 1.16), min(1.0, r.z) * ripple_crest);
        ripple_slope = wd * r.x * 0.10 * ripple_stand;
    }
#endif

    // relief the mesh is too coarse for (metres), each fading by the pixel's size. The loose stones are meshes of their own (LooseStones)
    // a track is trodden flat, a road graded smooth (what a way's edge does to it is in the last step: a height that stops short at a line would stand there as a step)
    float flat_h = 1.0 - max(0.6 * track, 0.9 * pad);
    float ripple = (1.0 - smoothstep(0.08, 0.3, mpx)) * flat_h;
    float h = ripple > 0.0 ? 0.05 * noise(p * 0.9 + 2.0) * ripple : 0.0;
    h += 0.09 * ripples;
    h += (0.04 * smoothstep(0.0, 0.4, poly.x) - 0.05 * trough) * poly_w * (1.0 - smoothstep(0.1, 0.5, mpx));   // polygons mound, troughs sag
    vec2 dome = worn_slope * wear_relief + bed_slope + ripple_slope + grit_slope * flat_h * (1.0 - 0.8 * road);   // the stones' own slope, worked out exactly: read from neighbouring pixels it came out in steps
    if (pressed > 0.0) h += pressed_high_m * pressed * (crumbs(p, mpx) - 0.5);   // about its mean: no step where it ends
    // the morning frost: thin water ice in the cold traps first (polygon troughs, crater floors, pole-facing slopes, the lee of every pebble),
    // then a patchy rime over the open plain at its fullest; never a white sheet, and the ground's own colour shows through it
    if (frost > 0.002) {
        float hollow = clamp(trough * poly_w * 2.2 + 0.6 * smoothstep(0.97, 0.8, dot(painted / ground_ref, vec3(0.3, 0.55, 0.15))), 0.0, 1.0);
        float pole = 0.7 * smoothstep(0.01, 0.12, -normalize(up0).z);   // north faces away from the sun all day here
        float patchy = 0.6 * noise(p * 0.09 + 71.0) + 0.4 * noise(p * 1.3 + 13.0);
        float grains = noise(p * 7.0 + 3.0) * (1.0 - smoothstep(0.05, 0.3, mpx)) + 0.5 * smoothstep(0.05, 0.3, mpx);
        float trap = max(hollow, pole);
        float cover = smoothstep(0.0, 0.6, frost) * trap * smoothstep(0.15, 0.55, patchy + 0.3 * trap) * 0.65
            + smoothstep(0.45, 1.0, frost) * (0.12 + 0.22 * smoothstep(0.4, 0.8, patchy));   // the open plain: a thin rime, the ground through it
        cover = clamp(cover * mix(0.6, 1.0, grains), 0.0, 0.6);
        c = mix(c, frost_colour * mix(0.85, 1.0, grains), cover);
        frost_cover = cover;
    }

    // a dust storm: long pale streaks of blowing dust run over everything along the wind, a few metres to a hundred long, and the ground
    // under the dust goes flatter and paler. From high up those are too small to see: there whole plumes, hundreds of metres long, blow over the land, from the storm's first day
    float gust = 0.0;
    if (storm > 0.01) {
        mat2 to_wind = mat2(vec2(wd.x, -wd.y), vec2(wd.y, wd.x));     // x along the wind, y across it
        vec2 sp = to_wind * (p - storm_blown);
        float plume = noise(sp * vec2(0.012, 0.07) + 3.0);            // ~80 m long, ~15 m wide
        float wisp = noise(sp * vec2(0.05, 0.35) + 9.0);               // ~20 m by 3 m inside them
        float streak = smoothstep(0.4, 0.8, plume) * (0.55 + 0.45 * wisp);
        gust = smoothstep(0.2, 0.8, plume) * smoothstep(0.3, 0.75, wisp);   // what dims a lamp at night: the wisps (yard_light.gdshader has the same)
        // gusts: broad fronts that run through a little faster than the dust they lift, so it thickens and thins again every quarter of a minute or so
        float blow = smoothstep(0.30, 0.72, noise(to_wind * (p - storm_blown * 1.3) * vec2(0.0065, 0.0040) + 27.0));
        streak *= mix(0.80, 1.35, blow);
        float lum = dot(c, vec3(0.3, 0.55, 0.15));
        c = mix(c, mix(vec3(lum), c, 0.6) * 0.9 + storm_dust * 0.08, 0.25 * storm);    // the dust in the air flattens the ground
        c = mix(c, storm_dust * 1.05, streak * storm * 0.45);
#ifndef FAR
        // and low over the ground thin snakes of it, a hand or two wide and many metres long: they wind as they run, bend round whatever stands there
        // (the yard's own soft edge says which way is out) and leave its lee bare. Gone before they are too thin to draw
        float thin = (1.0 - smoothstep(0.10, 0.26, mpx)) * storm;
        if (thin > 0.01) {
            vec2 off = vec2(-wd.y, wd.x) * 2.2 / base_size, up_ = wd * 3.5 / base_size;
            float left = textureLod(base_map, buv - off, 0.0).b, right = textureLod(base_map, buv + off, 0.0).b, before = textureLod(base_map, buv - up_, 0.0).b;
            vec2 q = to_wind * (p - storm_blown * 1.7);
            float side = dot(p, vec2(-wd.y, wd.x));
            q.y += 2.2 * (noise(vec2(dot(p, wd) * 0.045, side * 0.06) + 5.0) - 0.5) + 0.9 * (noise(vec2(dot(p, wd) * 0.16, side * 0.11) + 51.0) - 0.5) + 2.4 * (right - left);
            float vein = 1.0 - abs(2.0 * noise(q * vec2(0.040, 0.62) + 63.0) - 1.0), vein2 = 1.0 - abs(2.0 * noise(q * vec2(0.075, 1.35) + 19.0) - 1.0);
            float snake = smoothstep(0.72, 0.99, vein) + 0.55 * smoothstep(0.74, 0.99, vein2);
            snake *= smoothstep(0.30, 0.70, noise(q * vec2(0.055, 0.16) + 88.0)) * mix(0.35, 1.0, blow) * (1.0 - 0.75 * smoothstep(0.25, 0.85, max(before, base.b)));
            c = mix(c, storm_dust * vec3(1.9, 2.9, 4.6), min(snake, 1.0) * thin * 0.70);
        }
#endif
        if (far > 0.0) {
            vec2 hp = to_wind * (p - storm_blown * storm_aloft);
            hp.y += 70.0 * noise(hp * vec2(0.0035, 0.006) + 13.0);                                             // they snake
            float big = 0.62 * noise(hp * vec2(0.0026, 0.0125) + 41.0) + 0.38 * noise(hp * vec2(0.0075, 0.036) + 23.0);
            float torn = 0.7 + 0.3 * noise(sp * vec2(0.02, 0.11) + 5.0);
            float rising = smoothstep(0.0, 0.12, storm);
            c = mix(c, storm_dust * vec3(1.02, 1.0, 0.98), smoothstep(0.47, 0.74, big) * torn * far * rising * 0.50);
            c *= 1.0 - 0.16 * smoothstep(0.46, 0.26, big) * far * rising;                                        // and between them the ground lies darker
        }
    }

    // the ice map: the survey's heatmap (slate dry ground, cyan icy soil, white dense ice) where the rover has mapped; unmapped ground is
    // veiled grey under the overlay, so the player sees where the survey still has to go. Off the overlay only the mapped deposits show, as a
    // faint frost: buried ice is not seen from the surface, but the player has mapped it
    vec3 ice_glow = vec3(0.0);
    if (ice_on > 0.001 || ice_full > 0.001) {
        vec2 iq = (p - ice_origin) / ice_size + (vec2(noise(p * 0.07 + 2.0), noise(p * 0.07 + 8.0)) - 0.5) * (8.0 / ice_size);
        vec4 ice = texture(ice_map, iq);
        float known = smoothstep(0.25, 0.75, ice.g);
        float t = ice.r;
        // slate dry ground, a dim teal for the shallow field (to about 4%), bright cyan for icy soil patches (5 to 13%), white for dense ice
        vec3 ramp = t < 0.32 ? mix(vec3(0.2, 0.22, 0.27), vec3(0.2, 0.42, 0.48), t / 0.32)
            : t < 0.6 ? mix(vec3(0.2, 0.42, 0.48), vec3(0.15, 0.9, 1.0), (t - 0.32) / 0.28) : mix(vec3(0.15, 0.9, 1.0), vec3(1.0), (t - 0.6) / 0.4);
        float a = known * (0.4 + 0.55 * t);
        float lum = dot(c, vec3(0.3, 0.55, 0.15));
        vec3 veiled = mix(c, vec3(lum) * 0.45, 0.88);
        vec3 full = mix(mix(veiled, c, known), ramp, a);
        float edge = (smoothstep(0.25, 0.5, ice.b) - smoothstep(0.5, 0.75, ice.b)) * known;   // a deposit's outline
        full = mix(full, vec3(1.0, 0.95, 0.6), edge * 0.7);
        float rim = (smoothstep(0.2, 0.5, ice.g) - smoothstep(0.5, 0.8, ice.g));               // the edge of the mapped ground
        full = mix(full, vec3(0.55, 0.8, 1.0), rim * 0.35);
        float faint = known * smoothstep(0.3, 0.6, ice.b) * ice_on * (0.25 + 0.2 * noise(p * 0.3));
        vec3 soft = mix(c, vec3(0.86, 0.92, 0.98) * (0.8 + 0.3 * tex_lum), faint);
        c = mix(soft, full, ice_full);
        ice_glow = ramp * a * ice_full * 0.5;   // lit by the orange sky alone the blue ramp reads as pink
    }

    vec3 plan_glow = vec3(0.0);
    if (plan_on > 0.01) {
        float deg = degrees(acos(clamp(normalize(up0).y, 0.0, 1.0)));
        float no = smoothstep(0.5, 0.8, 1.0 - clamp(COLOR.a, 0.0, 1.0));
        vec3 tint = mix(vec3(0.95, 0.7, 0.2), vec3(0.85, 0.08, 0.05), no);
        float a = max(0.28 * smoothstep(5.0, 14.0, deg), 0.5 * no) * plan_on;
        c = mix(c, tint, a);
        // contours: thin every half metre, stronger every two, gone where they would crowd into a smear
        float hh = (world_pos.y + 0.25) * 2.0, fw = clamp(fwidth(hh), 0.0, 4.0);
        float thin = fw < 1e-5 ? 0.0 : (1.0 - smoothstep(0.6, 1.6, min(abs(fract(hh - 0.5) - 0.5) / fw, 9.0))) * (1.0 - smoothstep(0.12, 0.35, fw));
        float hb = hh * 0.25, fb = fw * 0.25;
        float thick = fw < 1e-5 ? 0.0 : (1.0 - smoothstep(0.9, 2.2, min(abs(fract(hb - 0.5) - 0.5) / fb, 9.0))) * (1.0 - smoothstep(0.12, 0.35, fb));
        float line = max(0.3 * thin, 0.6 * thick) * plan_on;
        c = mix(c, vec3(1.0, 0.93, 0.8), line);
        plan_glow = 0.08 * tint * a + 0.08 * vec3(1.0, 0.93, 0.8) * line;
    }

    // ice just under the surface: paler dust over all of it, and islands of bare ice where the wind has got through, a stride to a few metres
    // across, a little sunk, sharp-edged, dust lying on them. The field's straight edges (base.a) only thin them out, so none is to be seen
    if (base.a > 0.02) {
        float broad = noise(p * 0.11 + 3.0), lump = noise(p * 0.46 + 13.0), chip = noise(p * 1.5 + 7.0), grain = noise(p * 5.2);
        float field = smoothstep(0.15, 0.95, base.a + 0.5 * (broad - 0.5));
        float body = 0.5 * lump + 0.24 * broad + 0.19 * chip + 0.07 * grain;                 // about 0.2 to 0.8
        float edge = mix(0.80, 0.52, field), soft = 0.012 + 0.10 * smoothstep(0.02, 0.4, mpx);
        float isle = smoothstep(edge, edge + soft, body);
        float lip = smoothstep(edge - 0.05, edge, body) * (1.0 - isle);                      // the dust's cut edge round it, in its own shade
        float dusty = smoothstep(0.42, 0.68, noise(vec2(dot(p, vec2(0.36, 0.93)) * 0.35, dot(p, vec2(0.93, -0.36)) * 1.1) + 29.0));
        float crack = (1.0 - smoothstep(0.0, 0.035 + mpx, cell_edge(p * 0.55 + 0.7 * vec2(chip, lump)).x)) * (1.0 - smoothstep(0.08, 0.3, mpx));
        vec3 bare_ice = mix(vec3(0.40, 0.47, 0.52), vec3(0.66, 0.69, 0.70), clamp((body - edge) * 5.0 + 0.4 * grain, 0.0, 1.0)) * (1.0 - 0.35 * crack)
            * (1.0 - 0.38 * (1.0 - smoothstep(edge + soft, edge + soft + 0.035, body)));   // in the shade of its own rim
        c = mix(c, c * 1.18 + vec3(0.035, 0.035, 0.04), 0.7 * field * (0.5 + 0.5 * broad));
        c *= 1.0 - 0.42 * lip;
        // by night the only light is blue, and ice that gives all of it back glows like a pool: held down to what the plain round it shows
        c = mix(c, mix(bare_ice, c * 1.25, 0.65 * dusty) * mix(vec3(1.0), vec3(0.34, 0.26, 0.20), night), isle * 0.95);
        frost_cover = max(frost_cover, isle * (1.3 - dusty));
        h += (-0.07 * isle + 0.02 * isle * chip) * (1.0 - smoothstep(0.1, 0.4, mpx));
    }
#ifdef BANK
    {
        // dug soil: lumps and crumbs, the hollows between them darker
        vec2 q = p;
        float lumps = 0.55 * fine(q * 5.5, mpx * 5.5) + 0.30 * fine(q * 13.0 + 4.0, mpx * 13.0) + 0.15 * fine(q * 31.0 + 9.0, mpx * 31.0);
        float dug = min(1.0, length(UV2));   // 0: not dug at all, dust the wind left there (LockLayer's platforms)
        h += mix(0.014, 0.075, dug) * lumps * (1.0 - smoothstep(0.03, 0.10, mpx));
        c *= mix(vec3(0.80 + 0.14 * lumps), vec3(1.10, 0.98, 0.88) * (0.66 + 0.68 * lumps), dug);
    }
#endif
    // against a building the ground is in its shade
    c *= 1.0 - 0.55 * base.r;

    // bump from h (surface gradient): no tangents needed, NORMAL is in view space
    vec3 dpdx = dFdx(VERTEX), dpdy = dFdy(VERTEX);
    vec3 r1 = cross(dpdy, NORMAL), r2 = cross(NORMAL, dpdx);
    float det = dot(dpdx, r1);
    vec3 grad = sign(det) * (dFdx(h) * r1 + dFdy(h) * r2) * (1.0 - 0.8 * road);
    NORMAL = normalize(abs(det) * NORMAL - grad);
    NORMAL = normalize(NORMAL - (VIEW_MATRIX * vec4(dome.x, 0.0, dome.y, 0.0)).xyz);
    c = mix(c, haze_colour, smoothstep(0.0, 1.0, skirt));
    ALBEDO = c;
    EMISSION = ice_glow + plan_glow + mix(c, vec3(dot(c, vec3(0.3, 0.55, 0.15))), 0.55) * base_light * base.g * night * 2.9 * (1.0 - murk * murk_shade * gust);   // the Ice overlay reads at night too
    ROUGHNESS = mix(mix(0.97, 0.86, road), 0.7, frost_cover);
    SPECULAR = 0.2;
}
