// Une as peças ao cenário: tons fechados e poeira do chão subindo pelos pés. Vale só onde a tela liga (0 nas outras).
global uniform float cena_unida;

vec3 united(vec3 c, float height, float dust_height) {
	float l = dot(c, vec3(0.2126, 0.7152, 0.0722));
	vec3 closed = mix(l * vec3(1.05, 1.0, 0.93), c, 0.66) * 0.86;
	float dust = (1.0 - smoothstep(0.0, dust_height, height)) * 0.62;
	return mix(c, mix(closed, vec3(0.125, 0.098, 0.072), dust), cena_unida);
}
