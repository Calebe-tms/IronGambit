shader_type sky;

// Céu do deserto: poeira quente no horizonte, sol baixo e um gigante gasoso com anel.
uniform sampler2D noise : filter_linear_mipmap, repeat_enable;
uniform vec3 planet_direction = vec3(-0.35, 0.3, -1.0);

void sky() {
	vec3 dir = EYEDIR;
	float up = clamp(dir.y, 0.0, 1.0);
	vec3 color = mix(vec3(0.86, 0.55, 0.32), vec3(0.28, 0.30, 0.42), smoothstep(0.0, 0.28, up));
	color = mix(color, vec3(0.05, 0.08, 0.17), smoothstep(0.25, 0.8, up));
	if (dir.y < 0.0) color = mix(vec3(0.86, 0.55, 0.32), vec3(0.30, 0.17, 0.10), clamp(-dir.y * 4.0, 0.0, 1.0));

	// Só para a luz e os reflexos: a areia ao sol, vista de baixo para cima pelas peças.
	if (AT_CUBEMAP_PASS && dir.y < 0.0) color = mix(color, vec3(0.62, 0.34, 0.17), smoothstep(0.0, 0.25, -dir.y));

	vec3 center = normalize(planet_direction);
	float size = 0.2;
	vec3 right = normalize(cross(center, vec3(0.0, 1.0, 0.0)));
	vec3 top = cross(right, center);
	vec2 at = vec2(dot(dir, right), dot(dir, top)) / size;
	float front = step(0.0, dot(dir, center));
	float r = length(at);
	float disc = (1.0 - smoothstep(0.99, 1.0, r)) * front;
	if (disc > 0.0) {
		vec3 normal = vec3(at, sqrt(max(0.0, 1.0 - r * r)));
		float lit = clamp(dot(normal, normalize(vec3(0.75, 0.25, 0.6))), 0.0, 1.0);
		float bands = texture(noise, vec2(at.y * 0.55 + texture(noise, at * 0.2).r * 0.12, 0.6)).r;
		vec3 surface = mix(vec3(0.33, 0.24, 0.28), vec3(0.83, 0.66, 0.52), smoothstep(0.3, 0.7, bands));
		// A atmosfera do planeta daqui vela o gigante.
		color = mix(color, surface * (0.08 + lit), disc * (0.35 + 0.55 * smoothstep(0.02, 0.35, dir.y)));
	}
	vec2 tilted = vec2(at.x * 0.94 + at.y * 0.34, (at.y * 0.94 - at.x * 0.34) * 4.2);
	float ring = length(tilted);
	float band = smoothstep(1.25, 1.35, ring) * (1.0 - smoothstep(1.9, 2.05, ring)) * front;
	if (tilted.y < 0.0 || r > 1.0) color = mix(color, vec3(0.86, 0.74, 0.62),
		band * (0.25 + 0.3 * texture(noise, vec2(ring * 0.9, 0.3)).r) * smoothstep(0.0, 0.15, dir.y));

	if (LIGHT0_ENABLED) {
		float sun = max(0.0, dot(dir, LIGHT0_DIRECTION));
		color += vec3(1.0, 0.62, 0.3) * pow(sun, 24.0) * 0.45 + vec3(1.0, 0.85, 0.6) * smoothstep(0.9994, 0.9997, sun) * 6.0;
	}
	COLOR = color;
}
