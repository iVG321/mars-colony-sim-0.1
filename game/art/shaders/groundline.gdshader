shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

// The lines on the ground (a route, a leg, the ring of reach). UV is this corner's step sideways from the middle of the line, in metres (x, z).
// Far away a line keeps at least min_px of the screen, so nothing is rebuilt as the camera moves.
uniform float min_px = 3.0;
uniform float line_half_m = 0.45; // a line this wide gets min_px, a wider one its share more

void vertex() {
	float half_m = length(UV);
	float dist = distance(CAMERA_POSITION_WORLD, VERTEX);
	float px_m = 2.0 * dist / (PROJECTION_MATRIX[1][1] * VIEWPORT_SIZE.y);
	float want_m = 0.5 * min_px * px_m * clamp(half_m / line_half_m, 1.0, 2.0);
	float grow = max(1.0, want_m / max(half_m, 0.01));
	VERTEX.xz += UV * (grow - 1.0);
	// a little nearer along the line of sight: same place on the screen, and a bump of ground does not cut it
	VERTEX += (CAMERA_POSITION_WORLD - VERTEX) * 0.006;
}

void fragment() {
	ALBEDO = COLOR.rgb;
	ALPHA = COLOR.a;
}
