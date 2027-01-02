shader_type spatial;
render_mode cull_disabled;
#include "amostra_comum.gdshaderinc"

// Ninho dos Nhar'ek: carapaça escura e úmida. COLOR.r acende em verde-ácido (boca, ovos e raízes); COLOR.g clareia para osso.
// UV.y: metros desde o ninho; o brilho das raízes corre para fora.
varying vec3 place;
varying vec3 facing;

void vertex() {
	place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	facing = NORMAL;
}

void fragment() {
	float grain = texture(noise, vec2(place.x + place.y, place.z - place.y) * 0.21).r;
	vec3 shell = mix(vec3(0.014, 0.008, 0.019), vec3(0.046, 0.022, 0.056), smoothstep(0.3, 0.75, grain));
	shell = mix(shell, vec3(0.17, 0.135, 0.095) * (0.6 + grain * 0.7), COLOR.g);
	float above = place.y - ground_height(place.xz);
	shell = mix(shell, ground_color(place.xz) * 0.7, (1.0 - smoothstep(0.0, 0.5, above + (grain - 0.5) * 0.5)) * 0.8 * (1.0 - COLOR.r));
	ALBEDO = shell * mix(1.0, stage_light(place.xz), 0.6) * seen(place.xz);
	float pulse = 0.55 + 0.45 * sin(TIME * 1.6 - UV.y * 0.7);
	EMISSION = vec3(0.34, 0.62, 0.07) * COLOR.r * COLOR.r * pulse * 0.9 * seen(place.xz);
	ROUGHNESS = mix(0.42, 0.7, grain);
	SPECULAR = 0.4 * seen(place.xz);
}
