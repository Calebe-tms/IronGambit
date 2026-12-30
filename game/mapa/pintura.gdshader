shader_type spatial;
#include "res://game/mapa/cena_unida.gdshaderinc"

// COLOR: r pintura do time, g luz, b quina gasta, a claridade do metal (0,15 estrutura, 0,36 blindagem, 0,85 aço).
// UV: metros. UV2: distância até a borda da chapa e a maior distância possível nela, em metros.
uniform vec3 team : source_color;
uniform sampler2D albedo_map : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D normal_map : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D arm_map : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D grime_map : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
// 0 inteira, 1 carcaça queimada.
instance uniform float burn = 0.0;
// Quanto, de longe, a blindagem puxa para a cor do time. Construções grandes não precisam.
uniform float team_fade = 1.0;
// Até que altura a poeira do chão sobe na cena unida, em metros.
uniform float dust_height = 0.9;
// Pintura própria de uma civilização: cor da blindagem e das luzes. Alfa 0 mantém o padrão.
uniform vec4 plate : source_color = vec4(0.0);
uniform vec4 lamp : source_color = vec4(0.0);
// 1: tinta fosca, sem o brilho do metal, e luz de cor chapada.
uniform float matte = 0.0;

varying vec3 local;

float luminance(vec3 c) {
	return dot(c, vec3(0.2126, 0.7152, 0.0722));
}

void vertex() {
	local = VERTEX;
}

void fragment() {
	float accent = COLOR.r;
	float light = COLOR.g;
	float lens = step(0.1, light);
	float bright = COLOR.a;

	// Riscos finos da chapa, manchas largas de óleo e poeira e o grão da fundição.
	float scratch = clamp(luminance(texture(albedo_map, UV * 0.9).rgb) / 0.07, 0.3, 2.2);
	float grime = clamp(luminance(texture(grime_map, UV * 0.37 + local.zx * 0.21).rgb) / 0.055, 0.0, 2.0) * 0.5;
	float grain = clamp(luminance(texture(grime_map, UV * 2.3).rgb) / 0.055, 0.0, 2.0) * 0.5;
	float rough = texture(arm_map, UV * 0.9).g;

	vec3 steel = mix(vec3(0.03, 0.032, 0.037), vec3(0.34, 0.35, 0.37), bright * bright);
	vec3 paint = team * mix(0.4, 0.9, grime);
	steel = mix(steel, plate.rgb * mix(0.7, 1.1, grime), plate.a * (1.0 - step(0.08, abs(bright - 0.36))));
	vec3 color = mix(steel, paint, accent) * mix(0.6, 1.25, grime) * mix(0.75, 1.2, grain) * mix(1.0, scratch, 0.4);

	// Quinas sem tinta, falhadas pelas manchas; perto delas a chapa também lasca.
	float chips = smoothstep(0.35, 0.75, grain * 0.6 + grime * 0.4 + (scratch - 1.0) * 0.3);
	// Traço mais fino que um pixel vira pontilhado: ele alarga até caber em um e perde força na mesma medida.
	float pixel = fwidth(UV2.x);
	float rim = smoothstep(max(0.016, pixel), 0.0, UV2.x) * min(1.0, 0.016 / max(pixel, 0.0001)) * step(0.001, UV2.y) * step(UV2.x, UV2.y - 0.001);
	float wear = max(COLOR.b * mix(0.04, 0.75, chips), rim * smoothstep(0.55, 0.8, grain) * 0.6) * (1.0 - lens);

	// De longe, na batalha, o contorno claro some e a blindagem puxa para a cor do time, para o lado ser visível.
	float far = smoothstep(14.0, 34.0, length(VERTEX)) * team_fade;
	wear *= (1.0 - far * 0.7) * (1.0 - matte * 0.55);
	color = mix(color, vec3(0.44, 0.43, 0.41), wear * 0.75);
	color = mix(color, team * mix(0.12, 0.3, grime), far * 0.6 * (1.0 - accent));

	// Vinco gravado nas chapas grandes.
	float groove = smoothstep(0.11, 0.16, UV2.y) * smoothstep(0.006 + pixel, 0.002, abs(UV2.x - 0.045)) * min(1.0, 0.008 / (0.008 + pixel)) * (1.0 - accent) * (1.0 - lens);
	color *= 1.0 - groove * 0.8;

	// Na cena unida as construções mostram o uso: manchas largas, escorridos nas paredes e tinta comida.
	float used = cena_unida * smoothstep(1.2, 2.2, dust_height);
	if (used > 0.0) {
		vec3 up = (INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz;
		float around = local.x * 0.9 + local.z * 0.7;
		float run = clamp(luminance(texture(grime_map, vec2(around * 0.42, local.y * 0.045)).rgb) / 0.055, 0.0, 2.0) * 0.5;
		float blot = clamp(luminance(texture(grime_map, local.xz * 0.11 + local.y * 0.07).rgb) / 0.055, 0.0, 2.0) * 0.5;
		float eaten = smoothstep(0.52, 0.66, blot * 0.55 + grain * 0.45) * accent;
		color = mix(color, steel * mix(0.6, 1.25, grime), eaten * 0.85 * used);
		color *= mix(1.0, mix(0.38, 1.12, smoothstep(0.2, 0.75, mix(blot, run, 1.0 - abs(up.y)))), used);
		color *= mix(1.0, 0.72, accent * used);
	}
	float soot = burn * 0.93;
	ALBEDO = mix(united(color, (INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).y + (grime - 0.5) * dust_height * 0.5, dust_height), vec3(0.012), soot) * (1.0 - lens);
	NORMAL_MAP = texture(normal_map, UV * 0.9).rgb;
	NORMAL_MAP_DEPTH = mix(1.3, 0.7, matte);
	float shine = 0.54 + (rough - 0.5) * 0.35 + (0.5 - grime) * 0.3 + (0.5 - grain) * 0.25;
	ROUGHNESS = mix(clamp(mix(shine, 0.38, wear * 0.6) + groove * 0.4, 0.27, 0.9), 0.95, soot);
	METALLIC = mix(mix(mix(0.7, 0.35, far), 0.25, accent * (1.0 - wear)), 0.0, soot);
	ROUGHNESS = mix(ROUGHNESS, max(ROUGHNESS, 0.72), matte);
	METALLIC = mix(METALLIC, METALLIC * 0.3, matte);
	SPECULAR = mix(0.5, 0.3, matte);
	AO = 1.0 - groove * 0.7;

	// Olho: centro quase branco e anéis cada vez mais puros até a borda. Na luz, UV2 é a distância até o centro.
	float r = UV2.x / max(UV2.y, 0.001);
	vec3 glow = mix(team, lamp.rgb, lamp.a);
	vec3 pure = glow / max(max(glow.r, glow.g), glow.b);
	vec3 hot = mix(mix(pure, vec3(1.0), 0.6) * 2.6, pure * 1.5, smoothstep(0.12, 0.5, r));
	hot *= 1.0 - 0.75 * smoothstep(0.05, 0.02, abs(r - 0.56)) - 0.6 * smoothstep(0.05, 0.02, abs(r - 0.82));
	hot *= mix(1.0, 0.55, smoothstep(0.6, 1.0, r));
	hot = mix(hot, pure * 1.25, matte);
	EMISSION = (hot * light + team * accent * 0.06) * (1.0 - burn);
}
