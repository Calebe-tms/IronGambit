shader_type spatial;
#include "amostra_comum.gdshaderinc"

// Chão da amostra: terra, trilha e mato pela pintura; piso antigo em anéis em volta da base e em placas na estrada.
uniform sampler2D soil_map : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D soil_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D stone_map : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D stone_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rock_map : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec2 plaza = vec2(-24.0, -6.0);
uniform float plaza_radius = 29.0;
uniform vec2 road = vec2(0.966, 0.259);
// Mapa das rotas: os trechos de estrada calçada (início xy, fim zw), no lugar da estrada única.
uniform vec4 lanes[48];
uniform int lane_count = 0;

varying vec3 place;
varying vec3 facing;

void vertex() { place = VERTEX; facing = NORMAL; }

float lum(vec3 c) { return dot(c, vec3(0.3, 0.55, 0.15)); }
vec2 random2(vec2 p) { return fract(sin(vec2(dot(p, vec2(127.1, 311.7)), dot(p, vec2(269.5, 183.3)))) * 43758.5453); }

// Rachaduras: distância até a fenda mais próxima.
float crack(vec2 p) {
	vec2 cell = floor(p), f = fract(p), nearest = vec2(0.0);
	float best = 9.0, edge = 9.0;
	for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) {
		vec2 o = vec2(float(i), float(j)), r = o + random2(cell + o) - f;
		if (dot(r, r) < best) { best = dot(r, r); nearest = r; }
	}
	for (int j = -2; j <= 2; j++) for (int i = -2; i <= 2; i++) {
		vec2 o = vec2(float(i), float(j)), r = o + random2(cell + o) - f;
		if (dot(r - nearest, r - nearest) > 0.0001) edge = min(edge, dot(0.5 * (nearest + r), normalize(r - nearest)));
	}
	return edge;
}

void fragment() {
	vec2 p = place.xz;
	vec4 mark = texture(marks, map_uv(p));
	mark.r *= cena_unida;
	float broad = texture(noise, p * 0.02 + 0.3).r, grain = texture(noise, p * 0.13).r, fine = texture(noise, p * 0.55).r;
	// Duas escalas giradas: a repetição da textura não aparece de longe.
	vec3 soil = mix(texture(soil_map, p * 0.16).rgb, texture(soil_map, vec2(p.y * 0.8 - p.x * 0.6, p.x * 0.8 + p.y * 0.6) * 0.053).rgb, 0.5);
	vec3 color = ground_color(p) * (0.45 + lum(soil) * 1.9) * mix(0.8, 1.2, fine);
	vec3 bump = texture(soil_normal, p * 0.16).rgb;

	// Placas: x é a distância até a junta, em metros; yz identificam a pedra.
	vec2 q = p - plaza + (vec2(grain, fine) - 0.5) * 0.35;
	float r = length(q), along = dot(q, road), across = dot(q, vec2(-road.y, road.x));
	const float ring = 3.7;
	float index = floor(r / ring), count = max(4.0, floor(6.2832 * (index + 0.5) * ring / 4.6));
	float turn = (atan(q.y, q.x) / 6.2832 + 0.5) * count + random2(vec2(index, 3.0)).x;
	vec2 in_ring = vec2(fract(r / ring) * ring, fract(turn) * 6.2832 * r / count);
	vec2 size = vec2(ring, 6.2832 * r / count);
	float joint = min(min(in_ring.x, size.x - in_ring.x), min(in_ring.y, size.y - in_ring.y));
	vec2 id = vec2(index, mod(floor(turn), count));
	float laid = 1.0 - smoothstep(plaza_radius - 5.0, plaza_radius + 3.0, r + (broad - 0.5) * 16.0);
	bool on_road = lane_count == 0 && r > plaza_radius - 2.0 && along > 0.0 && abs(across) < 5.6;
	float reach = 96.0, fade = 48.0;
	for (int k = 0; k < lane_count && r < 240.0; k++) {
		vec2 from = lanes[k].xy, way = lanes[k].zw - from;
		float len = length(way);
		vec2 dir = way / len, rel = p - from + (vec2(grain, fine) - 0.5) * 0.35;
		float t = dot(rel, dir), side = dot(rel, vec2(-dir.y, dir.x));
		if (r > plaza_radius - 2.0 && t >= 0.0 && t <= len && abs(side) < 5.6) {
			on_road = true;
			along = t;
			across = side;
			reach = 10000.0;
			fade = 9999.0;
		}
	}
	if (on_road) {
		float row = floor(along / 4.2);
		vec2 slab = vec2(fract(along / 4.2) * 4.2, fract((across + 5.6) / 3.73 + mod(row, 2.0) * 0.5) * 3.73);
		joint = min(min(slab.x, 4.2 - slab.x), min(slab.y, 3.73 - slab.y));
		id = vec2(row + 50.0, floor((across + 5.6) / 3.73 + mod(row, 2.0) * 0.5));
		laid = (1.0 - smoothstep(fade, reach, along + (broad - 0.5) * 40.0)) * smoothstep(5.6, 5.0, abs(across) + (grain - 0.5) * 1.4);
	}
	vec2 dice = random2(id + 11.0);
	// Pedras que faltam: mais longe do centro, mais buracos. Terra e mato avançam pelas juntas.
	float kept = step(dice.x, laid * 1.25) * smoothstep(0.1, 0.4, laid);
	float invaded = smoothstep(0.52, 0.72, texture(noise, p * 0.027 + 0.61).r + (fine - 0.5) * 0.3 + mark.r * 0.28 + mark.g * 0.1);
	float stone = kept * smoothstep(0.05, 0.13, joint - (fine - 0.5) * 0.16) * (1.0 - invaded * 0.92);
	float split = crack(q * 0.33 + dice * 7.0);
	float hurt = smoothstep(0.45, 0.8, dice.y + mark.a * 0.8 + mark.r * 0.25);
	vec3 slab_color = mix(vec3(0.098, 0.099, 0.099), vec3(0.172, 0.168, 0.158), dice.y) * (0.5 + lum(texture(stone_map, p * 0.17).rgb) * 1.5);
	// Um anel escuro e outro lavrado desenham a praça.
	if (!on_road && (index == 5.0 || index == 3.0)) slab_color *= index == 5.0 ? 0.62 : 1.0;
	if (!on_road && index == 5.0) slab_color *= 1.0 - 0.5 * smoothstep(0.09, 0.03, abs(abs(in_ring.x - ring * 0.5) - 0.55));
	if (on_road) slab_color *= 1.0 - 0.45 * smoothstep(0.1, 0.03, abs(abs(across) - 4.6));
	slab_color *= mix(1.0, 0.35, smoothstep(0.045, 0.012, split) * hurt);
	slab_color *= mix(0.62, 1.0, smoothstep(0.1, 0.45, joint));
	slab_color = mix(slab_color, ground_color(p), 0.10 + 0.2 * broad);
	color = mix(color * mix(1.0, 0.62, kept * (1.0 - stone) * 0.8), slab_color, stone);
	bump = mix(bump, texture(stone_normal, p * 0.17).rgb, stone);
	float slope = smoothstep(0.05, 0.14, joint);
	vec2 lip = vec2(dFdx(joint), dFdy(joint));

	// Rocha nas encostas.
	vec3 n = normalize(facing), w = pow(abs(n), vec3(4.0));
	w /= w.x + w.y + w.z;
	vec3 rock = texture(rock_map, place.zy * 0.09).rgb * w.x + texture(rock_map, p * 0.09).rgb * w.y + texture(rock_map, place.xy * 0.09).rgb * w.z;
	float steep = 1.0 - smoothstep(0.74, 0.9, n.y + (grain - 0.5) * 0.2);
	steep *= smoothstep(0.6, 1.0, place.y); // só nos morros: cratera é terra revirada
	color = mix(color, vec3(0.125, 0.103, 0.082) * (0.35 + lum(rock) * 2.0), steep);

	// O pé de cada peça escurece o chão; o fogo o queima.
	color *= 1.0 - 0.72 * mark.r * mix(0.75, 1.15, fine);
	color = mix(color, vec3(0.012, 0.010, 0.009), clamp(mark.a * (0.65 + (grain - 0.5) * 1.2), 0.0, 0.92));

	ALBEDO = color * stage_light(p);
	vec3 tilt = bump * 2.0 - 1.0;
	NORMAL = normalize((VIEW_MATRIX * vec4(normalize(n + vec3(tilt.x, 0.0, -tilt.y) * 0.9), 0.0)).xyz);
	ROUGHNESS = mix(0.95, 0.72, stone * (1.0 - fine * 0.4));
	SPECULAR = mix(0.12, 0.3, stone) * seen(p);
	AO = 1.0 - mark.r * 0.4;
}
