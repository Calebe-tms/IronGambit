"""Constrói o Boomstrider dos Nhar'ek do zero e grava assets/personagens/boomstrider/boomstrider.glb.

blender --background --python tools/blender/boomstrider.py -- [--ver=PASTA] [--vistas=frente,lado,...] [--poses=Run:4:60,...] [--exportar=sim]

A escultura fina vira textura (cor, relevo e oclusão) em uma malha leve. Nada vem de fora do projeto.
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)
bpy.ops.wm.read_factory_settings(use_empty=True)

import boomstrider_corpo as corpo  # noqa: E402
import boomstrider_anima as anima  # noqa: E402

ARGS = dict(a[2:].split("=", 1) for a in sys.argv[sys.argv.index("--") + 1:] if "=" in a) if "--" in sys.argv else {}
FACES, TEXTURE = 15000, 2048
OUT = os.path.join(ROOT, "assets", "personagens", "boomstrider", "boomstrider.glb")


def paint(thing):
    """Marfim escamado, carne rosada, chifre preto e osso, com sujeira nos vãos."""
    m = bpy.data.materials.new("escultura")
    m.use_nodes = True
    tree = m.node_tree
    tree.nodes.clear()

    def node(kind, props=None, **inputs):
        n = tree.nodes.new("ShaderNode" + kind)
        for key, value in (props or {}).items():
            setattr(n, key, value)
        for key, value in inputs.items():
            socket = n.inputs[int(key[1:])] if key[0] == "i" and key[1:].isdigit() else n.inputs[key.replace("_", " ")]
            if isinstance(value, bpy.types.NodeSocket):
                tree.links.new(value, socket)
            else:
                socket.default_value = value
        return n

    def calc(operation, a, b=0.0, c=0.0):
        return node("Math", {"operation": operation}, i0=a, i1=b, i2=c).outputs[0]

    def ramp(value, low, high, to=1.0):
        n = node("MapRange", {"interpolation_type": "SMOOTHSTEP"}, Value=value, From_Min=low, From_Max=high, To_Max=to)
        return n.outputs[0]

    def mix(a, b, factor):
        n = tree.nodes.new("ShaderNodeMix")
        n.data_type = "RGBA"
        for socket, value in ((n.inputs[0], factor), (n.inputs[6], a), (n.inputs[7], b)):
            if isinstance(value, bpy.types.NodeSocket):
                tree.links.new(value, socket)
            else:
                socket.default_value = (*value, 1) if isinstance(value, tuple) else value
        return n.outputs[2]

    where = node("TexCoord").outputs["Object"]
    zone = {z: node("Attribute", {"attribute_name": "z_" + z}).outputs["Fac"] for z in corpo.ZONES}

    def noise(scale, detail=5.0, stretch=None):
        at = where if stretch is None else node("Mapping", Vector=where, Scale=stretch).outputs[0]
        return node("TexNoise", Vector=at, Scale=scale, Detail=detail, Roughness=0.6).outputs[0]

    blotch, fine, streak = noise(5.0), noise(70.0), noise(22.0, 4.0, (1.0, 1.0, 0.12))
    # Escamas: células um pouco altas, com vinco escuro em volta e a ponta de baixo levantada.
    warped = node("VectorMath", {"operation": "ADD"}, i0=node("Mapping", Vector=where, Scale=(1.0, 1.0, 0.72)).outputs[0],
                  i1=node("VectorMath", {"operation": "SCALE"}, i0=node("TexNoise", Vector=where, Scale=9.0).outputs[1], Scale=0.02).outputs[0]).outputs[0]
    cells = node("TexVoronoi", Vector=warped, Scale=62.0, Randomness=0.55)
    crease = ramp(node("TexVoronoi", {"feature": "DISTANCE_TO_EDGE"}, Vector=warped, Scale=62.0, Randomness=0.55).outputs[0], 0.0, 0.10)
    scale_tone = node("SeparateColor", Color=cells.outputs[1]).outputs[0]
    low_part = node("SeparateXYZ", Vector=node("VectorMath", {"operation": "SUBTRACT"}, i0=warped, i1=cells.outputs[2]).outputs[0]).outputs[2]
    scaled = calc("MULTIPLY", zone["pele"], ramp(noise(3.6), 0.36, 0.60))
    comb = ramp(node("TexVoronoi", {"feature": "DISTANCE_TO_EDGE"}, Vector=where, Scale=125.0, Randomness=0.1).outputs[0], 0.06, 0.20)

    open_ = node("AmbientOcclusion", {"samples": 16}, Distance=0.12).outputs["AO"]
    tight = node("AmbientOcclusion", {"samples": 16}, Distance=0.045).outputs["AO"]

    skin = mix((0.285, 0.215, 0.145), (0.43, 0.345, 0.245), ramp(blotch, 0.35, 0.68))
    skin = mix(skin, (0.20, 0.135, 0.085), calc("MULTIPLY", ramp(streak, 0.52, 0.72), 0.45))
    skin = mix(skin, mix((0.23, 0.165, 0.105), (0.54, 0.445, 0.325), scale_tone), calc("MULTIPLY", scaled, 0.38))
    skin = mix(skin, (0.135, 0.085, 0.052), calc("MULTIPLY", calc("MULTIPLY", calc("SUBTRACT", 1.0, crease), scaled), 0.5))
    flesh = mix((0.30, 0.095, 0.072), (0.46, 0.225, 0.165), ramp(blotch, 0.35, 0.65))
    flesh = mix(flesh, (0.20, 0.045, 0.04), calc("MULTIPLY", ramp(streak, 0.48, 0.66), 0.6))
    horn = mix((0.016, 0.012, 0.010), (0.075, 0.045, 0.025), ramp(streak, 0.45, 0.75))
    bone = mix((0.40, 0.32, 0.22), (0.57, 0.485, 0.36), ramp(fine, 0.4, 0.65))
    throat = mix((0.045, 0.008, 0.008), (0.17, 0.030, 0.026), ramp(streak, 0.4, 0.7))
    color = mix(skin, flesh, zone["carne"])
    color = mix(color, bone, calc("MULTIPLY", zone["osso"], 0.75))
    color = mix(color, horn, ramp(calc("ADD", zone["chifre"], calc("MULTIPLY", calc("SUBTRACT", streak, 0.5), 0.5)), 0.15, 0.75))
    color = mix(color, throat, zone["garganta"])
    color = mix(color, mix((0.035, 0.018, 0.010), (0.34, 0.20, 0.10), calc("SUBTRACT", 1.0, comb)), zone["favo"])
    dirt = calc("MULTIPLY", calc("SUBTRACT", 1.0, ramp(tight, 0.30, 0.95)), 0.75)
    color = mix(color, (0.085, 0.040, 0.026), calc("MULTIPLY", dirt, calc("SUBTRACT", 1.0, zone["olho"])))
    color = mix(color, (0.10, 0.065, 0.045), calc("MULTIPLY", calc("SUBTRACT", 1.0, ramp(open_, 0.25, 0.9)), 0.4))
    color = mix(color, (0.004, 0.004, 0.005), ramp(zone["olho"], 0.45, 0.55))

    rough = calc("ADD", 0.56, calc("MULTIPLY", calc("SUBTRACT", fine, 0.5), 0.35))
    rough = calc("SUBTRACT", rough, calc("MULTIPLY", calc("ADD", zone["carne"], zone["garganta"]), 0.20))
    rough = calc("SUBTRACT", rough, calc("MULTIPLY", zone["chifre"], 0.16))
    rough = calc("MULTIPLY", rough, calc("SUBTRACT", 1.0, calc("MULTIPLY", ramp(zone["olho"], 0.45, 0.55), 0.88)))

    height = calc("MULTIPLY", scaled, calc("ADD", calc("MULTIPLY", crease, 0.8), calc("MULTIPLY", low_part, -30.0)))
    height = calc("ADD", height, calc("MULTIPLY", fine, 0.5))
    height = calc("ADD", height, calc("MULTIPLY", streak, calc("ADD", calc("MULTIPLY", zone["carne"], 2.2), calc("MULTIPLY", zone["chifre"], 1.6))))
    height = calc("ADD", height, calc("MULTIPLY", calc("MULTIPLY", comb, zone["favo"]), -3.0))
    height = calc("MULTIPLY", height, calc("SUBTRACT", 1.0, ramp(zone["olho"], 0.3, 0.5)))
    bump = node("Bump", Strength=0.8, Distance=0.0028, Height=height).outputs[0]
    shader = node("BsdfPrincipled", Base_Color=color, Roughness=rough, Normal=bump)
    out = node("OutputMaterial", Surface=shader.outputs[0])
    # Vermelho: oclusão. Verde: aspereza. Azul: garganta dos jatos, que o jogo acende.
    orm = node("CombineColor", i0=calc("ADD", calc("MULTIPLY", ramp(open_, 0.0, 0.95), 0.75), 0.25), i1=rough, i2=zone["garganta"]).outputs[0]
    m["cor"], m["orm"] = (node("Emission", Color=v).name for v in (color, orm))
    m["principal"], m["saida"] = shader.name, out.name
    thing.data.materials.append(m)
    return m


def studio():
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    prefs = bpy.context.preferences.addons["cycles"].preferences
    prefs.compute_device_type = "OPTIX"
    prefs.get_devices()
    for d in prefs.devices:
        d.use = d.type == "OPTIX"
    scene.cycles.device, scene.cycles.samples, scene.cycles.use_denoising = "GPU", 32, True
    scene.view_settings.view_transform = "AgX"
    world = bpy.data.worlds.new("mundo")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.35, 0.47, 0.62, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.55
    scene.world = world
    sun = bpy.data.objects.new("sol", bpy.data.lights.new("sol", "SUN"))
    sun.data.energy, sun.data.angle = 3.4, 0.03
    sun.rotation_euler = Vector((-0.6, -0.75, -1.0)).to_track_quat("-Z", "Y").to_euler()
    scene.collection.objects.link(sun)
    ground = bpy.data.meshes.new("chao")
    ground.from_pydata([(-9, -9, 0), (9, -9, 0), (9, 9, 0), (-9, 9, 0)], [], [(0, 1, 2, 3)])
    sand = bpy.data.materials.new("chao")
    sand.use_nodes = True
    sand.node_tree.nodes["Principled BSDF"].inputs[0].default_value = (0.42, 0.36, 0.29, 1)
    ground.materials.append(sand)
    scene.collection.objects.link(bpy.data.objects.new("chao", ground))


def shoot(folder, name, yaw, center=(0, -0.02, 1.48), height=3.2, size=(760, 960), pitch=6):
    """yaw 0 de frente, 90 o lado direito, 180 as costas."""
    scene = bpy.context.scene
    camera = bpy.data.objects.new("camera", bpy.data.cameras.new("camera"))
    scene.collection.objects.link(camera)
    camera.data.sensor_fit, camera.data.lens_unit, camera.data.angle = "VERTICAL", "FOV", 2 * math.atan(height / 2 / 8)
    a, p = math.radians(yaw), math.radians(pitch)
    way = Vector((math.sin(a) * math.cos(p), math.cos(a) * math.cos(p), math.sin(p)))
    camera.location = Vector(center) + way * 8
    camera.rotation_euler = (-way).to_track_quat("-Z", "Y").to_euler()
    scene.camera = camera
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.render.filepath = os.path.join(folder, name + ".png")
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(camera)


def lighten(high):
    """A malha do jogo: poucas faces, com o desenho da escultura."""
    low = high.copy()
    low.data = high.data.copy()
    low.name = low.data.name = "boomstrider"
    low.data.materials.clear()
    bpy.context.collection.objects.link(low)
    bpy.context.view_layer.objects.active = low
    less = low.modifiers.new("menos", "DECIMATE")
    less.ratio = FACES / sum(len(p.vertices) - 2 for p in low.data.polygons)
    bpy.ops.object.modifier_apply(modifier=less.name)
    for layer in [a.name for a in low.data.attributes if a.name.startswith("z_")]:
        low.data.attributes.remove(low.data.attributes[layer])
    bpy.ops.object.select_all(action="DESELECT")
    low.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=0.002, area_weight=0.3)
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(rotate=True, margin=0.003, shape_method="CONCAVE")
    bpy.ops.object.mode_set(mode="OBJECT")
    return low


def bake(high, low, folder):
    scene = bpy.context.scene
    final = bpy.data.materials.new("boomstrider")
    final.use_nodes = True
    low.data.materials.append(final)
    tree, source = final.node_tree, high.data.materials[0]
    shader = tree.nodes["Principled BSDF"]
    bpy.ops.object.select_all(action="DESELECT")
    high.select_set(True)
    low.select_set(True)
    bpy.context.view_layer.objects.active = low
    settings = scene.render.bake
    settings.use_selected_to_active, settings.cage_extrusion, settings.max_ray_distance, settings.margin = True, 0.012, 0.03, 8
    textures = {}
    for name, side in (("cor", TEXTURE), ("orm", TEXTURE // 2), ("relevo", TEXTURE)):
        image = bpy.data.images.new("boomstrider_" + name, side, side, alpha=False)
        image.colorspace_settings.name = "sRGB" if name == "cor" else "Non-Color"
        target = tree.nodes.new("ShaderNodeTexImage")
        target.image = image
        tree.nodes.active = target
        nodes = source.node_tree.nodes
        source.node_tree.links.new(nodes[source["principal"] if name == "relevo" else source[name]].outputs[0], nodes[source["saida"]].inputs[0])
        scene.cycles.samples, scene.cycles.use_denoising = 4 if DRAFT else 16, False
        bpy.ops.object.bake(type="NORMAL" if name == "relevo" else "EMIT")
        image.filepath_raw, image.file_format = os.path.join(folder, f"boomstrider_{name}.png"), "PNG"
        image.save()
        textures[name] = target
    tree.links.new(textures["cor"].outputs[0], shader.inputs["Base Color"])
    split = tree.nodes.new("ShaderNodeSeparateColor")
    tree.links.new(textures["orm"].outputs[0], split.inputs[0])
    tree.links.new(split.outputs[1], shader.inputs["Roughness"])
    tree.links.new(split.outputs[2], shader.inputs["Metallic"])
    relief = tree.nodes.new("ShaderNodeNormalMap")
    tree.links.new(textures["relevo"].outputs[0], relief.inputs["Color"])
    tree.links.new(relief.outputs[0], shader.inputs["Normal"])
    # Nas vistas daqui, a máscara da garganta não pode parecer metal.
    return split, shader


folder = ARGS.get("ver") or os.path.join(HERE, "saida")
os.makedirs(folder, exist_ok=True)
studio()
corpo.describe()
DRAFT = "rascunho" in ARGS  # grão maior e menos amostras, só para conferir a forma
if DRAFT:
    corpo.STEP = 0.008
    bpy.context.scene.cycles.samples = 8
    bpy.context.scene.render.resolution_percentage = 70
high = corpo.sculpt("escultura")
corpo.zone_colors(high)
paint(high)
print("ESCULTURA", len(high.data.polygons))
VIEWS = {"frente": (0,), "tres": (35,), "lado": (90,), "costas": (150,), "cima": (25, (0, 0, 1.6), 3.2, (760, 960), 48),
         "cabeca": (50, (0, 0.12, 2.6), 1.1, (900, 800), 8), "peito": (20, (0, 0.05, 1.95), 1.2, (900, 900), 5), "pe": (70, (0.2, 0.1, 0.4), 1.2, (900, 900), 8)}
if ARGS.get("etapa") == "escultura":
    for name in ARGS.get("vistas", "tres").split(","):
        shoot(folder, name, *VIEWS[name])
    sys.exit()

if DRAFT:
    TEXTURE = 1024
low = lighten(high)
print("LEVE", sum(len(p.vertices) - 2 for p in low.data.polygons))
split, shader = bake(high, low, folder)
high.hide_render = True
bpy.context.scene.cycles.samples, bpy.context.scene.cycles.use_denoising = 8 if DRAFT else 32, True
metal = shader.inputs["Metallic"].links[0]
low.data.materials[0].node_tree.links.remove(metal)
for name in filter(None, ARGS.get("vistas", "").split(",")):
    shoot(folder, name, *VIEWS[name])

rig = anima.armature()
corpo.bone_weights(low, anima.SIDED)
low.parent = rig
low.modifiers.new("esqueleto", "ARMATURE").object = rig
anima.animate(rig)
for item in filter(None, ARGS.get("poses", "").split(",")):
    name, frame, yaw = item.split(":")
    for track in rig.animation_data.nla_tracks:
        track.mute = track.name != name
    bpy.context.scene.frame_set(int(frame))
    shoot(folder, f"{name}_{int(frame):02d}_{yaw}", float(yaw), (0, 0.1, 1.3), 3.4, (640, 640), 8)
for track in rig.animation_data.nla_tracks:
    track.mute = True
if ARGS.get("exportar") == "sim":
    low.data.materials[0].node_tree.links.new(split.outputs[2], shader.inputs["Metallic"])
    for bone in rig.pose.bones:
        bone.matrix_basis = Matrix()
    bpy.ops.object.select_all(action="DESELECT")
    low.select_set(True)
    rig.select_set(True)
    bpy.ops.export_scene.gltf(filepath=OUT, export_format="GLB", use_selection=True, export_animations=True, export_animation_mode="NLA_TRACKS",
                              export_image_format="JPEG", export_jpeg_quality=90, export_yup=True)
    print("GRAVADO", OUT, os.path.getsize(OUT))
