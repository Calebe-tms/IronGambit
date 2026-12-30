// Boomstrider: marfim escamado e carne úmida. O fundo dos jatos acende quando ele enche.
shader_type spatial;

uniform sampler2D albedo : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D normals : hint_normal, filter_linear_mipmap_anisotropic;
uniform sampler2D orm : filter_linear_mipmap_anisotropic; // oclusão, aspereza e garganta dos jatos
instance uniform float heat = 0.0;

void fragment() {
	vec3 color = texture(albedo, UV).rgb, surface = texture(orm, UV).rgb;
	ALBEDO = color;
	AO = surface.r;
	AO_LIGHT_AFFECT = 0.3;
	ROUGHNESS = mix(surface.g, 0.85, surface.b);
	METALLIC = 0.0;
	SPECULAR = mix(0.45, 0.05, surface.b); // o fundo dos jatos não espelha o céu
	NORMAL_MAP = texture(normals, UV).rgb;
	// Verde-ácido dos Nhar'ek, de dentro para fora.
	EMISSION = vec3(0.26, 1.0, 0.04) * surface.b * surface.b * heat * 2.4;
}
