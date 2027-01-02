shader_type spatial;
// Mapa 2D deitado no chão: as cores saem como foram pintadas, sem luz, com uma grade fraca e a névoa por cima.
render_mode unshaded;

// Meio lado, em metros, do quadrado que a pintura cobre.
uniform float half_size = 100.0;
uniform sampler2D paint : source_color, filter_linear_mipmap, repeat_disable;
// O alfa é quanto a névoa escurece; sem textura, não há névoa.
uniform sampler2D fog : hint_default_transparent, filter_linear, repeat_disable;

varying vec2 place;

void vertex() {
	place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz;
}

void fragment() {
	vec2 uv = place / (half_size * 2.0) + 0.5;
	vec2 at = abs(fract(place / 10.0 + 0.5) - 0.5) * 10.0;
	vec2 soft = fwidth(place);
	vec2 line = 1.0 - smoothstep(vec2(0.05), vec2(0.05) + soft * 1.5, at);
	line *= 1.0 - smoothstep(1.5, 5.0, soft); // de longe a grade some em vez de cintilar
	ALBEDO = (texture(paint, uv).rgb + max(line.x, line.y) * 0.02) * (1.0 - texture(fog, uv).a);
}
