shader_type spatial;
#include "res://game/mapa/cena_unida.gdshaderinc"
#include "res://game/unidades/unit_paint.gdshaderinc"

// INSTANCE_CUSTOM: fase do passo, intensidade do passo, giro do corpo em relação às patas, recuo.
// UV2.x: 0 corpo, 1 base, 2 e 3 patas (pares diagonais). UV2.y: 0 no quadril, 1 no pé.
uniform float stride = 0.2;
uniform float paint = 0.8;

void vertex() {
	vec4 state = INSTANCE_CUSTOM;
	float bob = abs(sin(state.x)) * 0.035 * state.y;
	if (UV2.x < 0.5) {
		float s = sin(state.z);
		float c = cos(state.z);
		mat3 turn = mat3(vec3(c, 0.0, -s), vec3(0.0, 1.0, 0.0), vec3(s, 0.0, c));
		VERTEX.z += state.w * 0.1;
		VERTEX.y += bob;
		VERTEX = turn * VERTEX;
		NORMAL = turn * NORMAL;
		TANGENT = turn * TANGENT;
	} else if (UV2.x < 1.5) {
		VERTEX.y += bob;
	} else {
		float phase = state.x + (UV2.x > 2.5 ? PI : 0.0);
		// Meio ciclo no ar indo para a frente, meio no chão empurrando para trás.
		VERTEX.z += cos(phase) * stride * state.y * UV2.y;
		VERTEX.y += max(0.0, sin(phase)) * 0.16 * state.y * mix(0.3, 1.0, UV2.y);
	}
}

void fragment() {
	vec3 c = texture(albedo_map, UV).rgb;
	vec3 orm = texture(orm_map, UV).rgb;
	ALBEDO = united(mix(c, team * luminance(c) * 3.4, paint), (INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).y, 0.35);
	NORMAL_MAP = texture(normal_map, UV).rgb;
	ROUGHNESS = max(orm.g, 0.42);
	METALLIC = orm.b * 0.7;
}
