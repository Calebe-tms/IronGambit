"""Gera assets/personagens/stingwing/stingwing.glb a partir da matriz do Tripo, que fica fora do projeto.

blender --background --python tools/blender/stingwing.py -- [--matriz=ARQUIVO] [--ver=PASTA] [--reduzida=ARQUIVO.blend]

Reduz a malha e as texturas, alinha a frente com -Z (no Godot), põe 2 m de altura, monta o esqueleto,
grava as animações (stingwing_anima.py) e o míssil em que a mão se transforma.
--reduzida guarda a malha já reduzida, para repetir o resto sem reabrir a matriz, que é enorme.
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector, kdtree

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)
ARGS = dict(a[2:].split("=", 1) for a in sys.argv[sys.argv.index("--") + 1:] if "=" in a) if "--" in sys.argv else {}
SOURCE = ARGS.get("matriz", "G:/Meu Drive/3D Models/insectoid-cyborg-tripo.glb")
FACES, TEXTURE, HEIGHT = 20000, 1024, 2.0


def asymmetry(points, angle):
    turned = [Matrix.Rotation(angle, 3, "Z") @ p for p in points]
    cx = sum(p.x for p in turned) / len(turned)
    tree = kdtree.KDTree(len(turned))
    for i, p in enumerate(turned):
        tree.insert(p, i)
    tree.balance()
    return sum(min(tree.find((2 * cx - p.x, p.y, p.z))[2], 0.05) for p in turned[::3])


def reduce():
    """Da matriz à malha leve, de frente para +Y no Blender (-Z no Godot)."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=SOURCE, merge_vertices=True)
    body = next(o for o in bpy.context.scene.objects if o.type == "MESH")
    bpy.context.view_layer.objects.active = body
    body.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    decimate = body.modifiers.new("d", "DECIMATE")
    decimate.ratio = FACES / len(body.data.polygons)
    bpy.ops.object.modifier_apply(modifier=decimate.name)
    mesh = body.data
    # A matriz vem torta. As pernas são simétricas: o ângulo que melhor as espelha dá a frente.
    top = max(v.co.z for v in mesh.vertices)
    low = [v.co.copy() for v in mesh.vertices if v.co.z < 0.4 * top]
    best = min((math.radians(a) for a in range(-90, 91)), key=lambda a: asymmetry(low, a))
    mesh.transform(Matrix.Rotation(best + math.pi, 4, "Z"))
    legs = [v.co for v in mesh.vertices if v.co.z < 0.4 * top]
    middle = Vector(((max(p.x for p in legs) + min(p.x for p in legs)) / 2, sum(p.y for p in legs) / len(legs), 0))
    mesh.transform(Matrix.Translation(-middle))
    mesh.transform(Matrix.Scale(HEIGHT / top, 4))
    for image in bpy.data.images:
        if image.size[0] > TEXTURE:
            image.scale(TEXTURE, TEXTURE)
            image.pack()
        image.name = "stingwing_" + ("cor" if "color" in image.name else "relevo" if "normal" in image.name else "orm")
    body.name = mesh.name = "stingwing"


cached = ARGS.get("reduzida")
if cached and os.path.exists(cached):
    bpy.ops.wm.open_mainfile(filepath=cached)
else:
    reduce()
    if cached:
        bpy.ops.wm.save_as_mainfile(filepath=cached)

import stingwing_anima as anima  # noqa: E402

scene = bpy.context.scene
body = bpy.data.objects["stingwing"]
mesh = body.data


# ---------- pele ----------

def smooth(a, b, x):
    t = min(1.0, max(0.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def table(points, x):
    """Interpola uma lista de (x, valor)."""
    if x <= points[0][0]:
        return points[0][1]
    for (x0, y0), (x1, y1) in zip(points, points[1:]):
        if x <= x1:
            return y0 + (y1 - y0) * (x - x0) / (x1 - x0)
    return points[-1][1]


# Até onde vão as costas (y) e a que distância do meio começa o braço (x), por altura.
BACK = [(0.8, -0.095), (1.16, -0.095), (1.24, -0.03), (1.36, -0.03), (1.6, -0.06)]
INNER_ARM = [(0.78, 0.23), (1.0, 0.228), (1.1, 0.192), (1.2, 0.16), (1.3, 0.14), (1.4, 0.148), (1.5, 0.142), (1.62, 0.13)]


def part(p):
    x, y, z = abs(p.x), p.y, p.z
    if z > 0.62 and z < 1.66 and y < table(BACK, z):
        if x < 0.045 and z < 1.42:
            return "tail"
        return "wing_up" if z > table([(0.05, 1.43), (0.3, 1.36)], x) else "wing_low"
    if z >= 1.66:
        # As asas ficam em um plano que sai das costas para fora e para trás; as pontas da cabeça, não.
        off = abs((x - 0.08) * 0.76 + (y + 0.05) * 0.65)
        return "wing_up" if y < -0.06 and off < 0.065 or x > 0.24 and y < 0 else "body"
    if z > 0.72 and x > table(INNER_ARM, z):
        return "arm"
    return "leg" if z < 0.98 and not (x < 0.03 and z > 0.9) else "body"


def chain(z, *joints):
    """Divide o peso entre ossos seguidos; joints: (altura, meia largura da dobra, osso de cima, osso de baixo)."""
    weights = {joints[0][2]: 1.0}
    for at, half, _, below in joints:
        w = smooth(at + half, at - half, z)
        weights = {k: v * (1 - w) for k, v in weights.items()}
        weights[below] = w
    return weights


def weigh(p, kind):
    s = "R" if p.x > 0 else "L"
    if kind in ("wing_up", "wing_low"):
        joint = anima.J[f"{kind}_{s}"]
        w = smooth(0.0, 0.07, math.hypot(p.x - joint.x, p.y - joint.y))
        return {f"{kind}_{s}": w, "chest": 1 - w}
    if kind == "tail":
        w = smooth(0.0, 0.08, table(BACK, p.z) - p.y)
        return {"tail": w, "chest" if p.z > 1.25 else "hips": 1 - w}
    if kind == "arm":
        w = chain(p.z, (1.26, 0.045, f"upper_arm_{s}", f"forearm_{s}"), (0.995, 0.025, None, f"hand_{s}"))
        root = smooth(0.13, 0.19, abs(p.x)) if p.z > 1.4 else 1.0
        w = {k: v * root for k, v in w.items()}
        w[f"shoulder_{s}"] = 1 - root
        return w
    if kind == "leg":
        w = chain(p.z, (0.94, 0.07, "hips", f"thigh_{s}"), (0.575, 0.05, None, f"shin_{s}"), (0.155, 0.03, None, f"foot_{s}"))
        toe = smooth(0.06, 0.11, p.y) * smooth(0.14, 0.09, p.z)
        w[f"toe_{s}"] = w[f"foot_{s}"] * toe
        w[f"foot_{s}"] *= 1 - toe
        return w
    w = {"hips": 1.0}
    for at, half, name in ((1.13, 0.06, "spine"), (1.3, 0.07, "chest"), (1.57, 0.035, "neck"), (1.65, 0.03, "head")):
        k = smooth(at - half, at + half, p.z)
        w = {n: v * (1 - k) for n, v in w.items()}
        w[name] = k
    if p.z > 1.77:
        # As antenas saem do rosto para a frente.
        k = smooth(0.232, 0.262, p.y)
        w = {n: v * (1 - k) for n, v in w.items()}
        w[f"antenna_{s}"] = k
    return w


def skin(rig):
    kinds = [part(v.co) for v in mesh.vertices]
    # Mão encostada na coxa, asa encostada na nádega: o Tripo soldou, aqui se corta.
    apart = {frozenset(("arm", "leg")), frozenset(("arm", "wing_low")), frozenset(("arm", "tail")), frozenset(("leg", "tail")), frozenset(("leg", "wing_low"))}
    cut = [f.index for f in mesh.polygons
           if any(frozenset((kinds[a], kinds[b])) in apart for a in f.vertices for b in f.vertices)
           or "arm" in (k := {kinds[v] for v in f.vertices}) and "body" in k and f.center.z < 1.36]
    print("CORTADAS", len(cut), "PARTES", {k: kinds.count(k) for k in set(kinds)})
    weights = [weigh(v.co, k) for v, k in zip(mesh.vertices, kinds)]
    near = [[] for _ in kinds]
    gone = set(cut)
    for f in mesh.polygons:
        if f.index in gone:
            continue
        for a in f.vertices:
            near[a] += [b for b in f.vertices if b != a]
    # Um pouco de média com os vizinhos tira o degrau entre as partes.
    for _ in range(3):
        fresh = []
        for own, around in zip(weights, near):
            total = {k: v * 0.5 for k, v in own.items()}
            for b in around:
                for k, v in weights[b].items():
                    total[k] = total.get(k, 0) + v * 0.5 / len(around)
            fresh.append(total if around else own)
        weights = fresh
    groups = {b.name: body.vertex_groups.new(name=b.name) for b in rig.data.bones}
    for i, w in enumerate(weights):
        best = sorted(((v, k) for k, v in w.items() if v > 0.01), reverse=True)[:4]
        total = sum(v for v, _ in best)
        for v, k in best:
            groups[k].add([i], v / total, "REPLACE")
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.faces[i] for i in cut], context="FACES")
    bm.to_mesh(mesh)
    bm.free()
    body.parent = rig
    body.modifiers.new("esqueleto", "ARMATURE").object = rig


# ---------- míssil ----------

def missile():
    """Pequeno míssil de bico para +Y: anéis de (y, raio), quatro aletas e a chama acesa atrás."""
    bm = bmesh.new()
    sides, rings = 14, []
    profile = [(-0.15, 0.030, 2), (-0.13, 0.044, 1), (-0.05, 0.050, 1), (-0.045, 0.056, 2), (-0.02, 0.056, 2), (-0.015, 0.050, 0),
               (0.07, 0.050, 0), (0.075, 0.045, 2), (0.09, 0.045, 2), (0.095, 0.050, 0), (0.14, 0.038, 0), (0.175, 0.020, 0), (0.19, 0.004, 2)]
    for y, r, _ in profile:
        rings.append([bm.verts.new((r * math.cos(i * math.tau / sides), y, r * math.sin(i * math.tau / sides))) for i in range(sides)])
    for k, (a, b) in enumerate(zip(rings, rings[1:])):
        for i in range(sides):
            f = bm.faces.new((a[i], b[i], b[(i + 1) % sides], a[(i + 1) % sides]))
            f.material_index, f.smooth = profile[k][2], True
    bm.faces.new(rings[0]).material_index = 2
    for i in range(4):
        spin = Matrix.Rotation(math.pi / 4 + i * math.pi / 2, 4, "Y")
        outline = [(0.040, -0.02), (0.115, -0.10), (0.115, -0.165), (0.040, -0.13)]
        faces = [[bm.verts.new(spin @ Vector((x, y, h))) for x, y in outline] for h in (-0.004, 0.004)]
        bm.faces.new(faces[0]).material_index = 0
        bm.faces.new(faces[1][::-1]).material_index = 0
        for j in range(4):
            bm.faces.new((faces[0][j], faces[1][j], faces[1][(j + 1) % 4], faces[0][(j + 1) % 4])).material_index = 1
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    data = bpy.data.meshes.new("missil")
    bm.to_mesh(data)
    bm.free()
    for name, color, metal, rough, glow in (("laranja", (0.75, 0.26, 0.03), 0.3, 0.5, 0), ("grafite", (0.05, 0.05, 0.055), 0.7, 0.45, 0),
                                            ("acido", (0.26, 1.0, 0.04), 0, 0.5, 4)):
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        node = m.node_tree.nodes["Principled BSDF"]
        node.inputs["Base Color"].default_value = (*color, 1)
        node.inputs["Metallic"].default_value, node.inputs["Roughness"].default_value = metal, rough
        node.inputs["Emission Color"].default_value = (*color, 1)
        node.inputs["Emission Strength"].default_value = glow
        data.materials.append(m)
    thing = bpy.data.objects.new("missil", data)
    scene.collection.objects.link(thing)
    return thing


rig = anima.armature()
skin(rig)
rocket = missile()
anima.animate(rig, os.path.join(ROOT, "assets", "personagens", "soldado", "soldado.glb"))

for o in scene.objects:
    o.select_set(o in (body, rig, rocket))
bpy.ops.export_scene.gltf(filepath=os.path.join(ROOT, "assets", "personagens", "stingwing", "stingwing.glb"), export_format="GLB", use_selection=True,
                          export_animation_mode="NLA_TRACKS", export_image_format="JPEG", export_jpeg_quality=90)
print("FACES", len(mesh.polygons), "OSSOS", len(rig.data.bones))

if "ver" in ARGS:
    anima.preview(rig, body, rocket, ARGS["ver"])
