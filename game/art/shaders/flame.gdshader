// A lander's engines (free pass 12-23, ShipLayer): one cone per engine, open at the bottom. In air this thin the exhaust spreads wide and is
// mostly see-through: white-hot at the bell, then a pale violet skirt with a few bright knots, gone well before its end.
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled;

global uniform float clock;
global uniform float night;
varying float along;   // 0 at the bell, 1 at the far end
varying float across;

void vertex() {
    along = 0.5 - VERTEX.y;
    across = atan(VERTEX.x, VERTEX.z);
}

void fragment() {
    float edge = abs(dot(normalize(NORMAL), normalize(VIEW)));                       // thin where the cone is seen edge on
    float flicker = 0.88 + 0.08 * sin(clock * 47.0 + across * 3.0) + 0.06 * sin(clock * 83.0 + along * 20.0);
    float knots = 0.75 + 0.25 * sin(along * 38.0 - clock * 9.0);
    float hot = exp(-along * 9.0);
    float skirt = pow(clamp(1.0 - along, 0.0, 1.0), 2.2) * edge * knots;
    vec3 c = vec3(1.0, 0.80, 0.55) * hot * 3.0 + mix(vec3(0.95, 0.62, 0.50), vec3(0.66, 0.50, 0.95), smoothstep(0.1, 0.5, along)) * skirt * mix(0.9, 0.7, night);
    ALBEDO = c * flicker;
}
