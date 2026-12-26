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
// Desenho do mapa visto de cima: r estrada de terra batida, g concreto, b manchas e marcas.
uniform sampler2D plan : hint_default_black, repeat_disable, filter_linear_mipmap;
// Canto e tamanho, em metros, da área que o desenho cobre.
uniform vec4 plan_rect = vec4(0.0, 0.0, 1.0, 1.0);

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

	vec3 drawn = texture(plan, (ground - plan_rect.xy) / plan_rect.zw).rgb;
	float grit = texture(noise, ground / 5.0).r;
	float road = drawn.r * smoothstep(0.15, 0.55, grit + drawn.r * 0.4);
	ALBEDO = mix(ALBEDO, ALBEDO * vec3(0.72, 0.68, 0.66) + vec3(0.025, 0.018, 0.012), road);
	NORMAL_MAP_DEPTH = mix(NORMAL_MAP_DEPTH, 0.5, road);

	float slab = smoothstep(0.45, 0.55, drawn.g + (grit - 0.5) * 0.35);
	vec2 joint = abs(fract(ground / 4.0 + 0.5) - 0.5) * 4.0;
	float seam = 1.0 - smoothstep(0.03, 0.09, min(joint.x, joint.y));
	vec3 concrete = vec3(0.11, 0.095, 0.085) * mix(0.6, 1.3, grit) * mix(0.6, 1.2, texture(noise, ground / 11.0 + 0.2).r) * mix(0.8, 1.15, fine) * (1.0 - seam * 0.55);
	ALBEDO = mix(ALBEDO, concrete, slab);
	ROUGHNESS = mix(ROUGHNESS, 0.75, slab);
	NORMAL_MAP_DEPTH = mix(NORMAL_MAP_DEPTH, 0.25, slab);

	ALBEDO *= 1.0 - drawn.b * mix(0.3, 0.75, grit);
}
