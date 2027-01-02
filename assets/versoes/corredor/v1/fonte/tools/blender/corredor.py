"""Gera assets/personagens/corredor/corredor.glb, todo por código.

blender --background --python tools/blender/corredor.py -- [--ver=PASTA] [--poses=1]

A forma está em corredor_corpo.py e o movimento em corredor_anima.py. --ver grava as vistas de conferência
(com --poses=1, também quadros das animações); sem ele, só o modelo.
"""
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Vector, noise
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)
ARGS = dict(a[2:].split("=", 1) for a in sys.argv[sys.argv.index("--") + 1:] if "=" in a) if "--" in sys.argv else {}
SKIN_FACES = 12000

import corredor_anima as anima  # noqa: E402
import corredor_corpo as corpo  # noqa: E402

# cor (linear), metal, rugosidade, brilho
LOOKS = {
    "metal": ((0.100, 0.112, 0.126), 0.80, 0.42, 0),
    "placa": ((0.130, 0.144, 0.162), 0.75, 0.52, 0),
    "junta": ((0.045, 0.050, 0.058), 0.75, 0.48, 0),
    "osso": ((0.34, 0.35, 0.36), 0.70, 0.40, 0),
    "boca": ((0.012, 0.010, 0.012), 0.20, 0.70, 0),
    "acido": ((0.10, 0.80, 0.004), 0.0, 0.60, 1.6),
}


def reduced_skin():
    mesh = corpo.sculpt()
    thing = bpy.data.objects.new("pele", mesh)
    bpy.context.scene.collection.objects.link(thing)
    bpy.context.view_layer.objects.active = thing
    thing.select_set(True)
    soften = thing.modifiers.new("s", "SMOOTH")
    soften.factor, soften.iterations = 0.6, 4
    bpy.ops.object.modifier_apply(modifier=soften.name)
    mesh.calc_loop_triangles()
    decimate = thing.modifiers.new("d", "DECIMATE")
    decimate.ratio = SKIN_FACES / len(mesh.loop_triangles)
    bpy.ops.object.modifier_apply(modifier=decimate.name)
    points = np.array([v.co for v in mesh.vertices])
    faces = [list(p.vertices) for p in mesh.polygons]
    bpy.data.objects.remove(thing)
    return points, faces


def build():
    """Uma malha só: a pele que se dobra e as peças, cada uma presa a um osso."""
    points, faces = reduced_skin()
    verts = [Vector(p) for p in points]
    materials = [0] * len(faces)
    smooths = [True] * len(faces)
    weights = list(corpo.skin_weights(points))
    for bone, material, own, polygons, smooth in corpo.hard_parts():
        start = len(verts)
        verts += own
        faces += [[start + i for i in f] for f in polygons]
        materials += [corpo.MATERIALS.index(material)] * len(polygons)
        smooths += [smooth] * len(polygons)
        weights += [[(bone, 1.0)]] * len(own)
    mesh = bpy.data.meshes.new("corredor")
    mesh.from_pydata(verts, [], faces)
    for name in corpo.MATERIALS:
        color, metal, rough, glow = LOOKS[name]
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        node = m.node_tree.nodes["Principled BSDF"]
        node.inputs["Base Color"].default_value = (*color, 1)
        node.inputs["Metallic"].default_value = metal
        node.inputs["Roughness"].default_value = rough
        if glow:
            node.inputs["Emission Color"].default_value = (*color, 1)
            node.inputs["Emission Strength"].default_value = glow
        mesh.materials.append(m)
    mesh.polygons.foreach_set("material_index", materials)
    mesh.polygons.foreach_set("use_smooth", smooths)
    # Faces para fora, peça por peça.
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    mesh.set_sharp_from_angle(angle=math.radians(42))
    body = bpy.data.objects.new("corredor", mesh)
    bpy.context.scene.collection.objects.link(body)
    groups = {}
    for i, w in enumerate(weights):
        for bone, value in w:
            group = groups.get(bone) or groups.setdefault(bone, body.vertex_groups.new(name=bone))
            group.add([i], value, "REPLACE")
    shade(mesh)
    return body


def shade(mesh):
    """Sujeira nos vãos e uma ondulação leve de tom, gravadas na cor dos pontos."""
    mesh.update()
    tree = BVHTree.FromPolygons([v.co for v in mesh.vertices], [list(p.vertices) for p in mesh.polygons])
    rays = []
    for i in range(24):
        r, a = math.sqrt((i + 0.5) / 24), i * 2.39996
        rays.append(Vector((r * math.cos(a), r * math.sin(a), math.sqrt(1 - r * r))))
    normals = [Vector(n.vector) for n in mesh.vertex_normals]
    colors = []
    for v, n in zip(mesh.vertices, normals):
        turn = Vector((0, 0, 1)).rotation_difference(n)
        hits = sum(tree.ray_cast(v.co + n * 0.003, turn @ ray, 0.11)[0] is not None for ray in rays)
        light = 1 - 0.72 * hits / len(rays)
        # O metal líquido tem veios lentos, mais claros e mais escuros; a barriga é mais escura.
        flow = noise.noise(v.co * Vector((7, 3.5, 9)))
        light *= 1 + 0.16 * flow
        light *= 0.82 + 0.18 * max(0, min(1, (n.z + 0.6) / 1.2))
        light = max(0.18, min(1.0, light))
        colors += [light, light, light * 1.02 if light < 0.98 else light, 1]
    layer = mesh.color_attributes.new("cor", "FLOAT_COLOR", "POINT")
    layer.data.foreach_set("color", colors)
    # O que brilha não suja.
    glow = corpo.MATERIALS.index("acido")
    for polygon in mesh.polygons:
        if polygon.material_index == glow:
            for i in polygon.vertices:
                layer.data[i].color = (1, 1, 1, 1)


bpy.ops.wm.read_factory_settings(use_empty=True)
body = build()
rig = anima.armature()
body.parent = rig
body.modifiers.new("esqueleto", "ARMATURE").object = rig
anima.animate(rig)

target = os.path.join(ROOT, "assets", "personagens", "corredor")
os.makedirs(target, exist_ok=True)
for o in bpy.context.scene.objects:
    o.select_set(o in (body, rig))
bpy.ops.export_scene.gltf(filepath=os.path.join(target, "corredor.glb"), export_format="GLB", use_selection=True,
                          export_animation_mode="NLA_TRACKS", export_vertex_color="ACTIVE", export_all_vertex_colors=False)
body.data.calc_loop_triangles()
size = [max(v.co[i] for v in body.data.vertices) - min(v.co[i] for v in body.data.vertices) for i in range(3)]
print("TRIANGULOS", len(body.data.loop_triangles), "OSSOS", len(rig.data.bones), "TAMANHO largura/comprimento/altura", [round(s, 2) for s in size])

if "ver" in ARGS:
    import corredor_vistas
    corredor_vistas.render(rig, ARGS["ver"], ARGS.get("poses") == "1")
