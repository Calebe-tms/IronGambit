shader_type spatial;
#include "res://game/mapa/cena_unida.gdshaderinc"
#include "res://game/unidades/unit_paint.gdshaderinc"

uniform sampler2D emission_map : source_color, hint_default_black, filter_linear_mipmap;
// 0 inteiro, 1 carcaça queimada.
uniform float burn = 0.0;

void fragment() {
	vec3 c = texture(albedo_map, UV).rgb;
	// O modelo é pintado de azul: essas partes recebem a cor do time.
	float paint = smoothstep(0.25, 0.5, (c.b - max(c.r, c.g)) / max(c.b, 0.004));
	// As placas cinza e brancas recebem só um tom, para o time ser visível de cima.
	float gray = luminance(c);
	float plate = smoothstep(0.05, 0.25, gray) * (1.0 - paint);
	vec3 color = mix(c, team * c.b * 1.7, paint);
	color = mix(color, min(gray, 0.45) * mix(vec3(0.6), team * 2.0, 0.72), plate * 0.9);
	color = united(color, (INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).y, 1.0);
	vec3 orm = texture(orm_map, UV).rgb;
	float soot = burn * smoothstep(0.1, 0.5, 0.75 - gray * 0.4);
	ALBEDO = mix(color, color * 0.05 + 0.006, soot);
	NORMAL_MAP = texture(normal_map, UV).rgb;
	NORMAL_MAP_DEPTH = 1.3;
	ROUGHNESS = mix(orm.g, 0.95, soot);
	METALLIC = orm.b * (1.0 - soot);
	EMISSION = texture(emission_map, UV).rgb * 2.5 * (1.0 - burn);
}
