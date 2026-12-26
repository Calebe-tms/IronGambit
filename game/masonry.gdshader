shader_type spatial;

// Alvenaria em três eixos: textura do material, fiadas com juntas, sujeira no pé e escorridos.
uniform sampler2D albedo_map : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D normal_map : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform vec3 tint : source_color = vec3(0.7);
uniform float scale = 0.3;
uniform vec2 course = vec2(1.0, 0.5); // largura e altura de cada peça; zero = sem juntas
uniform float joints = 0.5;
uniform float metal = 0.0;

varying vec3 at;
varying vec3 facing;

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	facing = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

float hash(vec2 p) {
	return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453);
}

float noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0)), f.x), f.y);
}

void fragment() {
	vec3 w = abs(facing);
	vec2 uv = w.y > max(w.x, w.z) ? at.xz : w.x > w.z ? at.zy : at.xy;
	vec3 base = texture(albedo_map, uv * scale).rgb;
	float luma = dot(base, vec3(0.3, 0.6, 0.1));
	vec3 color = tint * (0.45 + luma * 1.9);
	float line = 0.0;
	if (course.y > 0.0) {
		float row = floor(uv.y / course.y);
		vec2 p = vec2(uv.x + hash(vec2(row, 7.0)) * course.x, uv.y);
		vec2 cell = floor(p / course);
		vec2 edge = min(fract(p / course), 1.0 - fract(p / course)) * course;
		line = 1.0 - smoothstep(0.015, 0.045, min(edge.x, edge.y));
		// Longe, a junta é menor que um pixel: some para não cintilar.
		line *= 1.0 - smoothstep(0.08, 0.3, length(fwidth(uv)));
		color *= 0.82 + hash(cell) * 0.36;
	}
	color *= 1.0 - line * joints * 0.6;
	float stain = noise(uv * 0.55) * 0.6 + noise(uv * 2.3) * 0.4;
	float streak = noise(vec2(uv.x * 3.0, uv.y * 0.25));
	float foot = 1.0 - smoothstep(0.0, 1.8, at.y + (stain - 0.5) * 1.4);
	color *= mix(0.62, 1.15, stain);
	color *= 1.0 - (1.0 - w.y) * smoothstep(0.45, 0.8, streak) * 0.4;
	color = mix(color, vec3(0.11, 0.09, 0.05), foot * 0.55 * step(0.5, 1.0 - w.y));
	// Musgo no que fica virado para cima.
	color = mix(color, vec3(0.09, 0.11, 0.04), smoothstep(0.62, 0.8, stain) * step(0.8, facing.y) * (1.0 - metal) * 0.6);
	ALBEDO = color;
	NORMAL_MAP = texture(normal_map, uv * scale).rgb;
	NORMAL_MAP_DEPTH = 1.3;
	ROUGHNESS = mix(0.92, 0.55, metal);
	METALLIC = metal;
	SPECULAR = 0.3;
}
