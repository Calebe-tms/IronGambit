shader_type spatial;

uniform sampler2D gravel_albedo : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D gravel_normal : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D gravel_arm : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D sand_albedo : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D sand_normal : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D sand_arm : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D rock_albedo : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D rock_normal : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D rock_arm : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D noise : repeat_enable, filter_linear_mipmap;
uniform vec3 tint : source_color = vec3(1.0);

varying vec2 ground;
varying float steep;

void vertex() {
	ground = VERTEX.xz;
	steep = 1.0 - NORMAL.y;
}

// Duas escalas giradas, misturadas por ruído: esconde a repetição da textura.
vec3 varied(sampler2D tex, vec2 p, float k) {
	vec2 q = mat2(vec2(0.8, 0.6), vec2(-0.6, 0.8)) * p;
	return mix(texture(tex, p / 7.0).rgb, texture(tex, q / 11.3 + 0.37).rgb, k);
}

void fragment() {
	float broad = texture(noise, ground / 90.0).r;
	float fine = texture(noise, ground / 23.0 + 0.5).r;
	float k = smoothstep(0.35, 0.65, fine);
	float sandy = smoothstep(0.42, 0.62, broad * 0.7 + fine * 0.3);
	float rocky = smoothstep(0.05, 0.13, steep + (fine - 0.5) * 0.06);

	vec3 albedo = mix(varied(gravel_albedo, ground, k), varied(sand_albedo, ground, k), sandy);
	vec3 normal = mix(varied(gravel_normal, ground, k), varied(sand_normal, ground, k), sandy);
	vec3 arm = mix(varied(gravel_arm, ground, k), varied(sand_arm, ground, k), sandy);
	ALBEDO = mix(albedo, texture(rock_albedo, ground / 9.0).rgb, rocky) * tint * mix(0.75, 1.2, broad);
	NORMAL_MAP = mix(normal, texture(rock_normal, ground / 9.0).rgb, rocky);
	NORMAL_MAP_DEPTH = 1.3;
	arm = mix(arm, texture(rock_arm, ground / 9.0).rgb, rocky);
	AO = arm.r;
	ROUGHNESS = arm.g;
	SPECULAR = 0.3;
}
