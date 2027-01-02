shader_type spatial;
render_mode cull_disabled, depth_draw_never, shadows_disabled;
#include "desert_common.gdshaderinc"

// Areia escorrendo pela borda do paredão: UV.x atravessa, UV.y desce.
void fragment() {
	float thin = texture(noise, vec2(UV.x * 0.9, UV.y * 0.22 - TIME * 0.32)).r;
	float wide = texture(noise, vec2(UV.x * 0.35 + 0.4, UV.y * 0.1 - TIME * 0.22)).r;
	float side = smoothstep(0.0, 0.3, UV.x) * smoothstep(1.0, 0.7, UV.x);
	float ends = smoothstep(0.0, 0.06, UV.y) * smoothstep(1.0, 0.8, UV.y);
	ALBEDO = SAND_LIGHT * 1.1;
	ALPHA = smoothstep(0.32, 0.68, thin * 0.6 + wide * 0.5) * side * ends * 0.7;
	ROUGHNESS = 1.0;
	SPECULAR = 0.0;
	NORMAL = normalize((VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz);
}
