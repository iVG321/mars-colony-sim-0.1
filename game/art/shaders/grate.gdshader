// The platform before the suitports (LockLayer): an open steel grating, drawn on one flat sheet. One looks between its bars onto their sides and the
// dust under them; dust lies on it where the suits hang and where it drifts, and everybody who crosses it leaves scuffs and prints.
// Metres throughout: x along the ports, z away from the hull. Far off it is all one tone, so it never shimmers.
shader_type spatial;
render_mode cull_back;
#include "res://art/shaders/lamplight.gdshaderinc"

uniform vec3 steel : source_color = vec3(0.42, 0.43, 0.44);
uniform vec3 dust = vec3(0.130, 0.054, 0.028); // linear: the dirt it stands on (LockLayer)
uniform vec2 half_size = vec2(1.5, 0.65);
uniform vec2 pitch = vec2(0.062, 0.26);      // from bar to bar, from rod to rod
uniform vec2 bar = vec2(0.016, 0.022);       // how thick they are
uniform float deep = 0.045;                  // how high the bars stand
uniform vec2 dusty = vec2(0.55, 0.5);        // how much dust lies on it, how many prints

varying vec2 p;
varying vec3 eye;                            // to the camera, in its own frame
varying flat float own;
varying vec2 at_w;

float hash(vec2 q) {
    vec3 p3 = fract(vec3(q.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return fract((p3.x + p3.y) * p3.z);
}
float noise(vec2 q) {
    vec2 i = floor(q), f = fract(q);
    vec2 u = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), u.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), u.x), u.y);
}
// a boot's sole, toes to +y: 1 where it pressed, less between its treads
float boot(vec2 q, float fine) {
    float sole = 1.0 - smoothstep(0.85, 1.05, length((q - vec2(0.0, 0.055)) / vec2(0.056, 0.105)));
    float heel = 1.0 - smoothstep(0.85, 1.05, length((q + vec2(0.0, 0.105)) / vec2(0.046, 0.050)));
    return max(sole, heel) * mix(0.75, step(0.32, fract(q.y / 0.028)), fine);
}

void vertex() {
    VERTEX *= 1.0;   // as parts.gdshader: no holes from high up
    p = VERTEX.xz;
    vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    eye = transpose(mat3(MODEL_MATRIX)) * (CAMERA_POSITION_WORLD - w);
    at_w = w.xz;
    own = hash(floor(MODEL_MATRIX[3].xz * 2.0));
}

void fragment() {
    float mpp = max(length(dFdx(p)), length(dFdy(p)));
    float fine = 1.0 - smoothstep(0.012, 0.030, mpp), feet = 1.0 - smoothstep(0.02, 0.06, mpp);
    vec2 s = p + own * 37.0;
    // ---- the bars, and what one sees between them
    vec2 slope = -eye.xz / max(eye.y, 0.05);                    // how far a look goes aside for a metre down
    vec2 f = mod(p + pitch * 40.0, pitch);
    float soft = max(mpp, 0.0015);
    float on = max(1.0 - smoothstep(bar.x, bar.x + soft, f.x), 1.0 - smoothstep(bar.y, bar.y + soft, f.y));
    vec2 to = mix(f - bar, pitch - f, step(vec2(0.0), slope)) / max(abs(slope), vec2(1e-3));   // how deep it meets the side of the next
    float hit = min(to.x, to.y);
    vec2 under = s + slope * deep;
    vec3 ground = dust * (0.20 + 0.16 * noise(under * 9.0));
    vec3 gap = hit < deep ? steel * mix(0.50, 0.12, hit / deep) : ground;
    vec3 c = steel * (0.86 + 0.22 * noise(s * vec2(3.0, 9.0)));
    // walked bright down the middle, scratched along the way out
    float lane = smoothstep(0.15, 0.6, noise(s * vec2(1.6, 0.5) + 4.0));
    float scuff = smoothstep(0.62, 0.86, noise(vec2(s.x * 34.0 + 3.0 * noise(s * 2.0), s.y * 2.6))) * lane;
    c *= 1.0 + 0.55 * scuff;
    c = mix(c, vec3(0.20, 0.09, 0.045), 0.15 * smoothstep(0.68, 0.9, noise(s * 4.0 + 60.0)));   // rust, a hint
    float share = 1.0 - (1.0 - bar.x / pitch.x) * (1.0 - bar.y / pitch.y);
    float look = eye.y / max(length(eye), 1e-3);                                             // from low down one sees bars only
    c = mix(mix(steel * 0.32, c, clamp(share + (1.0 - look) * 0.5, 0.0, 1.0)), mix(gap, c, on), fine);
    // ---- the dust: under the suits, along the edges, in drifts; it fills the gaps first and lies thin on the bars
    float edge = min(half_size.x - abs(p.x), half_size.y - abs(p.y));
    float drift = noise(s * 2.6 + 9.0) * 0.40 + noise(s * 7.5) * 0.35 + noise(s * 23.0) * 0.25;   // small and ragged: no big patches
    float walked = smoothstep(half_size.x, half_size.x * 0.45, abs(p.x)) * smoothstep(-half_size.y * 0.9, 0.0, p.y);   // out from the suits over the lip
    float heap = drift + 0.22 * smoothstep(0.0, -half_size.y, p.y) + 0.36 * (1.0 - smoothstep(0.0, 0.30, edge)) - 0.24 * walked - 0.10 * lane;
    float full = smoothstep(1.02 - dusty.x, 1.32 - dusty.x, heap);
    float film = 0.55 * smoothstep(0.75 - dusty.x, 1.15 - dusty.x, heap);
    float lies = mix(max(full, film * 0.8), mix(full, max(full * 0.80, film), on), fine);
    lies = max(lies, 0.24 * (1.0 - 0.6 * scuff));   // a breath of it over all the steel
    vec3 heaped = dust * (0.62 + 0.40 * noise(s * 11.0) + 0.18 * noise(s * 37.0) * feet);
    // ---- who went over it: a print a step, out and back, pressed into what lies there and carried onto what does not
    float print_ = 0.0;
    for (int k = 0; k < 2; k++) {
        vec2 cell_m = vec2(0.31, 0.37), g = p + vec2(0.13, 0.21) * float(k) + own * 5.0;
        vec2 id = floor(g / cell_m) + float(k) * 17.0 + own * 50.0;
        if (hash(id + 0.7) < dusty.y) {
            vec2 q = (fract(g / cell_m) - 0.5) * cell_m - (vec2(hash(id + 3.0), hash(id + 5.0)) - 0.5) * vec2(0.14, 0.05);
            float turn = (hash(id + 9.0) - 0.5) * 0.7, way = hash(id + 11.0) < 0.5 ? 1.0 : -1.0;
            q = mat2(vec2(cos(turn), sin(turn)), vec2(-sin(turn), cos(turn))) * q * way;
            print_ = max(print_, boot(q, feet) * (0.5 + 0.5 * hash(id + 13.0)));
        }
    }
    print_ *= mix(0.6, 1.0, feet);
    heaped *= 1.0 - 0.45 * print_;
    lies = max(lies, 0.62 * print_ * mix(0.7, on, fine));
    c = mix(c, heaped, clamp(lies, 0.0, 1.0));
    ALBEDO = c;
    EMISSION = lamplight(c, at_w);
    ROUGHNESS = mix(mix(0.62, 0.42, scuff), 0.97, lies);
    METALLIC = 0.25 * (1.0 - lies) * mix(share, on, fine);
}
