// The Martian sky, from the old game (reference/old-view/SkyView.cs): butterscotch by day, the blue glow round a low sun, dust, stars that
// turn with the sidereal day, Phobos and Deimos. WorldLayer sets the uniforms from the snapshot. A look only.
shader_type sky;

uniform vec3 day_horizon : source_color;
uniform vec3 day_zenith : source_color;
uniform vec3 dusk_horizon : source_color;
uniform vec3 dusk_zenith : source_color;
uniform vec3 storm_horizon : source_color;
uniform vec3 storm_zenith : source_color;
uniform vec3 night_horizon : source_color;
uniform vec3 night_zenith : source_color;
uniform vec3 glow_colour : source_color;
uniform vec3 sun_colour : source_color;
uniform vec3 moon_colour : source_color;
uniform vec3 sun_dir = vec3(0.0, 1.0, 0.0);
uniform float sun_radius = 0.003;
uniform float sun_visible = 1.0;
uniform float lit = 1.0;
uniform float low = 0.0;
uniform float storm = 0.0;
uniform mat3 star_turn = mat3(1.0);
uniform vec3 phobos_dir = vec3(0.0, -1.0, 0.0);
uniform float phobos_radius = 0.002;
uniform vec3 deimos_dir = vec3(0.0, -1.0, 0.0);
uniform float deimos_radius = 0.0005;

float hash(vec3 p) {
    p = fract(p * vec3(443.897, 441.423, 437.195));
    p += dot(p, p.yzx + 19.19);
    return fract((p.x + p.y) * p.z);
}

// A moon's disc, lit on the side facing the sun (a faint ashen light on the dark side)
vec3 moon(vec3 d, vec3 dir, float radius, float px) {
    if (dir.y < -0.02) return vec3(0.0);
    float ang = acos(clamp(dot(d, dir), -1.0, 1.0));
    float edge = 1.0 - smoothstep(radius - px, radius + px, ang);
    if (edge <= 0.0) return vec3(0.0);
    vec3 off = (d - dir * dot(d, dir)) / max(radius, 1e-6);
    float rr = min(dot(off, off), 1.0);
    vec3 n = normalize(-dir * sqrt(1.0 - rr) + off);
    float light = max(dot(n, sun_dir), 0.0) * 0.9 + 0.06;
    return moon_colour * light * edge;
}

void sky() {
    vec3 d = EYEDIR;
    float h = clamp(d.y, 0.0, 1.0);
    float toward_horizon = pow(1.0 - h, 2.5);

    // Base sky: day (deepening towards dusk), dust, night
    vec3 day_sky = mix(mix(day_zenith, day_horizon, toward_horizon), mix(dusk_zenith, dusk_horizon, toward_horizon), low);
    day_sky = mix(day_sky, mix(storm_zenith, storm_horizon, pow(1.0 - h, 1.5)), storm);
    vec3 night_sky = mix(night_zenith, night_horizon, toward_horizon);
    vec3 col = mix(night_sky, day_sky, lit);

    if (!AT_CUBEMAP_PASS) {
    float cos_sun = dot(d, sun_dir);
    float ang = acos(clamp(cos_sun, -1.0, 1.0));
    float s = sun_dir.y;

    // Blue glow around the sun when it is near the horizon: the fine dust scatters blue light forwards
    float near_horizon = smoothstep(-0.28, -0.02, s) * (1.0 - smoothstep(0.10, 0.40, s));
    float glow = 0.85 * exp(-ang / 0.22) + 0.7 * exp(-ang / 0.06);
    col += glow_colour * glow * near_horizon * (1.0 - storm);
    // A soft, warm aureole in the day (wider and dimmer in dust)
    col += sun_colour * (0.35 * exp(-ang / 0.05) + 0.15 * exp(-ang / 0.3)) * sun_visible * lit * (1.0 - near_horizon * 0.6);

    // The sun's disc (about two-thirds of its size from Earth)
    float px = max(fwidth(ang), 1e-5);
    float disc = 1.0 - smoothstep(sun_radius - px, sun_radius + px, ang);
    col += sun_colour * disc * sun_visible * 8.0;

    // Night: stars, Phobos and Deimos, all hidden by daylight and dust; nothing below the horizon
    float dark = (1.0 - lit) * (1.0 - lit) * (1.0 - storm) * smoothstep(0.0, 0.015, d.y);
    if (dark > 0.001) {
        vec3 sd = star_turn * d * 260.0;
        vec3 cell = floor(sd);
        float r = hash(cell);
        if (r > 0.991) {
            vec3 centre = cell + 0.5 + (vec3(hash(cell + 1.7), hash(cell + 3.1), hash(cell + 5.3)) - 0.5) * 0.6;
            float dist = length(sd - centre);
            float bright = pow((r - 0.991) / 0.009, 4.0) * 2.5 + 0.25;
            float tint = hash(cell + 9.7);
            vec3 star = mix(vec3(1.0, 0.85, 0.7), vec3(0.75, 0.85, 1.0), tint);
            col += star * bright * (1.0 - smoothstep(0.1, 0.3, dist)) * dark;
        }
    }
    float moons = max(1.0 - lit * 0.8, 0.0) * (1.0 - storm) * smoothstep(-0.002, 0.004, d.y);
    col += (moon(d, phobos_dir, phobos_radius, px) + moon(d, deimos_dir, deimos_radius, px) * 1.4) * moons;
    }

    COLOR = col;
}
