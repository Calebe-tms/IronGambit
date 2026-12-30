shader_type spatial;

// Metade do campo de jogo; fora dele o chão escurece.
uniform float half_size = 34.0;

varying vec2 place;

void vertex() {
	place = VERTEX.xz;
}

float grid(float cell, float width) {
	vec2 at = abs(fract(place / cell + 0.5) - 0.5) * cell;
	vec2 soft = fwidth(place);
	vec2 line = 1.0 - smoothstep(vec2(width), vec2(width) + soft * 1.5, at);
	// De longe a linha fina some em vez de cintilar.
	line *= 1.0 - smoothstep(cell * 0.15, cell * 0.5, soft);
	return max(line.x, line.y);
}

void fragment() {
	float inside = 1.0 - step(half_size, max(abs(place.x), abs(place.y)));
	float lines = grid(2.0, 0.015) * 0.35 + grid(10.0, 0.05);
	ALBEDO = mix(vec3(0.035, 0.042, 0.055), vec3(0.06, 0.072, 0.092), inside) + lines * inside * 0.04;
	ROUGHNESS = 0.9;
	SPECULAR = 0.2;
}
