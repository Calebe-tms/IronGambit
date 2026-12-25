shader_type spatial;

// Palco da exposição. Só tem o lado de cima: visto por baixo, some e deixa ver o robô.
uniform vec3 background : source_color;
uniform vec3 accent : source_color;
uniform float radius = 4.0;
// Quanto o robô já andou; o chão desliza sob os pés dele.
uniform float walked = 0.0;

varying vec3 place;

void vertex() {
	place = VERTEX;
}

float line(float at, float width) {
	return 1.0 - smoothstep(width, width + fwidth(at) * 1.5, abs(at));
}

void fragment() {
	float r = length(place.xz);
	float inside = 1.0 - smoothstep(radius - 0.02, radius, r);
	vec2 grid = abs(fract(vec2(place.x, place.z + walked) + 0.5) - 0.5);
	float lines = max(line(grid.x, 0.008), line(grid.y, 0.008)) * inside;
	float ring = line(r - radius, 0.025);
	float fade = smoothstep(radius, radius * 5.0, r);
	ALBEDO = mix(vec3(0.012), vec3(0.028), inside) + lines * 0.05;
	ALBEDO *= 1.0 - fade;
	ROUGHNESS = mix(0.9, 0.55, inside);
	SPECULAR = 0.3 * (1.0 - fade);
	EMISSION = accent * ring * 1.6 + background * fade;
}
