// What grows in the beds, and the soil it stands in (SoilLayer): one mesh for all the beds of a building, drawn as a MultiMesh.
// CUSTOM0: the root a plant grows from (xyz) and a number of its own (w). UV: the place on a leaf, x across it, y from its stalk (0) to its tip
// (1), below 0 on what has no veins. The instance: its colour tints the whole crop; custom.r its lamps, g how bright it is (off, worn), b how far grown.
shader_type spatial;
render_mode cull_disabled;

global uniform float night;
uniform float soil = 0.0;            // 1: the beds themselves, which do not grow
uniform float roomlit = 0.0;         // 1: it grows in a room with light of its own, by day too (data/inside.json)
uniform vec3 lamp_colour : source_color = vec3(1.0, 0.88, 0.70);

varying vec3 tint;
varying float lit;
varying float shade;
varying float own;
varying vec3 mpos;

float hash(vec2 p) {
    vec3 p3 = fract(vec3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return fract((p3.x + p3.y) * p3.z);
}
vec3 to_linear(vec3 c) {
    return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c));
}

#ifdef FADE
// A roof on its way off or on (View/Roofs.cs): a share of its pixels is left out, in an even pattern; below 0 it is what lies under one, and just those pixels of it are there.
instance uniform vec2 gone = vec2(0.0);   // how much of it, and how much of its shadow
bool faded(vec2 px, float share) { float at = fract(52.9829189 * fract(dot(floor(px), vec2(0.06711056, 0.00583715)))); return share < 0.0 ? at >= -share : at < share; }
#endif

void vertex() {
    lit = INSTANCE_CUSTOM.r;
    mpos = VERTEX;
    shade = 1.0;
    own = 0.5;
    if (soil < 0.5) {
        // every plant a size and a shade of its own, and not the same ones in the building next door
        own = fract(CUSTOM0.w + hash(floor(MODEL_MATRIX[3].xz * 3.0)));
        float grown = INSTANCE_CUSTOM.b * mix(0.84, 1.10, own);
        grown *= step(fract(own * 5.7), 1.6 * INSTANCE_CUSTOM.b - 0.2);   // poor soil: fewer come up at all (under half of them on bare dust)
        vec3 from = VERTEX - CUSTOM0.xyz;
        shade = mix(0.34, 1.0, smoothstep(0.02, 0.24, from.y));       // little light gets down to the foot of a plant
        VERTEX = CUSTOM0.xyz + from * vec3(mix(0.35, 1.0, grown), grown, mix(0.35, 1.0, grown)) * step(0.001, grown);
    }
    tint = to_linear(COLOR.rgb) * INSTANCE_CUSTOM.g;   // COLOR comes with the instance's own multiplied in
}

void fragment() {
#ifdef FADE
    if (faded(FRAGCOORD.xy, gone.x)) discard;
#endif
    vec3 c = max(tint, vec3(0.0));   // at a leaf's edge a pixel can lie past it: below zero, the glow makes a white spot of it
    if (soil < 0.5) {
        float mpp = length(fwidth(mpos));
        c *= shade * mix(0.86, 1.14, fract(own * 7.3));
        if (UV.y >= 0.0) {
            // a pale rib down the middle, veins running off it, the edge a little darker; gone before they could shimmer
            float close = 1.0 - smoothstep(0.002, 0.007, mpp);
            float across = abs(UV.x) * (1.0 - 0.3 * UV.y);
            float rib = 1.0 - smoothstep(0.05, 0.13, across);
            float vein = 1.0 - smoothstep(0.10, 0.30, abs(fract(UV.y * 5.0 - across * 1.3) - 0.5) * 2.0);
            c *= 1.0 - 0.20 * smoothstep(0.45, 1.0, across);
            c = mix(c, c * 1.55 + vec3(0.012, 0.016, 0.003), close * max(rib * 0.8, vein * 0.35));
            BACKLIGHT = c * 0.55;
        }
        ROUGHNESS = 0.62;
        SPECULAR = 0.35;
    } else {
        ROUGHNESS = 1.0;
        SPECULAR = 0.1;
    }
    ALBEDO = c;
    EMISSION = c * lamp_colour * lit * max(night, roomlit * 0.62) * mix(2.6, 1.7, soil * roomlit);   // the same light the rest of the room gets from its lamps (parts.gdshader, inside)
}
