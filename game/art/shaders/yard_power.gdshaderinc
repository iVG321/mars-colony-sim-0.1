// How brightly a yard light burns now (YardLights): they go on one after another from the airlock outward, and out from the far end home, each
// with a stutter as the current comes or goes. INSTANCE_CUSTOM: x its place in that order (0 to 1), y a number of its own, zw where the lamp
// itself hangs, from the instance's middle (m, along x and z).
uniform float wave = 0.0;       // 0 none lit, 1 all of them
uniform float flicker = 0.1;    // how long one stutters, as a share of the wave
uniform vec3 colour = vec3(1.0, 0.7, 0.4);
global uniform float clock;

float burning(vec2 own) {
    float past = wave * (1.0 + flicker) - own.x;
    if (past >= flicker - 0.001) return 1.0;
    if (past <= 0.0 || wave <= 0.0) return 0.0;
    float beat = fract(sin(floor(clock * 17.0 + own.y * 40.0) * 12.9898 + own.y * 78.233) * 43758.5453);
    return step(1.0 - past / flicker, beat) * mix(0.35, 1.0, beat);
}
