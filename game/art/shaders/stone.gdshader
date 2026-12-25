// A loose stone (LooseStones): a sharp-edged chip in the big rocks' own light. COLOR.a of the stone: its reach in km; INSTANCE_CUSTOM: the ground's slope under it, how high its
// middle lies above the ground, its own number.
shader_type spatial;
#include "res://art/shaders/stones.gdshaderinc"

void vertex() {
    vec3 at = MODEL_MATRIX[3].xyz;
    float away = max(0.1, length((VIEW_MATRIX * vec4(at, 1.0)).xyz));
    VERTEX *= left_of(at.xz, length(MODEL_MATRIX[0].xyz), INSTANCE_CUSTOM.w, COLOR.a * 1000.0, away, abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y * 0.5 / away);
}

void fragment() {
    vec3 c = COLOR.rgb;
    ALBEDO = mix(pow((c + 0.055) / 1.055, vec3(2.4)), c / 12.92, lessThan(c, vec3(0.04045)));
    ROUGHNESS = 1.0;
    SPECULAR = 0.2;
}
