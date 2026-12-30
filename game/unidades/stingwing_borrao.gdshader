// Borrão das asas da Stingwing: a mesma malha, girada um pouco para trás na batida, só com a membrana à vista.
shader_type spatial;
#include "res://game/mapa/cena_unida.gdshaderinc"
render_mode cull_disabled, depth_draw_never, shadows_disabled;

uniform sampler2D albedo : source_color, filter_linear_mipmap;
uniform float back = 1.0; // quão atrás na batida está esta cópia
instance uniform vec3 pivot;
instance uniform vec3 axis = vec3(0.0, 1.0, 0.0);
instance uniform vec3 right = vec3(1.0, 0.0, 0.0);
instance uniform vec2 smear; // giro recente das asas de cima e das de baixo, em radianos

varying float strength;

void vertex() {
	vec3 arm = VERTEX - pivot;
	float turned = dot(arm, axis) > 0.0 ? smear.x : smear.y;
	float angle = -sign(dot(arm, right)) * turned * back;
	vec3 along = axis * dot(arm, axis), flat_arm = arm - along;
	VERTEX = pivot + along + flat_arm * cos(angle) + cross(axis, flat_arm) * sin(angle);
	strength = clamp(abs(turned) * 5.0, 0.0, 1.0) * (1.0 - 0.45 * back);
}

void fragment() {
	vec3 color = texture(albedo, UV).rgb;
	float membrane = smoothstep(0.55, 0.8, color.g / max(color.r, 0.001)) * smoothstep(0.25, 0.45, color.r) * smoothstep(0.75, 0.55, color.b / max(color.r, 0.001));
	// Na cena unida ela veste as cores dos Nhar'ek: carapaça roxa e asas verde-ácido apagadas.
	float tone = dot(color, vec3(0.3, 0.55, 0.15));
	color = mix(color, mix(vec3(0.42, 0.25, 0.52) * tone * 1.25, vec3(0.62, 0.72, 0.30) * tone, membrane), cena_unida);
	ALBEDO = color;
	ROUGHNESS = 0.9;
	EMISSION = color * 0.12;
	ALPHA = membrane * strength * 0.45;
}
