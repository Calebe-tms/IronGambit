shader_type spatial;

// Campo da Sobrevivência: capim com manchas, terra batida em volta da base e estradas em oito direções.
uniform sampler2D dirt_albedo : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D dirt_normal : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D stone_albedo : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D noise : repeat_enable, filter_linear_mipmap;

varying vec2 ground;

void vertex() {
	ground = VERTEX.xz;
}

void fragment() {
	float broad = texture(noise, ground / 160.0).r;
	float patch_ = texture(noise, ground / 43.0 + 0.3).r;
	float fine = texture(noise, ground / 9.0 + 0.5).r;
	float grain = dot(texture(dirt_albedo, ground / 3.5).rgb, vec3(0.3, 0.6, 0.1));
	float pebble = dot(texture(stone_albedo, ground / 2.2).rgb, vec3(0.3, 0.6, 0.1));
	float speck = texture(noise, ground / 2.3).r;

	vec3 grass = mix(vec3(0.055, 0.085, 0.028), vec3(0.125, 0.15, 0.048), smoothstep(0.35, 0.65, fine));
	grass = mix(grass, vec3(0.2, 0.17, 0.075), smoothstep(0.5, 0.68, patch_) * 0.8); // capim seco
	grass = mix(grass, vec3(0.045, 0.075, 0.03), smoothstep(0.55, 0.7, broad));
	grass *= 0.55 + grain * 1.3 + (speck - 0.5) * 0.7;

	vec3 earth = mix(vec3(0.135, 0.105, 0.07), vec3(0.23, 0.19, 0.125), fine) * (0.5 + grain * 1.7);
	earth = mix(earth, vec3(0.34, 0.31, 0.25) * (0.5 + pebble * 1.8), smoothstep(0.7, 0.8, speck) * 0.3);

	// Estradas: distância até o raio mais próximo, entortada por ruído.
	float away = length(ground);
	vec2 warp = vec2(texture(noise, ground / 90.0).r, texture(noise, ground / 90.0 + 0.5).r) - 0.5;
	vec2 bent = ground + warp * 24.0 * smoothstep(20.0, 60.0, away);
	float slice = PI / 4.0;
	float angle = atan(bent.y, bent.x);
	float off = angle - round(angle / slice) * slice;
	float side = abs(sin(off)) * length(bent);
	float road = 1.0 - smoothstep(2.6, 5.0, side + (fine - 0.5) * 4.0);
	float yard = 1.0 - smoothstep(20.0, 34.0, away + (patch_ - 0.5) * 26.0 + (fine - 0.5) * 8.0);
	float bare = smoothstep(0.68, 0.82, patch_ * 0.6 + broad * 0.4) * 0.5;
	float soil = max(max(road, yard), bare);
	// Sulcos das rodas, com capim no meio da estrada.
	float ruts = (1.0 - smoothstep(0.2, 0.7, abs(side - 1.5))) * road * (1.0 - yard);
	float crown = (1.0 - smoothstep(0.1, 0.6, side)) * road * (1.0 - yard) * smoothstep(0.45, 0.6, fine);

	vec3 color = mix(grass, earth, soil);
	color *= 1.0 - ruts * 0.3;
	color = mix(color, grass, crown * 0.7);
	ALBEDO = color * mix(0.85, 1.15, broad);
	NORMAL_MAP = texture(dirt_normal, ground / 3.5).rgb;
	NORMAL_MAP_DEPTH = 1.4;
	ROUGHNESS = 0.95;
	SPECULAR = 0.2;
}
