shader_type spatial;
render_mode cull_disabled;
#include "amostra_comum.gdshaderinc"

// Pedra, tronco ou concreto escaneado: todos no mesmo tom, nascendo da cor do chão e com terra em cima.
uniform sampler2D albedo_map : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D normal_map : hint_normal, filter_linear_mipmap_anisotropic;
uniform sampler2D arm_map : filter_linear_mipmap;
uniform sampler2D alpha_map : hint_default_white, filter_linear_mipmap;
uniform vec3 tint = vec3(0.128, 0.113, 0.098);
uniform float own_color = 0.16; // quanto da cor da própria textura fica
uniform float soil_on_top = 0.7;
uniform float rooted = 1.5; // até que altura a terra sobe, em metros

varying vec3 place;
varying vec3 facing;
varying float shade;

void vertex() {
	place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	facing = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
	shade = COLOR.r;
}

void fragment() {
	vec3 c = texture(albedo_map, UV).rgb, arm = texture(arm_map, UV).rgb;
	float grain = texture(noise, place.xz * 0.23).r * 0.5 + texture(noise, place.zx * 0.9 + place.y * 0.35).r * 0.5;
	c = mix(tint * (0.3 + dot(c, vec3(0.3, 0.55, 0.15)) * 2.0), c * 0.5, own_color) * shade;
	vec3 soil = ground_color(place.xz) * (0.75 + grain * 0.5);
	float above = place.y - ground_height(place.xz);
	float foot = (1.0 - smoothstep(0.0, rooted, above + (grain - 0.5) * rooted * 1.3)) * cena_unida;
	float top = smoothstep(0.55, 1.0, facing.y + (grain - 0.5) * 0.7) * soil_on_top;
	c = mix(c, soil, max(foot * 0.94, top));
	c *= mix(1.0, 0.55, (1.0 - smoothstep(0.0, 0.5, above)) * cena_unida);
	ALBEDO = c * stage_light(place.xz);
	NORMAL_MAP = texture(normal_map, UV).rgb;
	NORMAL_MAP_DEPTH = 1.0 - max(foot, top) * 0.6;
	AO = arm.r;
	ROUGHNESS = max(arm.g, 0.8);
	SPECULAR = 0.2 * seen(place.xz);
	ALPHA_SCISSOR_THRESHOLD = 0.4;
	ALPHA = texture(alpha_map, UV).r;
}
