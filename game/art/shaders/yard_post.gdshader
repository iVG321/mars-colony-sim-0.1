// A yard lamp's post or a mast (YardLights): painted by its vertices; alpha 0 is the glass, which shines while the lamp burns.
shader_type spatial;

#include "yard_power.gdshaderinc"

varying flat float power;

void vertex() {
    VERTEX *= 1.0;   // as parts.gdshader: no holes from high up
    power = burning(INSTANCE_CUSTOM.xy);
}

void fragment() {
    float glass = 1.0 - step(0.5, COLOR.a);
    ALBEDO = mix(pow(COLOR.rgb, vec3(2.2)), vec3(0.55, 0.52, 0.46), glass);
    ROUGHNESS = mix(0.75, 0.2, glass);
    METALLIC = 0.1;
    EMISSION = colour * glass * power * 1.6;   // yard_light turns it up further: it stands in its own light
}
