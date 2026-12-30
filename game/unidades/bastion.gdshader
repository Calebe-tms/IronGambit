shader_type spatial;
#include "res://game/mapa/cena_unida.gdshaderinc"

// Modelo sem UV: as texturas são projetadas pelos três eixos da própria peça.
// COLOR.r: 1 no chanfro, onde a tinta gasta.
uniform vec3 tint : source_color;
uniform float metal = 0.3;
uniform float rough = 0.55;
uniform float glow = 0.0;
uniform float specular = 0.5;
// 1 acrescenta fuligem, manchas e quinas claras de pincel seco.
uniform float grime = 0.0;
uniform sampler2D albedo_map : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D arm_map : filter_linear_mipmap_anisotropic, repeat_enable;
// 0 inteiro, 1 carcaça queimada.
instance uniform float burn = 0.0;

varying vec3 local_position;
varying vec3 local_normal;
varying float height;

void vertex() {
	local_position = VERTEX;
	local_normal = NORMAL;
	height = (MODEL_MATRIX * vec4(VERTEX, 1.0)).y;
}

vec3 triplanar(sampler2D map, vec3 p, vec3 w) {
	return texture(map, p.zy).rgb * w.x + texture(map, p.xz).rgb * w.y + texture(map, p.xy).rgb * w.z;
}

void fragment() {
	vec3 w = pow(abs(normalize(local_normal)), vec3(4.0));
	w /= w.x + w.y + w.z;
	vec3 wear_map = triplanar(albedo_map, local_position * 0.7, w);
	vec3 arm = triplanar(arm_map, local_position * 0.7, w);
	float stain = clamp(dot(wear_map, vec3(0.2126, 0.7152, 0.0722)) / 0.07, 0.45, 1.6);

	// Quinas descascadas, de forma irregular.
	float chip = smoothstep(0.35, 0.9, COLOR.r) * smoothstep(0.85, 1.25, stain);
	vec3 color = mix(tint * mix(1.0, stain, 0.22), vec3(0.42, 0.4, 0.37), chip);
	// Pintura de miniatura: sombra irregular nas chapas e quina clareada.
	float soiled = triplanar(albedo_map, local_position * 0.23 + 0.37, w).g;
	color *= mix(1.0, mix(0.6, 1.12, smoothstep(0.02, 0.1, soiled)), grime);
	color = mix(color, tint * 1.6 + vec3(0.07), smoothstep(0.5, 1.0, COLOR.r) * 0.45 * grime);
	// Poeira do deserto subindo pelos pés.
	float dust = (1.0 - smoothstep(0.05, 0.9, height)) * mix(0.55, 0.2, grime);
	color = mix(color, vec3(0.28, 0.19, 0.11), dust);

	color = united(color, height, 0.9);
	float soot = burn * 0.93;
	ALBEDO = mix(color, vec3(0.012), soot) * (1.0 - min(glow, 1.0));
	ROUGHNESS = mix(clamp(rough + (arm.g - 0.5) * 0.35 - chip * 0.15 + dust * 0.4, 0.15, 1.0), 0.95, soot);
	METALLIC = mix(mix(metal, 0.8, chip) * (1.0 - dust), 0.0, soot);
	SPECULAR = specular;
	EMISSION = tint * glow * (1.0 - burn);
}
