// Partes comuns aos materiais do deserto.
uniform sampler2D noise : filter_linear_mipmap, repeat_enable;

const vec3 SAND_DARK = vec3(0.36, 0.205, 0.10);
const vec3 SAND_LIGHT = vec3(0.52, 0.335, 0.18);

vec3 luminance_tint(vec3 c, vec3 tint) {
	float l = dot(c, vec3(0.3, 0.55, 0.15));
	return tint * (0.35 + l * 1.9);
}

// Sombra das nuvens, que passa devagar por cima de tudo.
float cloud_shade(vec2 at, float time) {
	float cloud = texture(noise, at * 0.0021 + vec2(time * 0.0016, time * 0.0007)).r;
	return mix(0.8, 1.0, smoothstep(0.34, 0.52, cloud));
}

vec3 sand_color(vec2 at) {
	return mix(SAND_DARK, SAND_LIGHT, smoothstep(0.25, 0.75, texture(noise, at * 0.0045).r));
}
