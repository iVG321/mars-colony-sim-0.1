// The skin of broken Mars rock, worked out from a place on it and nothing else (loose stones, the map's rocks): beds it breaks along, so its sides show
// layers; faces broken off at all angles with chips on them, grain close in, dust on whatever looks up. Only where a pixel is small enough to see it: a stone a few pixels wide costs a plain colour.
uniform vec3 rock_dust : source_color = vec3(0.56, 0.37, 0.25);
uniform float rock_dusty = 0.7;      // how much of the dust lies on a face that looks straight up
uniform float rock_beds = 2.6;       // how much finer it breaks across its beds than along them
uniform vec2 rock_faces = vec2(0.55, 0.4);   // how far its broken faces lean, the big ones and the chips on them
uniform float rock_cracks = 0.3;     // how dark the edges between them are
uniform float rock_most_m = 0.35;     // a bigger rock's broken faces are no bigger than on one of this radius
uniform float rock_grit = 0.25;      // and how rough the grain on it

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
