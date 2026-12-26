// How a stone sits in the ground, whatever the sun does (stone.gdshader, pebble.gdshader; data/stones.json, seat): its foot is dark, for little of the sky gets in there; what looks
// sideways or down sees the ground and not the sky, and takes the ground's warm light instead; and the soil has stained the lowest of it.
global uniform vec3 ground_throw;            // the light the ground throws back up now, linear (WorldLayer)
global uniform float seat_now;               // how much the dark about a stone's foot shows in the light of this hour: most by a low sun
uniform vec3 seat_foot = vec3(0.6, 0.5, 0.25);   // how dark the foot is, how high up it goes in the stone's radii, and how dark that is for the sun too
uniform float seat_bounce = 1.0;             // how much of the ground's light it takes
uniform vec2 seat_stain = vec2(0.5, 0.5);    // how much of the soil's colour lies on the foot, and how high up in radii
uniform float seat_splash = 0.3;             // and never higher than this, in metres
uniform vec3 seat_soil = vec3(0.311, 0.081, 0.029);

// c: its colour; n: the way its face looks; over: how high above the ground, in its radii; r: that. sky: how much of the sky's light it gets; returns the ground's light on it.
vec3 seat(inout vec3 c, vec3 n, float over, float r, out float sky) {
    float steep = 1.0 - smoothstep(0.35, 0.95, n.y), foot = 1.0 - smoothstep(0.0, seat_foot.y, over);
    c = mix(c, seat_soil * (0.6 + 1.1 * dot(c, vec3(0.33))), seat_stain.x * (1.0 - smoothstep(0.0, min(seat_stain.y, seat_splash / r), over)) * mix(0.5, 1.0, steep));
    float shut = seat_now * foot * foot * mix(0.35, 1.0, steep), down = 0.5 - 0.5 * n.y;
    c *= 1.0 - seat_foot.z * shut;
    sky = (1.0 - down * mix(0.5, 1.0, seat_now)) * (1.0 - seat_foot.x * shut);
    return c * ground_throw * (seat_bounce * down * (1.0 - 0.6 * seat_foot.x * shut));
}
