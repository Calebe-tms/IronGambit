shader_type spatial;
render_mode cull_disabled;
#include "desert_common.gdshaderinc"

// Peça construída por código (pedra lavrada ou metal), projetada na própria peça e coberta de areia.
uniform sampler2D albedo_map : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D normal_map : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec3 tint : source_color = vec3(0.6, 0.4, 0.28);
uniform float original = 0.0;
uniform float scale = 0.2;
uniform float dust = 0.8;
uniform float metal = 0.0;
uniform float rough = 0.9;

varying vec3 local;
varying vec3 local_normal;
varying vec3 place;
varying vec3 facing;

void vertex() {
	local = VERTEX;
	local_normal = NORMAL;
	place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	facing = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec3 weight = pow(abs(normalize(local_normal)), vec3(5.0));
	weight /= weight.x + weight.y + weight.z;
	vec3 p = local * scale;
	vec3 color = texture(albedo_map, p.zy * vec2(1.0, -1.0)).rgb * weight.x + texture(albedo_map, p.xz).rgb * weight.y + texture(albedo_map, p.xy * vec2(1.0, -1.0)).rgb * weight.z;
	color = mix(luminance_tint(color, tint), color, original);
	float stain = texture(noise, local.xy * 0.04 + local.zz * 0.03).r;
	color *= 0.72 + stain * 0.56;
	float grain = texture(noise, place.xz * 0.23).r * 0.55 + texture(noise, place.zx * 1.1 + place.y * 0.3).r * 0.45;
	float top = smoothstep(0.5, 1.05, facing.y + (grain - 0.5) * 0.6) * dust;
	color = mix(color, sand_color(place.xz) * (0.85 + grain * 0.3), top);
	ALBEDO = color * cloud_shade(place.xz, TIME);

	vec3 bump = (texture(normal_map, p.zy * vec2(1.0, -1.0)).rgb * weight.x + texture(normal_map, p.xz).rgb * weight.y
		+ texture(normal_map, p.xy * vec2(1.0, -1.0)).rgb * weight.z) * 2.0 - 1.0;
	vec3 bent = facing + (weight.x * vec3(0.0, bump.y, bump.x) + weight.y * vec3(bump.x, 0.0, -bump.y) + weight.z * vec3(bump.x, bump.y, 0.0)) * 0.8 * (1.0 - top * 0.7);
	NORMAL = normalize((VIEW_MATRIX * vec4(normalize(bent), 0.0)).xyz) * (FRONT_FACING ? 1.0 : -1.0);
	METALLIC = metal * (1.0 - top);
	ROUGHNESS = mix(rough, 0.95, top);
	SPECULAR = 0.25;
}
