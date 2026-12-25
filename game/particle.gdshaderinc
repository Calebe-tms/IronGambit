uniform sampler2D puff : filter_linear_mipmap;
uniform sampler2D depth_texture : hint_depth_texture, filter_nearest;
// Distância em que a partícula some ao tocar em objetos; 0 desliga.
uniform float softness = 0.0;

void fragment() {
	float a = texture(puff, UV).a * COLOR.a;
	if (softness > 0.0) {
		vec4 behind = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, texture(depth_texture, SCREEN_UV).r, 1.0);
		a *= clamp((VERTEX.z - behind.z / behind.w) / softness, 0.0, 1.0);
	}
	ALBEDO = COLOR.rgb;
	ALPHA = a;
}
