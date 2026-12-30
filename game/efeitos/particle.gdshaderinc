uniform sampler2D puff : filter_linear_mipmap;
uniform sampler2D depth_texture : hint_depth_texture, filter_nearest;
// Distância em que a partícula some ao tocar em objetos; 0 desliga.
uniform float softness = 0.0;
// Quanto o tufo se desfaz pelas bordas enquanto desbota; 0 só desbota.
uniform float erosion = 0.0;
// Miolo esbranquiçado das chamas.
uniform float core = 0.0;

void fragment() {
	vec4 t = texture(puff, UV);
	float a = t.a * COLOR.a;
	if (erosion > 0.0) {
		float cut = clamp(1.0 - COLOR.a, 0.0, 1.0) * erosion;
		a = smoothstep(cut, cut + 0.4, t.a) * min(1.0, COLOR.a * 1.4);
	}
	if (softness > 0.0) {
		vec4 behind = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, texture(depth_texture, SCREEN_UV).r, 1.0);
		a *= clamp((VERTEX.z - behind.z / behind.w) / softness, 0.0, 1.0);
	}
	ALBEDO = COLOR.rgb * t.r + vec3(core * pow(t.a, 5.0) * max(COLOR.r - 1.0, 0.0));
	ALPHA = a;
}
