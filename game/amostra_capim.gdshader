shader_type spatial;
render_mode cull_disabled;
#include "amostra_comum.gdshaderinc"

// Capim seco: a raiz tem a cor do chão onde nasce. UV.y: 0 na raiz, 1 na ponta.
varying vec3 place;
varying float tone;

void vertex() {
	place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	tone = COLOR.r;
	float gust = sin(TIME * 1.7 + place.x * 0.25 + place.z * 0.17) * 0.5 + sin(TIME * 3.1 + place.x * 0.7) * 0.2;
	VERTEX.x += (gust + 0.5) * 0.13 * UV.y * UV.y;
}

void fragment() {
	vec3 straw = mix(vec3(0.105, 0.098, 0.050), vec3(0.205, 0.172, 0.094), tone);
	ALBEDO = mix(ground_color(place.xz) * 0.7, straw, smoothstep(0.0, 0.75, UV.y)) * stage_light(place.xz);
	NORMAL = normalize((VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz);
	ROUGHNESS = 1.0;
	SPECULAR = 0.0;
	BACKLIGHT = straw * 0.25;
}
