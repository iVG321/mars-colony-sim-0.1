// The skin of broken Mars rock, worked out from a place on it and nothing else (loose stones, the map's rocks): beds it breaks along, so its sides show
// layers; faces broken off at all angles with chips on them, grain close in, dust on whatever looks up. Only where a pixel is small enough to see it: a stone a few pixels wide costs a plain colour.
uniform vec3 rock_dust : source_color = vec3(0.56, 0.37, 0.25);
uniform float rock_dusty = 0.7;      // how much of the dust lies on a face that looks straight up
uniform float rock_beds = 2.6;       // how much finer it breaks across its beds than along them
uniform vec2 rock_faces = vec2(0.55, 0.4);   // how far its broken faces lean, the big ones and the chips on them
uniform float rock_cracks = 0.3;     // how dark the edges between them are
uniform float rock_most_m = 0.35;     // a bigger rock's broken faces are no bigger than on one of this radius
uniform float rock_grit = 0.25;      // and how rough the grain on it
// a rock of a wider radius than rock_big_m is broken big (boulder_skin)
uniform float rock_big_m = 0.45;
uniform vec4 boulder_crack = vec4(0.62, 0.022, 0.55, 0.5);   // its few long cracks: how many cross a radius, how wide against it, how much of them is there, how dark
uniform vec3 boulder_beds = vec3(5.0, 0.16, 0.30);           // its layers: how many to a radius, how much they differ in tone, how far they stand out of its sides
uniform vec2 boulder_faces = vec2(0.10, 0.10);               // how far the blocks between the cracks lean, and how uneven they are
uniform vec2 boulder_chips = vec2(0.055, 0.30);              // how wide its edges are chipped, against its radius, and how pale the fresh rock is there
uniform float boulder_dust = 0.8;                            // how thick the dust lies on what looks up

float skin_hash(vec3 p) { p = fract(p * vec3(0.1031, 0.1030, 0.0973)); p += dot(p, p.yxz + 33.33); return fract((p.x + p.y) * p.z); }
// smooth noise and its slope
vec4 skin_noise(vec3 x) {
    vec3 i = floor(x), f = fract(x), u = f * f * (3.0 - 2.0 * f), d = 6.0 * f * (1.0 - f);
    float a = skin_hash(i), b = skin_hash(i + vec3(1, 0, 0)), c = skin_hash(i + vec3(0, 1, 0)), e = skin_hash(i + vec3(1, 1, 0));
    float g = skin_hash(i + vec3(0, 0, 1)), h = skin_hash(i + vec3(1, 0, 1)), k = skin_hash(i + vec3(0, 1, 1)), l = skin_hash(i + vec3(1, 1, 1));
    float k1 = b - a, k2 = c - a, k3 = g - a, k4 = a - b - c + e, k5 = a - c - g + k, k6 = a - b - g + h, k7 = -a + b + c - e + g - h - k + l;
    return vec4(a + k1 * u.x + k2 * u.y + k3 * u.z + k4 * u.x * u.y + k5 * u.y * u.z + k6 * u.z * u.x + k7 * u.x * u.y * u.z,
        d * vec3(k1 + k4 * u.y + k6 * u.z + k7 * u.y * u.z, k2 + k5 * u.z + k4 * u.x + k7 * u.z * u.x, k3 + k6 * u.x + k5 * u.y + k7 * u.x * u.y));
}

// Broken faces: space in uneven cells, each with a face of its own. The way the nearest one leans (xyz, -1 to 1) and its number; near: how close by the next one is, 0 on the edge between.
vec4 skin_faces(vec3 x, out float near) {
    vec3 i = floor(x - 0.5), whose = vec3(0.0); float d1 = 9.0, d2 = 9.0;
    for (int k = 0; k < 8; k++) {
        vec3 cell = i + vec3(float(k & 1), float((k >> 1) & 1), float(k >> 2));
        vec3 q = fract(cell * vec3(0.1031, 0.1030, 0.0973)); q += dot(q, q.yxz + 33.33); q = fract((q.xxy + q.yxx) * q.zyx);
        vec3 o = cell + 0.15 + 0.7 * q - x; float d = dot(o, o);
        if (d < d1) { d2 = d1; d1 = d; whose = q; } else d2 = min(d2, d);
    }
    near = sqrt(d2) - sqrt(d1);
    vec3 lean = fract(whose * 7.13 + whose.zxy * 3.77);
    return vec4(lean * 2.0 - 1.0, whose.x);
}

// c: its colour, n: the way its face looks; p: metres from its middle; beds: across its layers (unit); r: its radius; px: metres a pixel; own: its number, 0 to 1.
void rock_skin(inout vec3 c, inout vec3 n, vec3 p, vec3 beds, float r, float px, float own) {
    float calm = mix(1.0, 0.5, smoothstep(0.9, 2.6, r / rock_most_m));   // many small faces on a big rock: no chequers
    r = min(r, rock_most_m);
    float seen = 1.0 - smoothstep(0.06, 0.25, px / r);
    if (seen <= 0.0) { c = mix(c, rock_dust, rock_dusty * 0.55 * smoothstep(0.3, 0.9, n.y)); return; }
    vec3 v = p + beds * dot(p, beds) * (rock_beds - 1.0) + own * vec3(37.0, 91.0, 53.0) * r;
    vec4 wave = skin_noise(v * 2.3 / r);
    v += (wave.x - 0.5) * 0.35 * r;                             // no edge between two faces is quite straight
    float gap, chip, small = 1.0 - smoothstep(0.02, 0.10, px / r);
    vec4 big = skin_faces(v * 1.9 / r, gap), little = vec4(0.0, 0.0, 0.0, 0.5); chip = 1.0;
    if (small > 0.0) little = skin_faces(v * 5.5 / r + 11.0, chip);
    float fine = 1.0 - smoothstep(0.0025, 0.009, px);
    vec4 grit = fine > 0.0 ? skin_noise(p * 95.0 + own * 71.0) : vec4(0.5, 0.0, 0.0, 0.0);
    vec3 g = calm * (rock_faces.x * big.xyz + rock_faces.y * small * little.xyz) + rock_grit * fine * grit.yzw, was = n;
    n = normalize(n + seen * (g - n * dot(g, n)));
    float dark = 1.0 - rock_cracks * (1.0 - smoothstep(0.0, 0.10, gap)) - 0.6 * rock_cracks * small * (1.0 - smoothstep(0.0, 0.12, chip));
    c *= mix(1.0, (1.0 + 0.28 * calm * (big.w - 0.5)) * (0.92 + 0.16 * little.w) * (0.88 + 0.24 * grit.x) * dark, seen);
    // dust, on what looks up and in patches
    float up = smoothstep(0.5, 0.95, mix(was.y, n.y, 0.6)) * smoothstep(0.35, 0.62, wave.x);
    c = mix(c, rock_dust * (0.92 + 0.16 * grit.x), rock_dusty * mix(0.55, up, seen));
}

// The skin of a big rock: it breaks big. A few long cracks that run out in the rock, calm faces between them, its layers right through it, worn pale edges, dust on what looks up.
// rim: how far off the three edges of the face it is on are, in its radii.
void boulder_skin(inout vec3 c, inout vec3 n, vec3 p, vec3 beds, float r, float px, float own, vec3 rim) {
    float fp = px / r, seen = 1.0 - smoothstep(0.03, 0.14, fp), flat_up = smoothstep(0.45, 0.9, n.y);
    if (seen <= 0.0) { c = mix(c, rock_dust, boulder_dust * 0.6 * flat_up); return; }
    vec3 was = n, v = p / r + own * vec3(37.0, 91.0, 53.0);
    float sharp = 1.0 - smoothstep(0.02, 0.07, fp), fine = 1.0 - smoothstep(0.003, 0.014, px);
    vec4 bend = skin_noise(v * 1.3), rough = skin_noise(v * 4.3 + 7.0), nubs = sharp > 0.0 ? skin_noise(v * 13.0 + rough.x + 3.0) : vec4(0.5, 0.0, 0.0, 0.0);
    vec4 grit = fine > 0.0 ? skin_noise(p * 55.0 + own * 71.0) : vec4(0.5, 0.0, 0.0, 0.0);
    // layers: uneven, bent a little, and only on what is cut across them
    float across = dot(p, beds) / r + 0.09 * (bend.x - 0.5) + 0.05 * (rough.x - 0.5) + 0.03 * (nubs.x - 0.5), cut = 1.0 - smoothstep(0.35, 0.75, abs(dot(was, beds)));
    float at = across * boulder_beds.x + 1.7 * own, k = floor(at), f = at - k, thick = 0.30 + 0.45 * skin_hash(vec3(k, own * 91.0, 3.0));
    float under = smoothstep(thick - 0.09, thick - 0.01, f) * (1.0 - smoothstep(thick, thick + 0.05, f));   // the shade under a ledge
    float bedded = cut * sharp * smoothstep(0.34, 0.62, rough.x * 0.55 + bend.x * 0.5);                     // here and there they are worn smooth
    float tone = 1.0 + boulder_beds.y * cut * (skin_hash(vec3(k, own * 57.0, 1.0)) - 0.5 + (f < thick ? 0.25 : -0.25));
    // the cracks: few, so the blocks between them are big
    float gap; vec3 w = v + beds * dot(v, beds) * 0.5 + (rough.yzw * 0.02 + bend.yzw * 0.10) + (nubs.x - 0.5) * 0.05;
    vec4 block = skin_faces(w * boulder_crack.x, gap); gap /= boulder_crack.x;
    float wide = max(boulder_crack.y * (0.4 + 1.2 * rough.x), 0.9 * fp), there = smoothstep(0.44, 0.58, mix(bend.x, block.w, 0.4) + boulder_crack.z - 0.5);
    float open = there * (1.0 - smoothstep(0.3 * wide, wide, gap)) * min(1.0, boulder_crack.y * 1.4 / wide), lip = there * smoothstep(wide, 1.3 * wide, gap) * (1.0 - smoothstep(1.3 * wide, 4.0 * wide, gap));
    // and hairs of cracks, where two hollows meet
    float hair = sharp * (1.0 - smoothstep(0.0, 0.05, abs(rough.x - 0.5) / (0.5 + length(rough.yzw)))) * smoothstep(0.45, 0.7, nubs.x);
    // its edges, broken off here and there, never along the whole of one
    float e = min(rim.x, min(rim.y, rim.z)) + 0.05 * (nubs.x - 0.5) + 0.012 * (grit.x - 0.5), chip_w = boulder_chips.x * 1.8 * smoothstep(0.38, 0.75, rough.x), chip = (1.0 - smoothstep(0.7 * chip_w, chip_w + 1.2 * fp + 0.004, e)) * sharp * step(0.004, chip_w);
    vec3 g = boulder_faces.x * block.xyz + boulder_faces.y * (rough.yzw + 0.8 * nubs.yzw) + beds * (boulder_beds.z * bedded * (under * 1.8 - (f > thick ? 0.8 : 0.0) * (1.0 - f))) + chip * (0.5 * nubs.yzw + 0.4 * rough.yzw) + rock_grit * fine * grit.yzw;
    n = normalize(n + seen * (g - n * dot(g, n)));
    float dark = tone * (1.0 - 0.55 * bedded * under) * (1.0 + boulder_chips.y * chip * (0.5 + grit.x)) * (1.0 + 0.10 * lip) * (1.0 - 0.34 * hair) * (0.83 + 0.21 * nubs.x + 0.14 * grit.x);
    vec3 own_tone = mix(vec3(1.06, 0.97, 0.90), vec3(0.90, 0.97, 1.05), smoothstep(0.3, 0.7, bend.x)) * (0.92 + 0.16 * block.w);
    c *= mix(vec3(1.0), own_tone * dark, seen);
    // dust lies on what looks up, thick in its hollows and cracks, thin over the edges
    float lies = flat_up * smoothstep(0.42, 0.60, 0.45 * bend.x + 0.35 * rough.x + 0.20 * nubs.x + 0.25 * open) * (1.0 - 0.8 * chip);
    c = mix(c, rock_dust * (0.90 + 0.20 * grit.x), boulder_dust * mix(0.6 * flat_up, lies, seen));
    n = normalize(mix(n, was, 0.45 * lies));
    c *= 1.0 - boulder_crack.w * open * seen * (1.0 - 0.45 * lies);
}
