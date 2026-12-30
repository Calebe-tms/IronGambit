"""Constrói o Rifleman dos Vorrak do zero e grava assets/personagens/rifleman/rifleman.glb.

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
import rifleman_corpo as corpo  # noqa: E402

ARGS = dict(a[2:].split("=", 1) for a in sys.argv[sys.argv.index("--") + 1:] if "=" in a) if "--" in sys.argv else {}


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
        "light": ((0.150, 0.174, 0.112), 0.05, 0.43, (0.34, 0.36, 0.28), 0.7),
        "paint": ((0.080, 0.097, 0.060), 0.05, 0.46, (0.27, 0.29, 0.22), 0.7),
        "dark": ((0.058, 0.063, 0.051), 0.15, 0.45, (0.26, 0.27, 0.23), 0.9),
        "accent": ((0.420, 0.050, 0.018), 0.10, 0.32, (0.55, 0.40, 0.30), 0.9),
        "metal": ((0.050, 0.052, 0.057), 0.80, 0.42, (0.28, 0.28, 0.29), 0.7),
        "chrome": ((0.250, 0.253, 0.265), 1.0, 0.30, (0.50, 0.50, 0.51), 0.5),
        "suit": ((0.030, 0.031, 0.034), 0.2, 0.48, (0.14, 0.14, 0.145), 0.25),
        "gun": ((0.060, 0.063, 0.070), 0.70, 0.32, (0.34, 0.34, 0.35), 0.9),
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
    color = mix(color, tuple(c * 1.35 for c in base_color), calc("MULTIPLY", ramp(blotch, 0.42, 0.68), 0.28))
    color = mix(color, tuple(c * 0.55 for c in base_color), calc("MULTIPLY", ramp(streak, 0.5, 0.68), 0.35))
    color = mix(color, tuple(c * 0.75 for c in base_color), calc("MULTIPLY", ramp(fine, 0.48, 0.66), 0.25))
    dirt = calc("MULTIPLY", calc("SUBTRACT", 1.0, ramp(tight, 0.35, 0.95)), 0.85)
    grime = calc("MULTIPLY", calc("SUBTRACT", 1.0, ramp(open_, 0.3, 0.95)), 0.5 if name == "suit" else 0.72)
    color = mix(color, (0.018, 0.017, 0.014), calc("MAXIMUM", dirt, grime))
    # Poeira clara subindo dos pés.
    height = node("SeparateXYZ", Vector=where).outputs[2]
    dust = calc("MULTIPLY", calc("SUBTRACT", 1.0, ramp(height, 0.0, 0.42)), calc("MULTIPLY", ramp(blotch, 0.3, 0.7), 0.4)) if name not in ("gun", "glow") else 0.0
    if name not in ("gun", "glow"):
        color = mix(color, (0.17, 0.12, 0.075), dust)
    wear = calc("MULTIPLY", ramp(calc("ADD", edge, calc("MULTIPLY", calc("SUBTRACT", fine, 0.5), 0.16)), 0.004, 0.045), amount)
    wear = calc("MULTIPLY", wear, ramp(tight, 0.5, 0.95))
    nicks = calc("MULTIPLY", ramp(calc("MULTIPLY", scratch, calc("ADD", blotch, 0.45)), 0.68, 0.76), 0.18 * amount)
    wear = calc("MAXIMUM", wear, nicks)
    color = mix(color, worn, calc("MULTIPLY", wear, 0.9))
    metallic = calc("ADD", metal, calc("MULTIPLY", wear, max(0.0, 0.55 - metal)))
    roughness = calc("ADD", calc("ADD", rough, calc("MULTIPLY", calc("SUBTRACT", blotch, 0.5), 0.2)), calc("SUBTRACT", calc("MULTIPLY", calc("MAXIMUM", dirt, dust), 0.35), calc("MULTIPLY", wear, 0.12)))
    bump_height = calc("ADD", calc("MULTIPLY", fine, 0.35), calc("MULTIPLY", nicks, -1.2))
    if name == "suit":
        # Traje técnico: malha fina, costura escura entre os músculos e sanfona onde dobra.
        fold = node("Attribute", attribute_name="sanfona").outputs["Fac"]
        seam = node("Attribute", attribute_name="vinco").outputs["Fac"]
        ribs = node("TexWave", Vector=where, wave_type="BANDS", bands_direction="Z", Scale=34.0, Distortion=0.3).outputs[1]
        weave = node("TexVoronoi", Vector=where, Scale=260.0).outputs[0]
        valley = calc("MULTIPLY", calc("SUBTRACT", 1.0, ribs), fold)
        bump_height = calc("ADD", calc("MULTIPLY", weave, 0.6), calc("ADD", calc("MULTIPLY", valley, -2.6), calc("MULTIPLY", seam, -2.0)))
        color = mix(color, (0.105, 0.107, 0.112), calc("MULTIPLY", calc("SUBTRACT", 1.0, calc("MAXIMUM", ramp(seam, 0.0, 0.35), fold)), 0.45))
        color = mix(color, (0.010, 0.010, 0.011), calc("MULTIPLY", calc("MAXIMUM", valley, ramp(seam, 0.3, 1.0)), 0.85))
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
    thing.data.set_sharp_from_angle(angle=0.75)
    weighted = thing.modifiers.new("normais", "WEIGHTED_NORMAL")
    weighted.keep_sharp, weighted.weight = True, 100


SCALE = 1.48  # a prancha tem 1,487 de altura; no jogo o Rifleman tem 2,2 m
OUT = os.path.join(ROOT, "assets", "personagens", "rifleman", "rifleman.glb")


def triangles(*things):
    return {o.name: sum(len(p.vertices) - 2 for p in o.data.polygons) for o in things}


def assemble():
    """Armadura, fuzil e corpo em uma malha só, com um grupo por osso."""
    modelo.build()
    skins = corpo.make()
    armor = base.join("rifleman")
    modelo.rifle()
    gun = base.join("rifle")
    # No descanso a arma fica com a coronha no punho direito.
    gun.data.transform(Matrix.Translation(anima.J["rifle"]))
    materials(armor, gun, *skins)
    print("TRIANGULOS", triangles(armor, gun, *skins))
    for thing in (armor, gun):
        smooth(thing)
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
    bpy.ops.uv.pack_islands(rotate=True, margin=0.0014, shape_method="AABB")
    bpy.ops.object.mode_set(mode="OBJECT")
    scene.render.bake.margin = 6
    images = {}
    for number, (name, side) in enumerate((("cor", size), ("orm", size // 2), ("luz", size // 2), ("relevo", size))):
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
        name, frame, yaw, *near = item.split(":")
        rig.animation_data.action = bpy.data.actions[name]
        rig.animation_data.action_slot = bpy.data.actions[name].slots[0]
        bpy.context.scene.frame_set(int(frame))
        if near:
            # De perto, em volta de um osso: Aim:0:-70:hand.R
            shoot(folder, f"{name}_{frame}_{yaw}_{near[0]}", float(yaw), rig.pose.bones[near[0]].head, 0.62, (900, 900), 4, 0.75)
        else:
            shoot(folder, f"{name}_{frame}_{yaw}", float(yaw), (0, -0.1, 1.05), 2.7, (900, 900), float(ARGS.get("inclina", 6)), float(ARGS.get("escala", 0.75)))


folder = ARGS.get("ver") or os.path.join(HERE, "saida")
os.makedirs(folder, exist_ok=True)
thing = assemble()
studio()
if ARGS.get("texturas", "sim") == "sim":
    bake(thing, folder, int(ARGS.get("tamanho", 4096)))
bpy.context.scene.cycles.samples, bpy.context.scene.cycles.use_denoising = 24, True
views = {"frente": (0, (0.04, 0, 0.7295)), "lado": (-90, (0, -0.17, 0.7295)), "costas": (148, (0.0, 0, 0.7295))}
for name in filter(None, ARGS.get("vistas", "").split(",")):
    if name in views:
        shoot(folder, name, views[name][0], views[name][1])
    elif name == "cabeca":
        shoot(folder, name, -35, (0, 0, 1.3), 0.6, (1000, 1000), 8, 0.7)

if "poses" not in ARGS and ARGS.get("exportar", "nao") != "sim":
    sys.exit()  # só as vistas: não precisa do esqueleto

thing.data.transform(Matrix.Scale(SCALE, 4))
things = [thing]
for name, budget in (("media", 18000), ("leve", 4900)):
    # Versões para ver de longe: mesma textura, menos triângulos.
    copy = thing.copy()
    copy.data = thing.data.copy()
    copy.name = "rifleman_" + name
    bpy.context.collection.objects.link(copy)
    bpy.context.view_layer.objects.active = copy
    less = copy.modifiers.new("menos", "DECIMATE")
    less.ratio = min(1, budget / sum(len(p.vertices) - 2 for p in copy.data.polygons))
    bpy.ops.object.modifier_apply(modifier=less.name)
    things.append(copy)
print("TRIANGULOS", triangles(*things))
rig = anima.armature(SCALE)
for item in things:
    item.parent = rig
    item.modifiers.new("esqueleto", "ARMATURE").object = rig
    item.hide_render = item is not thing
anima.animate(rig, os.path.join(ROOT, "assets", "personagens", "soldado", "soldado.glb"), SCALE)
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
