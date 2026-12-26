shader_type spatial;

// Paralelepípedo dentro da vila, terra com mato fora dela.
uniform sampler2D dirt_albedo : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D dirt_normal : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D stone_albedo : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D noise : repeat_enable, filter_linear_mipmap;
uniform vec2 town_half = vec2(62.0, 50.0);

varying vec2 ground;

void vertex() {
	ground = VERTEX.xz;
}

float hash(vec2 p) {
	return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453);
}

// Pedras em fiadas desencontradas: xy = inclinação da borda, z = quanto é pedra, w = sorteio da pedra.
vec4 cobble(vec2 p) {
	const vec2 size = vec2(0.62, 0.44);
	float row = floor(p.y / size.y);
	p.x += hash(vec2(row, 3.0)) * size.x;
	vec2 cell = vec2(floor(p.x / size.x), row);
	vec2 local = (p - (cell + 0.5) * size) / (size * 0.5);
	vec2 sq = local * local * local;
	float dist = pow(dot(sq * sq, vec2(1.0)), 1.0 / 6.0);
	float stone = 1.0 - smoothstep(0.82, 0.98, dist);
	vec2 slope = local * smoothstep(0.55, 0.95, dist);
	return vec4(slope, stone, hash(cell));
}

void fragment() {
	float broad = texture(noise, ground / 80.0).r;
	float fine = texture(noise, ground / 17.0 + 0.5).r;

	vec2 outside = max(abs(ground) - town_half, vec2(0.0));
	float wild = smoothstep(0.0, 4.0, length(outside) + (fine - 0.5) * 9.0);

	vec4 c = cobble(ground);
	// Longe da câmera as pedras são menores que um pixel: some com o relevo para não cintilar.
	float near = 1.0 - smoothstep(0.12, 0.4, length(fwidth(ground)));
	vec3 grain = texture(stone_albedo, ground / 3.0).rgb;
	float luma = dot(grain, vec3(0.3, 0.6, 0.1));
	vec3 stone = vec3(0.135, 0.13, 0.12) * (0.65 + 0.7 * mix(0.5, c.w, near)) * (0.6 + luma * 1.6);
	vec3 joint = vec3(0.05, 0.047, 0.04);
	vec3 paving = mix(joint, stone, mix(0.82, c.z, near));
	// Manchas de terra acumulada sobre o calçamento.
	float grime = smoothstep(0.52, 0.72, broad * 0.6 + fine * 0.4);
	vec3 dirt = texture(dirt_albedo, ground / 7.0).rgb;
	float dirt_luma = dot(dirt, vec3(0.3, 0.6, 0.1));
	paving = mix(paving, vec3(0.13, 0.11, 0.08) * (0.5 + dirt_luma * 1.8), grime * 0.75);

	vec3 grass = mix(vec3(0.09, 0.11, 0.05), vec3(0.16, 0.14, 0.09), smoothstep(0.4, 0.6, fine)) * (0.4 + dirt_luma * 2.0);

	ALBEDO = mix(paving, grass, wild) * mix(0.8, 1.2, broad);
	vec3 bumps = vec3(c.x * 0.45 * near * (1.0 - grime * 0.6) + 0.5, -c.y * 0.45 * near * (1.0 - grime * 0.6) + 0.5, 1.0);
	NORMAL_MAP = mix(bumps, texture(dirt_normal, ground / 7.0).rgb, wild);
	// Poças nas partes baixas do calçamento.
	float wet = smoothstep(0.62, 0.7, texture(noise, ground / 31.0 + 0.2).r) * (1.0 - wild);
	ALBEDO *= 1.0 - wet * 0.35;
	ROUGHNESS = mix(mix(0.85, 0.95, wild), 0.25, wet);
	SPECULAR = 0.35;
}
