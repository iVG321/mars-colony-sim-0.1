// The stones in a bank of soil (View/Banks.cs), all of a bank's in one mesh. UV.x: how high over the ground each lies; UV2: the side of the building. They go down with the bank where a wall is cut open.
shader_type spatial;
uniform float bank_cut = 0.0;
instance uniform float bank_open = 0.0;   // its own building's roof is off
uniform float bank_cut_m = 0.24;
uniform vec2 bank_turns = vec2(0.05, 0.30);

void vertex() {
    float facing = max(bank_cut, bank_open) * smoothstep(bank_turns.x, bank_turns.y, dot(UV2, INV_VIEW_MATRIX[2].xz));
    VERTEX.y -= facing * max(0.0, UV.x - bank_cut_m);
}

void fragment() {
    vec3 c = COLOR.rgb;
    ALBEDO = mix(pow((c + 0.055) / 1.055, vec3(2.4)), c / 12.92, lessThan(c, vec3(0.04045)));
    ROUGHNESS = 1.0;
    SPECULAR = 0.2;
}
