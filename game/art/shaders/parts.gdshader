// The model parts (M1 view): one material per part of a kind, drawn as a MultiMesh (BuildingLayer, CrewLayer).
// Colour: the part's own colour, or its mesh's vertex colours (sRGB; alpha = surface: 0 matte, 0.5 glass, 1 metal).
// The instance's custom data carries the building's state: r lights the windows, g is the body's brightness (off, worn),
// b warms it toward the cut colour (a part of it got less than it asked).
shader_type spatial;
render_mode cull_back;

uniform vec4 base_colour : source_color = vec4(1.0);
uniform float vertex_colour = 0.0;   // 1: take the mesh's vertex colours
uniform float surface = 0.7;         // for a part without vertex colours
uniform float window = 0.0;          // 1: a window, lit by the instance's custom.r
uniform float lamp = 0.0;            // 1: always lit
uniform vec3 glow_colour : source_color = vec3(1.0, 0.78, 0.5);
uniform float glow_energy = 2.2;
uniform float body = 0.0;            // 1: tints with the building's state
uniform vec3 cut_colour : source_color = vec3(1.0, 0.45, 0.15);

varying vec3 tint;
varying float vsurface;
varying vec3 vcol;
varying float lit;

vec3 to_linear(vec3 c) {
    return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c));
}

void vertex() {
    lit = INSTANCE_CUSTOM.r;
    vcol = vertex_colour > 0.5 ? to_linear(COLOR.rgb) : base_colour.rgb;
    vsurface = vertex_colour > 0.5 ? COLOR.a : surface;
    tint = body > 0.5 ? mix(vec3(INSTANCE_CUSTOM.g), cut_colour * INSTANCE_CUSTOM.g, INSTANCE_CUSTOM.b) : vec3(1.0);
}

void fragment() {
    vec3 c = vcol * tint;
    ALBEDO = c;
    float glass = 1.0 - abs(vsurface - 0.5) * 2.0;     // 1 at 0.5
    float metal = smoothstep(0.6, 1.0, vsurface);
    ROUGHNESS = mix(mix(0.92, 0.5, metal), 0.18, glass);
    METALLIC = mix(0.0, 0.35, metal) + 0.15 * glass;
    SPECULAR = 0.5;
    EMISSION = glow_colour * glow_energy * (window * lit + lamp);
}
