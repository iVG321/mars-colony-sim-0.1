// The fog of the map (shader pass 2, 2026-12-09): the sheet still floats 40 m up so it clears every hill, but it no longer draws its own
// squares. Each pixel follows its line of sight on through the sheet down to the plain's level and asks the sim's fog cells about that
// spot, so the dark sits on the ground it hides with no 40 m parallax (a hill or a crater's depth shifts it a little; reading the depth
// buffer instead cost a quarter of a millisecond at 1000 crew), and the cells' edge is a soft, frayed rim, not a staircase of 50 m
// squares. Loaded by FogView.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, depth_test_disabled, shadows_disabled;

uniform sampler2D cells : filter_linear, repeat_disable;   // one texel per fog cell, alpha = how dark it is (FogView fades them)
uniform vec2 origin;                                       // the map's corner in the scene (FogView's own position)
uniform vec2 map_size = vec2(4000.0);
uniform float ground_y = 0.0;                             // the plain's level in the scene
uniform float darkest = 0.6;                               // the cells' alpha where nothing is discovered (FogView.DarkestAlpha)
uniform vec3 veil : source_color = vec3(0.05, 0.05, 0.07);   // a cool dark: the unknown reads as shade, not as darker dirt

varying vec3 sheet_pos;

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

// B-spline bicubic from four bilinear taps: the cells are 50 m, and even a bilinear read draws them as diamonds
vec4 bspline(float v) {
    vec4 n = vec4(1.0, 2.0, 3.0, 4.0) - v;
    vec4 s = n * n * n;
    float x = s.x, y = s.y - 4.0 * s.x, z = s.z - 4.0 * s.y + 6.0 * s.x;
    return vec4(x, y, z, 6.0 - x - y - z) * (1.0 / 6.0);
}
float cells_bicubic(vec2 uv) {
    vec2 size = vec2(textureSize(cells, 0));
    vec2 st = uv * size - 0.5;
    vec2 f = fract(st);
    st -= f;
    vec4 xc = bspline(f.x), yc = bspline(f.y);
    vec4 c = st.xxyy + vec2(-0.5, 1.5).xyxy;
    vec4 sw = vec4(xc.xz + xc.yw, yc.xz + yc.yw);
    vec4 o = (c + vec4(xc.yw, yc.yw) / sw) / size.xxyy;
    float sx = sw.x / (sw.x + sw.y), sy = sw.z / (sw.z + sw.w);
    return mix(mix(texture(cells, o.yw).a, texture(cells, o.xw).a, sx), mix(texture(cells, o.yz).a, texture(cells, o.xz).a, sx), sy);
}

void vertex() {
    sheet_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
    // the spot under this pixel: the line of sight from the eye through the sheet, carried on down to the plain
    vec3 ray = sheet_pos - CAMERA_POSITION_WORLD;
    vec3 world = ray.y < -0.001 ? CAMERA_POSITION_WORLD + ray * ((ground_y - CAMERA_POSITION_WORLD.y) / ray.y) : sheet_pos;
    vec2 m = world.xz - origin;
    // a frayed rim: the cells are read through a slow warp and a finer one, so the edge wanders like a coast, tens of metres either way
    float n = noise(m * 0.012 + 3.0), n2 = noise(m * 0.06 + 1.0);
    vec2 warp = (vec2(n, fract(n * 7.3 + n2)) - 0.5) * 30.0 + (vec2(n2, fract(n2 * 5.1)) - 0.5) * 9.0;   // two noises, not four
    float a = cells_bicubic(clamp((m + warp) / map_size, vec2(0.0), vec2(0.9999)));
    ALBEDO = veil;
    // the smooth read rounds the cells off; a gentle s-curve gives the rim back a few metres of edge so the unknown still reads as a shape
    ALPHA = darkest * smoothstep(0.2, 0.8, a / darkest);
}
