// Stingwing: armadura fosca e asas que deixam a luz passar.
shader_type spatial;
#include "res://game/mapa/cena_unida.gdshaderinc"
render_mode cull_disabled;

uniform sampler2D albedo : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D normals : hint_normal, filter_linear_mipmap_anisotropic;
uniform sampler2D orm : filter_linear_mipmap_anisotropic;

void fragment() {
	vec3 color = texture(albedo, UV).rgb, surface = texture(orm, UV).rgb;
	// A membrana das asas é o único amarelo claro da textura.
	float membrane = smoothstep(0.55, 0.8, color.g / max(color.r, 0.001)) * smoothstep(0.25, 0.45, color.r) * smoothstep(0.75, 0.55, color.b / max(color.r, 0.001));
	// Na cena unida ela veste as cores dos Nhar'ek: carapaça roxa e asas verde-ácido apagadas.
	float tone = dot(color, vec3(0.3, 0.55, 0.15));
	color = mix(color, mix(vec3(0.42, 0.25, 0.52) * tone * 1.25, vec3(0.62, 0.72, 0.30) * tone, membrane), cena_unida);
	ALBEDO = color;
	// A textura original brilha como plástico: menos metal e nada de liso demais.
	ROUGHNESS = mix(0.5, 0.92, surface.g);
	METALLIC = surface.b * 0.45;
	SPECULAR = 0.35;
	NORMAL_MAP = texture(normals, UV).rgb;
	BACKLIGHT = color * membrane * 0.6;
	EMISSION = color * (0.04 + membrane * 0.1);
}
