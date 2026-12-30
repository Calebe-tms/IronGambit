shader_type spatial;
#include "res://game/mapa/cena_unida.gdshaderinc"

// COLOR: cor do casco; alfa é brilho. UV: grupo da pata (0 ou 1) e quanto o vértice acompanha o passo.
// INSTANCE_CUSTOM: fase do passo, quanto está andando e a mordida.
varying vec4 tint;

void vertex() {
	tint = COLOR;
	float phase = INSTANCE_CUSTOM.x + UV.x * PI;
	float move = INSTANCE_CUSTOM.y * UV.y;
	VERTEX.y += max(0.0, sin(phase)) * 0.2 * move;
	VERTEX.z += cos(phase) * 0.22 * move;
	// Bote para a frente; os pés ficam no chão.
	VERTEX.z -= INSTANCE_CUSTOM.z * 0.3 * (1.0 - UV.y);
}

void fragment() {
	ALBEDO = united(tint.rgb, (INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).y, 0.35);
	ROUGHNESS = 0.45;
	METALLIC = 0.15;
	EMISSION = tint.rgb * tint.a * mix(2.0, 1.1, cena_unida);
}
