shader_type spatial;
#include "desert_common.gdshaderinc"

// Deserto: areia, cascalho e rocha escolhidos pela inclinação e por manchas, tudo projetado no mundo.
// A malha traz em UV a distância até o eixo da estrada e a posição ao longo dela, e em UV2 a distância
// até a borda da praça (negativa dentro) e quanto do chão é barro seco.
uniform sampler2D sand_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D sand_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D gravel_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D gravel_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rock_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rock_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D red_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D crust_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D mud_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D mud_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D slab_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D slab_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D road_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D road_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
// Pedra solta (o arco) é rocha em todas as faces; no chão, a rocha só aparece nas encostas.
uniform float loose_rock = 0.0;

varying vec3 place;
varying vec3 facing;

void vertex() {
	place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	facing = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

vec2 random2(vec2 p) {
	return fract(sin(vec2(dot(p, vec2(127.1, 311.7)), dot(p, vec2(269.5, 183.3)))) * 43758.5453);
}

// Placas partidas: x é a distância até a fenda mais próxima, y um número por placa.
vec2 plates(vec2 p) {
	vec2 cell = floor(p), f = fract(p);
	vec2 nearest = vec2(0.0), id = vec2(0.0);
	float best = 9.0;
	for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) {
		vec2 o = vec2(float(i), float(j)), r = o + random2(cell + o) - f;
		float d = dot(r, r);
		if (d < best) { best = d; nearest = r; id = cell + o; }
	}
	float edge = 9.0;
	for (int j = -2; j <= 2; j++) for (int i = -2; i <= 2; i++) {
		vec2 o = vec2(float(i), float(j)), r = o + random2(cell + o) - f;
		if (dot(r - nearest, r - nearest) > 0.0001) edge = min(edge, dot(0.5 * (nearest + r), normalize(r - nearest)));
	}
	return vec2(edge, random2(id + 7.0).x);
}

void fragment() {
	vec3 n = normalize(facing);
	vec3 weight = pow(abs(n), vec3(4.0));
	weight /= weight.x + weight.y + weight.z;

	float patches = texture(noise, place.xz * 0.0085 + 0.37).r;
	float grain = texture(noise, place.xz * 0.11).r;
	float fine = texture(noise, place.xz * 0.6).r;

	vec3 tint = sand_color(place.xz);
	vec3 sand = mix(luminance_tint(texture(sand_albedo, place.xz * 0.16).rgb, tint), tint, 0.45);
	// Manchas de areia vermelha e de crosta.
	float red = smoothstep(0.5, 0.66, texture(noise, place.xz * 0.0062 + 0.15).r + (grain - 0.5) * 0.15);
	sand = mix(sand, texture(red_albedo, place.xz * 0.2).rgb * vec3(1.15, 0.8, 0.55), red * 0.6);
	float crust = smoothstep(0.55, 0.7, texture(noise, place.xz * 0.011 + 0.72).r + (grain - 0.5) * 0.3);
	sand = mix(sand, texture(crust_albedo, place.xz * 0.14).rgb * 1.7, crust * 0.65);
	// Ondulações que o vento deixa na areia.
	float phase = dot(place.xz, vec2(0.92, 0.39)) * 4.2 + texture(noise, place.xz * 0.012).r * 7.0;
	float windy = smoothstep(0.5, 0.7, texture(noise, place.xz * 0.013 + 0.61).r) * (1.0 - loose_rock);
	sand *= 1.0 + sin(phase) * 0.035 * windy;
	vec3 gravel = luminance_tint(texture(gravel_albedo, place.xz * 0.13).rgb, vec3(0.30, 0.19, 0.12));
	float bare = smoothstep(0.45, 0.8, patches + (grain - 0.5) * 0.45) * 0.85;
	vec3 ground = mix(sand, gravel, bare);
	vec3 flat_normal = mix(texture(sand_normal, place.xz * 0.16).rgb, texture(gravel_normal, place.xz * 0.13).rgb, bare);
	float bump_force = 1.0;

	if (loose_rock < 0.5) {
		// Barro seco no leito do rio e nas crateras.
		float mud = smoothstep(0.35, 0.6, UV2.y + (grain - 0.5) * 0.5);
		if (mud > 0.001) {
			ground = mix(ground, texture(mud_albedo, place.xz * 0.17).rgb * vec3(0.56, 0.44, 0.35), mud);
			flat_normal = mix(flat_normal, texture(mud_normal, place.xz * 0.17).rgb, mud);
			bump_force = mix(bump_force, 1.6, mud);
		}
		// Praça: laje antiga partida, com areia nas fendas e as bordas comidas.
		float inside = 1.0 - smoothstep(-2.5, 0.5, UV2.x + (grain - 0.5) * 9.0);
		if (inside > 0.001) {
			vec2 warp = place.xz + (vec2(grain, fine) - 0.5) * 1.3;
			vec2 plate = plates(warp * 0.17);
			float slab = inside * smoothstep(0.02, 0.05, plate.x - (fine - 0.5) * 0.05) * step(0.12, plate.y);
			// A areia avança sobre as placas em alguns pontos.
			slab *= 1.0 - smoothstep(0.52, 0.66, texture(noise, place.xz * 0.021 + 0.5).r + (fine - 0.5) * 0.25) * 0.9;
			vec3 stone = luminance_tint(texture(slab_albedo, place.xz * 0.12).rgb, mix(vec3(0.42, 0.20, 0.125), vec3(0.56, 0.32, 0.20), plate.y));
			stone *= mix(0.55, 1.0, smoothstep(0.03, 0.12, plate.x));
			ground = mix(ground, stone, slab);
			flat_normal = mix(flat_normal, texture(slab_normal, place.xz * 0.12).rgb, slab);
			bump_force = mix(bump_force, 1.3, slab);
		}
		// Estrada: asfalto quebrado, faixa apagada e areia por cima.
		float across = abs(UV.x) + (grain - 0.5) * 2.2 + (fine - 0.5) * 0.7;
		float road = (1.0 - smoothstep(3.6, 3.9, across)) * smoothstep(30.0, 35.0, UV.y + (grain - 0.5) * 8.0);
		if (road > 0.001) {
			float drift = smoothstep(0.5, 0.62, texture(noise, place.xz * 0.017 + 0.23).r + (fine - 0.5) * 0.2 + abs(UV.x) * 0.02);
			float hole = 1.0 - smoothstep(0.24, 0.3, texture(noise, place.xz * 0.05 + 0.81).r);
			road *= 1.0 - max(drift * 0.92, hole);
			vec3 asphalt = luminance_tint(texture(road_albedo, UV * 0.2).rgb, vec3(0.17, 0.145, 0.13));
			float line = (1.0 - smoothstep(0.09, 0.12, abs(UV.x))) * step(0.45, fract(UV.y / 7.0)) * smoothstep(0.35, 0.6, fine + 0.1);
			asphalt = mix(asphalt, vec3(0.55, 0.40, 0.14), line * 0.8);
			ground = mix(ground, asphalt, road);
			flat_normal = mix(flat_normal, texture(road_normal, UV * 0.2).rgb, road);
		}
		// Marcas de esteira ao lado da estrada.
		float lane = abs(abs(UV.x + 6.6 - sin(UV.y * 0.06) * 1.4) - 1.1);
		float track = (1.0 - smoothstep(0.24, 0.34, lane)) * smoothstep(36.0, 46.0, UV.y) * smoothstep(0.3, 0.5, patches);
		ground *= 1.0 - track * (0.16 + 0.2 * step(0.5, fract(UV.y * 2.2)));
	}

	vec3 rock = texture(rock_albedo, place.zy * 0.09).rgb * weight.x + texture(rock_albedo, place.xz * 0.09).rgb * weight.y
		+ texture(rock_albedo, place.xy * 0.09).rgb * weight.z;
	// Camadas de sedimento.
	float layer = place.y * 0.85 + texture(noise, place.xz * 0.012).r * 5.0;
	float strata = texture(noise, vec2(layer * 0.11, 0.21)).r;
	rock = luminance_tint(rock, mix(vec3(0.24, 0.11, 0.065), vec3(0.42, 0.24, 0.135), smoothstep(0.3, 0.7, strata)));
	float steep = 1.0 - smoothstep(0.72, 0.9, n.y + (grain - 0.5) * 0.18);
	float stone_part = mix(steep, 1.0 - smoothstep(0.93, 0.99, n.y) * 0.55, loose_rock);
	ALBEDO = mix(ground, rock, stone_part) * cloud_shade(place.xz, TIME);

	vec2 bump = (flat_normal.xy * 2.0 - 1.0) * vec2(1.0, -1.0) * bump_force;
	bump += vec2(0.92, 0.39) * cos(phase) * 0.12 * windy * (1.0 - bare);
	vec3 side = (texture(rock_normal, place.zy * 0.09).rgb * weight.x + texture(rock_normal, place.xy * 0.09).rgb * weight.z
		+ texture(rock_normal, place.xz * 0.09).rgb * weight.y) * 2.0 - 1.0;
	vec3 bent = n + mix(vec3(bump.x, 0.0, bump.y), vec3(side.x, side.y, -side.x) * 1.3, stone_part) * 0.8;
	NORMAL = normalize((VIEW_MATRIX * vec4(normalize(bent), 0.0)).xyz);
	ROUGHNESS = 0.95;
	SPECULAR = 0.12;
}
