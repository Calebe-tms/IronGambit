extends SceneTree
# Converte os modelos do Poly Haven (glTF) em malhas leves, com níveis de detalhe.
# godot --headless --path . -s tools/deserto/simplificar.gd -- PASTA_DOS_GLTF
# Cada nó vira uma malha em assets/cenario/deserto; os postes montados são juntados numa peça só.

const OUT := "res://assets/cenario/deserto/"
# modelo: triângulos desejados por peça
const TARGETS := {
	"namaqualand_boulder_02": 5000, "namaqualand_boulder_03": 5000, "namaqualand_boulder_05": 4000,
	"namaqualand_boulders_01": 1500, "namaqualand_cliff_01": 9000, "namaqualand_rocks_01": 700, "namaqualand_stones_01": 250,
	"quiver_tree_02": 9000, "dead_quiver_trunk": 2200, "dead_quiver_branch_01": 1000,
	"wild_rooibos_bush": 100000, "shrub_03": 100000,
	"modular_electricity_poles": 4000, "concrete_road_barrier": 1200, "modular_industrial_pipes_01": 100000,
}

func _init() -> void:
	var source: String = OS.get_cmdline_user_args()[0]
	DirAccess.make_dir_recursive_absolute(OUT)
	for model: String in TARGETS:
		var state := GLTFState.new()
		var document := GLTFDocument.new()
		var error := document.append_from_file("%s/%s/%s.gltf" % [source, model, model], state)
		if error != OK:
			push_error("%s: %d" % [model, error])
			continue
		var root := document.generate_scene(state)
		var groups := {}
		for node in root.find_children("*", "", true, false):
			var mesh: Mesh = null
			if node is ImporterMeshInstance3D: mesh = node.mesh.get_mesh()
			elif node is MeshInstance3D: mesh = node.mesh
			if mesh == null: continue
			var key: String = node.name
			var move: Transform3D = Transform3D(node.transform.basis, Vector3.ZERO)
			if model == "modular_electricity_poles":
				if not key.begins_with("preset_"): continue
				key = "poste_" + key.substr(7, 2)
				move = node.transform
				move.origin.x += {"poste_01": 2.5, "poste_02": 4.5, "poste_03": 6.5}[key]
			if not groups.has(key): groups[key] = []
			groups[key].append([mesh, move])
		for key: String in groups: save_group(model, key, groups[key])
		root.free()
	quit()

func save_group(model: String, key: String, parts: Array) -> void:
	# Superfícies com o mesmo material viram uma só.
	var tools := {}
	var total := 0
	for part in parts:
		for s in part[0].get_surface_count():
			var material: Material = part[0].surface_get_material(s)
			var id := material.resource_name if material else "sem"
			if not tools.has(id): tools[id] = SurfaceTool.new()
			tools[id].append_from(part[0], s, part[1])
			total += part[0].surface_get_array_index_len(s) / 3
	var result := ImporterMesh.new()
	var kept := 0
	for id: String in tools:
		var arrays: Array = reduce(tools[id].commit_to_arrays(), float(TARGETS[model]) / total)
		kept += arrays[Mesh.ARRAY_INDEX].size() / 3
		result.add_surface(Mesh.PRIMITIVE_TRIANGLES, arrays, [], {}, null, id)
	result.generate_lods(60, 25, [])
	var mesh := result.get_mesh()
	mesh.resource_name = key
	ResourceSaver.save(mesh, OUT + key + ".res", ResourceSaver.FLAG_COMPRESS)
	print("%s: %d -> %d triangulos, %d superficie(s) %s, caixa %s" % [key, total, kept, tools.size(), tools.keys(), mesh.get_aabb()])

func reduce(arrays: Array, ratio: float) -> Array:
	if ratio >= 1: return arrays
	var index: PackedInt32Array = arrays[Mesh.ARRAY_INDEX]
	var wanted := int(index.size() * ratio)
	var full := ImporterMesh.new()
	full.add_surface(Mesh.PRIMITIVE_TRIANGLES, arrays)
	full.generate_lods(60, 25, [])
	var best := index
	for i in full.get_surface_lod_count(0):
		var lod := full.get_surface_lod_indices(0, i)
		if absi(lod.size() - wanted) < absi(best.size() - wanted): best = lod
	# Só ficam os vértices usados.
	var map := {}
	var order := PackedInt32Array()
	var fresh := PackedInt32Array()
	for v in best:
		if not map.has(v):
			map[v] = order.size()
			order.append(v)
		fresh.append(map[v])
	var out := []
	out.resize(Mesh.ARRAY_MAX)
	for a in [Mesh.ARRAY_VERTEX, Mesh.ARRAY_NORMAL, Mesh.ARRAY_TEX_UV]:
		if arrays[a] == null: continue
		var from = arrays[a]
		var to = from.duplicate()
		to.resize(order.size())
		for i in order.size(): to[i] = from[order[i]]
		out[a] = to
	var tangents := PackedFloat32Array()
	if arrays[Mesh.ARRAY_TANGENT] != null:
		for v in order:
			for k in 4: tangents.append(arrays[Mesh.ARRAY_TANGENT][v * 4 + k])
		out[Mesh.ARRAY_TANGENT] = tangents
	out[Mesh.ARRAY_INDEX] = fresh
	return out
