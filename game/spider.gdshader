shader_type spatial;

// COLOR.r: 1 chapa pintada, 0 metal escuro. COLOR.g: luz dos olhos.
// UV2: distância até a borda da chapa e a maior distância possível nela, em metros.
uniform vec3 team : source_color;
uniform sampler2D albedo_map : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D normal_map : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D arm_map : filter_linear_mipmap_anisotropic, repeat_enable;
// 0 inteira, 1 carcaça queimada.
instance uniform float burn = 0.0;

void fragment() {
	vec3 rust = texture(albedo_map, UV).rgb;
	vec3 arm = texture(arm_map, UV).rgb;
	float stain = clamp(dot(rust, vec3(0.2126, 0.7152, 0.0722)) / 0.07, 0.35, 1.8);
	float armor = COLOR.r;
	float edge = UV2.x;
	float large = smoothstep(0.1, 0.16, UV2.y);

	vec3 paint = mix(vec3(0.3), team, 0.85) * 0.75 * stain;
	// Friso das chapas grandes e tinta gasta nas quinas.
	float seam = large * smoothstep(0.012, 0.004, abs(edge - 0.055));
	float wear = smoothstep(0.02, 0.006, edge) * smoothstep(0.6, 1.2, stain);
	vec3 color = mix(vec3(0.055, 0.058, 0.065) * stain, paint, armor);
	color = mix(color, color * 0.3, seam * armor);
	color = mix(color, vec3(0.36, 0.34, 0.31), wear * mix(0.35, 0.7, armor));

	float soot = burn * 0.93;
	ALBEDO = mix(color, vec3(0.012), soot) * (1.0 - COLOR.g);
	NORMAL_MAP = texture(normal_map, UV).rgb;
	ROUGHNESS = mix(mix(0.42, 0.55, armor) + (arm.g - 0.5) * 0.3, 0.95, soot);
	METALLIC = mix(mix(0.75, 0.15, armor), 0.0, soot);
	EMISSION = mix(team, vec3(1.0), 0.15) * COLOR.g * 3.0 * (1.0 - burn);
}
