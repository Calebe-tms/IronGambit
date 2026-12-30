// O chão da amostra, visto por tudo o que encosta nele: relevo, marcas pintadas e cor.
#include "cena_unida.gdshaderinc"
uniform sampler2D noise : filter_linear_mipmap, repeat_enable;
uniform sampler2D heights : filter_linear, repeat_disable;
// r: pé das peças, g: trilha pisada, b: mato, a: queimado.
uniform sampler2D marks : filter_linear_mipmap, repeat_disable;
uniform float half_size = 100.0;
uniform vec2 blight = vec2(53.0, 8.0);

vec2 map_uv(vec2 p) { return p / (half_size * 2.0) + 0.5; }
float ground_height(vec2 p) { return texture(heights, map_uv(p)).r; }

float blighted(vec2 p) {
	float n = texture(noise, p * 0.012 + 0.4).r;
	return smoothstep(31.0, 15.0, length((p - blight) * vec2(1.0, 0.8)) + (n - 0.5) * 34.0);
}

// Penumbra nas bordas: o olho fica na clareira.
float stage_light(vec2 p) {
	float edge = length((p - vec2(2.0, 0.0)) / vec2(70.0, 44.0)) + (texture(noise, p * 0.006).r - 0.5) * 0.35;
	return mix(1.0, 0.42, smoothstep(0.62, 1.15, edge));
}

vec3 ground_color(vec2 p) {
	vec4 mark = texture(marks, map_uv(p));
	float broad = texture(noise, p * 0.011).r, grain = texture(noise, p * 0.13).r;
	vec3 c = mix(vec3(0.062, 0.052, 0.042), vec3(0.122, 0.099, 0.076), smoothstep(0.3, 0.7, broad + (grain - 0.5) * 0.3));
	c = mix(c, vec3(0.158, 0.130, 0.100), mark.g * 0.6);
	c = mix(c, vec3(0.066, 0.068, 0.036), mark.b * smoothstep(0.3, 0.62, grain + mark.b * 0.25) * 0.8);
	c = mix(c, vec3(0.050, 0.036, 0.058), blighted(p) * 0.85);
	return c;
}
