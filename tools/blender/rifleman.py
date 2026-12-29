"""Constrói o Rifleman dos Vorrak do zero e grava assets/models/rifleman.glb.

blender --background --python tools/blender/rifleman.py -- [--ver=PASTA] [--etapa=modelo|tudo]
"""
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)
bpy.ops.wm.read_factory_settings(use_empty=True)

import rifleman_base as base  # noqa: E402
import rifleman_modelo as modelo  # noqa: E402
import rifleman_anima as anima  # noqa: E402

ARGS = dict(a[2:].split("=", 1) for a in sys.argv[sys.argv.index("--") + 1:] if "=" in a) if "--" in sys.argv else {}


def body():
    """O corpo humano por baixo: o manequim (CC0) esticado até as juntas da prancha."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=os.path.join(ROOT, "assets", "models", "soldado.glb"))
    new = [o for o in bpy.data.objects if o not in before]
    rig = next(o for o in new if o.type == "ARMATURE")
    skins = [o for o in new if o.type == "MESH" and o.find_armature()]
    if rig.animation_data:
        rig.animation_data_clear()
    for bone in rig.pose.bones:
        bone.matrix_basis = Matrix()
    bpy.context.view_layer.update()
    J = {k: base.P(*v) for k, v in modelo.JOINTS.items()}

    def at(name, side):
        p = J[name].copy()
        p.x *= side
        return p
    chain = [("DEF-hips", J["hips"], J["spine1"]), ("DEF-spine.001", J["spine1"], J["spine2"]), ("DEF-spine.002", J["spine2"], J["chest"]),
             ("DEF-spine.003", J["chest"], J["neck"]), ("DEF-neck", J["neck"], J["head"]), ("DEF-head", J["head"], J["top"])]
    for s, side in (("L", 1), ("R", -1)):
        for bone, a, b in (("shoulder", "shoulder", "upper_arm"), ("upper_arm", "upper_arm", "forearm"), ("forearm", "forearm", "hand"), ("hand", "hand", "fingers"),
                           ("thigh", "thigh", "shin"), ("shin", "shin", "foot"), ("foot", "foot", "toe"), ("toe", "toe", "tip")):
            chain.append((f"DEF-{bone}.{s}", at(a, side), at(b, side)))
    inverse = rig.matrix_world.inverted()
    names = {b.name.replace("DEF-", "").replace(".", "").lower(): b.name for b in rig.data.bones}
    for name, a, b in chain:
        bone = rig.pose.bones[names[name.replace("DEF-", "").replace(".", "").lower()]]
        rest = bone.bone.matrix_local
        world = rig.matrix_world.to_3x3() @ rest.to_3x3()
        # Direção de descanso até a próxima junta; o eixo do osso é Y.
        turn = world.col[1].normalized().rotation_difference((b - a).normalized()).to_matrix()
        size = (b - a).length / (bone.bone.length * rig.matrix_world.to_scale().x)
        thick = {"upper_arm": 0.8, "forearm": 0.62, "hand": 0.02, "head": 0.02, "neck": 0.55, "foot": 0.3, "toe": 0.2, "shin": 0.5, "thigh": 0.68}.get(name[4:].split(".")[0], 0.8) / 1.23
        rotation = (turn @ world).normalized()
        matrix = Matrix.Translation(a) @ rotation.to_4x4() @ Matrix.Diagonal((thick, size if thick > 0.1 else 0.02, thick, 1))
        bone.matrix = inverse @ matrix
        bpy.context.view_layer.update()
    graph = bpy.context.evaluated_depsgraph_get()
    result = []
    for skin in skins:
        mesh = bpy.data.meshes.new_from_object(skin.evaluated_get(graph))
        mesh.transform(skin.matrix_world)
        thing = bpy.data.objects.new("corpo", mesh)
        for g in skin.vertex_groups:
            thing.vertex_groups.new(name=g.name)
        bpy.context.collection.objects.link(thing)
        result.append(thing)
    for o in new:
        bpy.data.objects.remove(o)
    return result


def materials(*things):
    """Pintura procedural: tom por peça, sujeira nos vãos, quinas gastas e riscos. Depois é gravada em textura."""
    for name in base.MATERIALS:
        bpy.data.materials.new(name)
        paint(name)
    for thing in things:
        index = [p.material_index for p in thing.data.polygons]
        thing.data.materials.clear()
        for name in base.MATERIALS:
            thing.data.materials.append(bpy.data.materials[name])
        thing.data.polygons.foreach_set("material_index", index)


def paint(name):
    m = bpy.data.materials[name]
    m.use_nodes = True
    tree = m.node_tree
    tree.nodes.clear()

    def node(kind, **inputs):
        n = tree.nodes.new("ShaderNode" + kind)
        for key, value in inputs.items():
            if key in ("operation", "blend_type", "data_type", "attribute_name", "noise_dimensions", "wave_type", "bands_direction", "samples", "feature"):
                setattr(n, key, value)
                continue
            socket = n.inputs[int(key[1:])] if key[0] == "i" and key[1:].isdigit() else n.inputs[key.replace("_", " ")]
            if isinstance(value, bpy.types.NodeSocket):
                tree.links.new(value, socket)
            else:
                socket.default_value = value
        return n

    def calc(operation, a, b=0.0, c=0.0):
        return node("Math", operation=operation, i0=a, i1=b, i2=c).outputs[0]

    def ramp(value, low, high):
        n = node("MapRange", Value=value, From_Min=low, From_Max=high)
        n.interpolation_type = "SMOOTHSTEP"
        return n.outputs[0]

    def mix(a, b, factor, blend="MIX"):
        n = tree.nodes.new("ShaderNodeMix")
        n.data_type, n.blend_type = "RGBA", blend
        for socket, value in ((n.inputs[0], factor), (n.inputs[6], a), (n.inputs[7], b)):
            if isinstance(value, bpy.types.NodeSocket):
                tree.links.new(value, socket)
            else:
                socket.default_value = (*value, 1) if isinstance(value, tuple) else value
        return n.outputs[2]

    where = node("TexCoord").outputs["Object"]

    def noise(scale, detail=6.0, rough=0.6, stretch=None):
        at = where if stretch is None else node("Mapping", Vector=where, Scale=stretch).outputs[0]
        return node("TexNoise", Vector=at, Scale=scale, Detail=detail, Roughness=rough).outputs[0]

    base_color, metal, rough, worn, amount = {
        "paint": ((0.142, 0.158, 0.108), 0.0, 0.55, (0.42, 0.44, 0.36), 1.0),
        "metal": ((0.062, 0.063, 0.067), 0.75, 0.40, (0.30, 0.30, 0.31), 0.8),
        "suit": ((0.016, 0.0165, 0.018), 0.0, 0.62, (0.06, 0.06, 0.065), 0.4),
        "gun": ((0.075, 0.078, 0.084), 0.45, 0.42, (0.30, 0.30, 0.31), 0.9),
        "glow": ((0.6, 0.02, 0.01), 0.0, 0.5, (0.6, 0.02, 0.01), 0.0)}[name]
    tone = node("Attribute", attribute_name="tom").outputs["Fac"]
    geometry = node("NewGeometry")
    # Quina: diferença entre a normal real e a arredondada.
    soft = node("Bevel", samples=6, Radius=0.0065).outputs[0]
    edge = calc("SUBTRACT", 1.0, node("VectorMath", operation="DOT_PRODUCT", i0=soft, i1=geometry.outputs["Normal"]).outputs["Value"])
    open_, tight = node("AmbientOcclusion", samples=12, Distance=0.07).outputs["AO"], node("AmbientOcclusion", samples=12, Distance=0.014).outputs["AO"]
    blotch, fine, streak = noise(7.0), noise(60.0, 8.0, 0.7), noise(16.0, 5.0, 0.6, (1.0, 1.0, 0.12))
    scratch = noise(38.0, 3.0, 0.5, (0.15, 1.0, 1.6))

    color = mix(base_color, tuple(c * 0.72 for c in base_color), ramp(tone, 0.0, 1.0))
    color = mix(color, tuple(c * 1.35 for c in base_color), calc("MULTIPLY", ramp(blotch, 0.42, 0.68), 0.6))
    color = mix(color, tuple(c * 0.55 for c in base_color), calc("MULTIPLY", ramp(streak, 0.5, 0.68), 0.6))
    color = mix(color, tuple(c * 0.75 for c in base_color), calc("MULTIPLY", ramp(fine, 0.48, 0.66), 0.5))
    dirt = calc("MULTIPLY", calc("SUBTRACT", 1.0, ramp(tight, 0.35, 0.95)), 0.85)
    grime = calc("MULTIPLY", calc("SUBTRACT", 1.0, ramp(open_, 0.3, 0.95)), 0.72)
    color = mix(color, (0.018, 0.017, 0.014), calc("MAXIMUM", dirt, grime))
    # Poeira clara subindo dos pés.
    height = node("SeparateXYZ", Vector=where).outputs[2]
    dust = calc("MULTIPLY", calc("SUBTRACT", 1.0, ramp(height, 0.0, 0.42)), calc("MULTIPLY", ramp(blotch, 0.3, 0.7), 0.4)) if name in ("paint", "metal", "suit") else 0.0
    if name in ("paint", "metal", "suit"):
        color = mix(color, (0.17, 0.12, 0.075), dust)
    wear = calc("MULTIPLY", ramp(calc("ADD", edge, calc("MULTIPLY", calc("SUBTRACT", fine, 0.5), 0.16)), 0.004, 0.045), amount)
    wear = calc("MULTIPLY", wear, ramp(tight, 0.5, 0.95))
    nicks = calc("MULTIPLY", ramp(calc("MULTIPLY", scratch, calc("ADD", blotch, 0.45)), 0.68, 0.76), 0.4 * amount)
    wear = calc("MAXIMUM", wear, nicks)
    color = mix(color, worn, calc("MULTIPLY", wear, 0.9))
    metallic = calc("ADD", metal, calc("MULTIPLY", wear, max(0.0, 0.55 - metal)))
    roughness = calc("ADD", calc("ADD", rough, calc("MULTIPLY", calc("SUBTRACT", blotch, 0.5), 0.35)), calc("SUBTRACT", calc("MULTIPLY", calc("MAXIMUM", dirt, dust), 0.35), calc("MULTIPLY", wear, 0.12)))
    bump_height = calc("ADD", calc("MULTIPLY", fine, 0.35), calc("MULTIPLY", nicks, -1.2))
    if name == "suit":
        # Traje canelado.
        ribs = node("TexWave", Vector=where, wave_type="BANDS", bands_direction="Z", Scale=42.0, Distortion=0.6).outputs[1]
        bump_height = calc("ADD", bump_height, calc("MULTIPLY", ribs, 2.6))
        color = mix(color, (0.005, 0.005, 0.006), calc("MULTIPLY", calc("SUBTRACT", 1.0, ribs), 0.6))
    bump = node("Bump", Strength=0.35, Distance=0.0012, Height=bump_height).outputs[0]
    shader = node("BsdfPrincipled", Base_Color=color, Metallic=metallic, Roughness=roughness, Normal=bump)
    if name == "glow":
        shader.inputs["Emission Color"].default_value, shader.inputs["Emission Strength"].default_value = (1, 0.035, 0.012, 1), 3.2
    out = node("OutputMaterial", Surface=shader.outputs[0])
    # Saídas usadas ao gravar as texturas.
    orm = node("CombineColor", i0=calc("ADD", calc("MULTIPLY", ramp(open_, 0.0, 0.95), 0.75), 0.25), i1=roughness, i2=metallic).outputs[0]
    light = (1.0, 0.004, 0.0) if name == "glow" else (0.0, 0.0, 0.0)
    m["saidas"] = [node("Emission", Color=v if isinstance(v, bpy.types.NodeSocket) else (*v, 1)).name for v in (color, orm, light)]
    m["principal"], m["saida"] = shader.name, out.name


def studio():
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    prefs = bpy.context.preferences.addons["cycles"].preferences
    prefs.compute_device_type = "OPTIX"
    prefs.get_devices()
    for d in prefs.devices:
        d.use = d.type == "OPTIX"
    scene.cycles.device, scene.cycles.samples, scene.cycles.use_denoising = "GPU", 64, True
    scene.view_settings.view_transform = "AgX"
    world = bpy.data.worlds.new("mundo")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.05, 0.057, 0.065, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 1.6
    scene.world = world
    for place, energy, size in (((-1.6, -2.4, 3.2), 95, 1.4), ((2.4, -1.2, 1.8), 30, 2), ((0.8, 2.6, 2.8), 85, 1.4), ((-2.4, 1.2, 1.6), 30, 1.5)):
        light = bpy.data.lights.new("luz", "AREA")
        light.energy, light.size = energy, size
        thing = bpy.data.objects.new("luz", light)
        thing.location = place
        thing.rotation_euler = (Vector((0, 0, 0.8)) - Vector(place)).to_track_quat("-Z", "Y").to_euler()
        scene.collection.objects.link(thing)
    ground = bpy.data.meshes.new("chao")
    ground.from_pydata([(-9, -9, -0.03), (9, -9, -0.03), (9, 9, -0.03), (-9, 9, -0.03)], [], [(0, 1, 2, 3)])
    scene.collection.objects.link(bpy.data.objects.new("chao", ground))
    stone = bpy.data.materials.new("chao")
    stone.diffuse_color = (0.1, 0.1, 0.1, 1)
    stone.use_nodes = True
    stone.node_tree.nodes["Principled BSDF"].inputs[0].default_value = (0.05, 0.054, 0.06, 1)
    ground.materials.append(stone)


def shoot(folder, name, yaw, center=(0, 0, 0.732), height=1.57, size=(840, 1570), pitch=1.5, scale=0.55):
    """yaw 0 de frente, 90 o lado esquerdo do robô, 180 as costas. Enquadra como os recortes da prancha."""
    import math
    scene = bpy.context.scene
    camera = bpy.data.objects.new("camera", bpy.data.cameras.new("camera"))
    scene.collection.objects.link(camera)
    distance = 7
    camera.data.lens_unit = "FOV"
    camera.data.sensor_fit = "VERTICAL"
    camera.data.angle = 2 * math.atan(height / 2 / distance)
    a, p = math.radians(yaw), math.radians(pitch)
    way = Vector((math.sin(a) * math.cos(p), -math.cos(a) * math.cos(p), math.sin(p)))
    camera.location = Vector(center) + way * distance
    camera.rotation_euler = (-way).to_track_quat("-Z", "Y").to_euler()
    scene.camera = camera
    scene.render.resolution_x, scene.render.resolution_y = int(size[0] * scale), int(size[1] * scale)
    scene.render.filepath = os.path.join(folder, name + ".png")
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(camera)


def smooth(thing):
    for polygon in thing.data.polygons:
        polygon.use_smooth = True
    thing.data.set_sharp_from_angle(angle=0.3)
    weighted = thing.modifiers.new("normais", "WEIGHTED_NORMAL")
    weighted.keep_sharp, weighted.weight = True, 100


SCALE = 1.48  # a prancha tem 1,487 de altura; no jogo o Rifleman tem 2,2 m
OUT = os.path.join(ROOT, "assets", "models", "rifleman.glb")


def triangles(*things):
    return {o.name: sum(len(p.vertices) - 2 for p in o.data.polygons) for o in things}


def assemble():
    """Armadura, fuzil e corpo em uma malha só, com um grupo por osso."""
    modelo.build()
    armor = base.join("rifleman")
    modelo.rifle()
    gun = base.join("rifle")
    # No descanso a arma fica com a coronha no punho direito.
    gun.data.transform(Matrix.Translation(anima.J["rifle"]))
    skins = body()
    names = {"spine.001": "spine1", "spine.002": "spine2", "spine.003": "chest"}
    for skin in skins:
        for group in list(skin.vertex_groups):
            bone = group.name.replace("DEF-", "")
            bone = names.get(bone, bone)
            if bone.startswith(("f_", "thumb")):
                bone = "hand" + bone[-2:]
            group.name = bone if bone == group.name or bone not in skin.vertex_groups else bone + "~"
        for polygon in skin.data.polygons:
            polygon.material_index = base.MATERIALS.index("suit")
    # Cabeça, mãos e pés do manequim ficam dentro das peças e só atrapalhariam ao dobrar.
    for skin in skins:
        hidden = {g.index for g in skin.vertex_groups if g.name.split(".")[0].split("~")[0] in ("head", "hand", "foot", "toe")}
        bm = bmesh.new()
        bm.from_mesh(skin.data)
        layer = bm.verts.layers.deform.active
        gone = [v for v in bm.verts if sum(w for g, w in v[layer].items() if g in hidden) > 0.35]
        bmesh.ops.delete(bm, geom=gone, context="VERTS")
        bm.to_mesh(skin.data)
        bm.free()
    materials(armor, gun, *skins)
    print("TRIANGULOS", triangles(armor, gun, *skins))
    for thing in (armor, gun, *skins):
        smooth(thing)
    # Grupos repetidos (os dedos) voltam para o osso certo.
    for skin in skins:
        for group in [g for g in skin.vertex_groups if "~" in g.name]:
            real = skin.vertex_groups[group.name.split("~")[0]]
            for v in skin.data.vertices:
                weight = sum(g.weight for g in v.groups if g.group == group.index)
                if weight:
                    real.add([v.index], weight, "ADD")
            skin.vertex_groups.remove(group)
    bpy.ops.object.select_all(action="DESELECT")
    for thing in (armor, gun, *skins):
        thing.select_set(True)
        bpy.context.view_layer.objects.active = thing
        for modifier in list(thing.modifiers):
            bpy.ops.object.modifier_apply(modifier=modifier.name)
    bpy.context.view_layer.objects.active = armor
    bpy.ops.object.join()
    return armor


def bake(thing, folder, size):
    """Abre a malha e grava cor, oclusão/aspereza/metal, luz e relevo."""
    scene = bpy.context.scene
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=1.05, island_margin=0.0006, area_weight=0.2, scale_to_bounds=False)
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(rotate=True, margin=0.0008, shape_method="AABB")
    bpy.ops.object.mode_set(mode="OBJECT")
    scene.render.bake.margin = 6
    images = {}
    for number, (name, side) in enumerate((("cor", size), ("orm", size // 2), ("luz", size // 4), ("relevo", size))):
        image = bpy.data.images.new("rifleman_" + name, side, side, alpha=False, float_buffer=False)
        image.colorspace_settings.name = "sRGB" if name in ("cor", "luz") else "Non-Color"
        for material in thing.data.materials:
            tree = material.node_tree
            target = tree.nodes.get("alvo") or tree.nodes.new("ShaderNodeTexImage")
            target.name, target.image = "alvo", image
            tree.nodes.active = target
            out = tree.nodes[material["saida"]].inputs[0]
            tree.links.new(tree.nodes[material["principal"] if name == "relevo" else material["saidas"][number]].outputs[0], out)
        scene.cycles.samples = {"cor": 24, "orm": 16, "luz": 2, "relevo": 8}[name]
        scene.cycles.use_denoising = False
        bpy.ops.object.bake(type="NORMAL" if name == "relevo" else "EMIT")
        image.filepath_raw = os.path.join(folder, f"rifleman_{name}.png")
        image.file_format = "PNG"
        image.save()
        images[name] = image
    # Um material só, com as texturas.
    final = bpy.data.materials.new("rifleman")
    final.use_nodes = True
    tree = final.node_tree
    shader = tree.nodes["Principled BSDF"]

    def texture(image):
        n = tree.nodes.new("ShaderNodeTexImage")
        n.image = images[image]
        return n.outputs[0]
    tree.links.new(texture("cor"), shader.inputs["Base Color"])
    split = tree.nodes.new("ShaderNodeSeparateColor")
    tree.links.new(texture("orm"), split.inputs[0])
    tree.links.new(split.outputs[1], shader.inputs["Roughness"])
    tree.links.new(split.outputs[2], shader.inputs["Metallic"])
    tree.links.new(texture("luz"), shader.inputs["Emission Color"])
    shader.inputs["Emission Strength"].default_value = 2.2
    relief = tree.nodes.new("ShaderNodeNormalMap")
    tree.links.new(texture("relevo"), relief.inputs["Color"])
    tree.links.new(relief.outputs[0], shader.inputs["Normal"])
    thing.data.materials.clear()
    thing.data.materials.append(final)
    for polygon in thing.data.polygons:
        polygon.material_index = 0


def pose_views(rig, folder, wanted):
    """Quadros das animações para conferência."""
    for item in wanted:
        name, frame, yaw = item.split(":")
        rig.animation_data.action = bpy.data.actions[name]
        rig.animation_data.action_slot = bpy.data.actions[name].slots[0]
        bpy.context.scene.frame_set(int(frame))
        shoot(folder, f"{name}_{frame}_{yaw}", float(yaw), (0, -0.1, 1.05), 2.7, (900, 900), 6, 0.6)


folder = ARGS.get("ver") or os.path.join(HERE, "saida")
os.makedirs(folder, exist_ok=True)
thing = assemble()
studio()
if ARGS.get("texturas", "sim") == "sim":
    bake(thing, folder, int(ARGS.get("tamanho", 4096)))
bpy.context.scene.cycles.samples, bpy.context.scene.cycles.use_denoising = 24, True
views = {"frente": (0, (0.04, 0, 0.7295)), "lado": (-90, (0, -0.17, 0.7295)), "costas": (-148, (0.0, 0, 0.7295))}
for name in filter(None, ARGS.get("vistas", "").split(",")):
    if name in views:
        shoot(folder, name, views[name][0], views[name][1])
    elif name == "cabeca":
        shoot(folder, name, -35, (0, 0, 1.3), 0.6, (1000, 1000), 8, 0.7)

thing.data.transform(Matrix.Scale(SCALE, 4))
things = [thing]
for name, ratio in (("media", 0.24), ("leve", 0.065)):
    # Versões para ver de longe: mesma textura, menos triângulos.
    copy = thing.copy()
    copy.data = thing.data.copy()
    copy.name = "rifleman_" + name
    bpy.context.collection.objects.link(copy)
    bpy.context.view_layer.objects.active = copy
    less = copy.modifiers.new("menos", "DECIMATE")
    less.ratio = ratio
    bpy.ops.object.modifier_apply(modifier=less.name)
    things.append(copy)
print("TRIANGULOS", triangles(*things))
rig = anima.armature(SCALE)
for item in things:
    item.parent = rig
    item.modifiers.new("esqueleto", "ARMATURE").object = rig
    item.hide_render = item is not thing
anima.animate(rig, os.path.join(ROOT, "assets", "models", "soldado.glb"), SCALE)
if "poses" in ARGS:
    pose_views(rig, folder, ARGS["poses"].split(","))
rig.animation_data.action = None
if ARGS.get("exportar", "nao") == "sim":
    for bone in rig.pose.bones:
        bone.matrix_basis = Matrix()
    bpy.ops.object.select_all(action="DESELECT")
    for item in (*things, rig):
        item.select_set(True)
    bpy.ops.export_scene.gltf(filepath=OUT, export_format="GLB", use_selection=True, export_animations=True, export_animation_mode="NLA_TRACKS",
                              export_image_format="JPEG", export_jpeg_quality=88, export_tangents=False, export_yup=True, export_def_bones=False)
    print("GRAVADO", OUT, os.path.getsize(OUT))
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(folder, "rifleman.blend"))
