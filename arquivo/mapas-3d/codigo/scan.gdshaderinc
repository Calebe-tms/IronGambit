// Modelo escaneado: textura própria, cor por cópia e areia assentada em cima.
#include "desert_common.gdshaderinc"
uniform sampler2D albedo_map : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D normal_map : hint_normal, filter_linear_mipmap_anisotropic;
uniform sampler2D arm_map : filter_linear_mipmap;
uniform float dust = 0.0;
uniform float brightness = 1.0;
#ifdef LEAF
uniform sampler2D alpha_map : filter_linear_mipmap;
#endif

varying vec3 place;
varying vec3 facing;

void vertex() {
	place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	facing = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec3 color = texture(albedo_map, UV).rgb;
	// O alfa da cor da cópia diz quanto da cor original fica.
	color = mix(luminance_tint(color, COLOR.rgb), color, COLOR.a) * brightness;
	vec3 arm = texture(arm_map, UV).rgb;
	float grain = texture(noise, place.xz * 0.23).r * 0.55 + texture(noise, place.zx * 1.1 + place.y * 0.3).r * 0.45;
	float top = smoothstep(0.5, 1.0, facing.y + (grain - 0.5) * 0.55) * dust;
	color = mix(color, sand_color(place.xz) * (0.85 + grain * 0.3), top);
	ALBEDO = color * cloud_shade(place.xz, TIME);
	NORMAL_MAP = texture(normal_map, UV).rgb;
	NORMAL_MAP_DEPTH = 1.0 - top * 0.7;
	AO = arm.r;
	ROUGHNESS = mix(max(arm.g, 0.55), 0.95, top);
	METALLIC = arm.b * (1.0 - top);
	SPECULAR = 0.25;
#ifdef LEAF
	ALPHA = texture(alpha_map, UV).r;
	ALPHA_SCISSOR_THRESHOLD = 0.4;
	BACKLIGHT = color * 0.4;
#endif
}
