"""Gera assets/personagens/corredor/corredor.glb a partir da matriz (versão 2), que fica fora do git.

blender --background --python tools/blender/corredor.py -- [--matriz=ARQUIVO] [--ver=PASTA]

Reduz a malha e as texturas, vira a frente para -Z (no Godot), põe 1,18 m de altura, acende o verde, monta o
esqueleto e grava as animações (corredor_anima.py). --ver grava quadros de conferência.
"""
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)
ARGS = dict(a[2:].split("=", 1) for a in sys.argv[sys.argv.index("--") + 1:] if "=" in a) if "--" in sys.argv else {}
SOURCE = ARGS.get("matriz", os.path.join(ROOT, "assets-originais", "corredor", "corredor-v2.glb"))
FACES, HEIGHT = 30000, 1.18
TEXTURES = {"basecolor": ("cor", 2048), "normal": ("relevo", 2048), "rm": ("orm", 1024)}

import corredor_anima as anima  # noqa: E402

J = anima.J


def reduce():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=SOURCE, merge_vertices=True)
    body = next(o for o in bpy.context.scene.objects if o.type == "MESH")
    bpy.context.view_layer.objects.active = body
    body.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    mesh = body.data
    mesh.transform(Matrix.Rotation(math.pi, 4, "Z"))  # a matriz olha para -Y
    mesh.transform(Matrix.Scale(HEIGHT / max(v.co.z for v in mesh.vertices), 4))
    mesh.calc_loop_triangles()
    decimate = body.modifiers.new("d", "DECIMATE")
    decimate.ratio = FACES / len(mesh.loop_triangles)
    bpy.ops.object.modifier_apply(modifier=decimate.name)
    for image in list(bpy.data.images):
        for suffix, (name, size) in TEXTURES.items():
            if os.path.splitext(image.name)[0].endswith("_" + suffix):
                image.scale(size, size)
                image.name = "corredor_" + name
                image.pack()
    body.name = mesh.name = "corredor"
    return body


def glow(body):
    """O verde vem pintado na matriz: a mesma cor vira o que acende."""
    color = bpy.data.images["corredor_cor"]
    size = color.size[0]
    pixels = np.empty(size * size * 4, np.float32)
    color.pixels.foreach_get(pixels)
    rgba = pixels.reshape(size, size, 4)
    r, g, b = rgba[..., 0], rgba[..., 1], rgba[..., 2]
    mask = np.clip((g - np.maximum(r, b) * 1.15 - 0.03) * 8, 0, 1) * np.clip((g - 0.16) * 6, 0, 1)
    light = np.zeros_like(rgba)
    light[..., 0], light[..., 1], light[..., 2] = mask * g * 0.45, mask * np.minimum(g * 1.5, 1), mask * g * 0.06
    light[..., 3] = 1
    half = bpy.data.images.new("corredor_luz", size, size, alpha=True)
    half.pixels.foreach_set(light.ravel())
    half.scale(1024, 1024)
    half.file_format = "JPEG"
    half.pack()
    tree = body.data.materials[0].node_tree
    node = next(n for n in tree.nodes if n.type == "BSDF_PRINCIPLED")
    texture = tree.nodes.new("ShaderNodeTexImage")
    texture.image = half
    tree.links.new(texture.outputs["Color"], node.inputs["Emission Color"])
    node.inputs["Emission Strength"].default_value = 1.3
    body.data.materials[0].name = "corredor"


# ---------- pele ----------

def segments():
    """Cada osso como um volume: (osso, começo, fim, raio)."""
    v = lambda *p: np.array(p, float)
    at = {n: np.array(p) for n, p in J.items()}
    found = [("hips", v(0, -0.08, 0.74), at["spine"] * 0.5 + at["hips"] * 0.5, 0.17),
             ("spine", v(0, 0.19, 0.78), at["chest"] * 0.5 + at["spine"] * 0.5, 0.14),
             ("chest", v(0, 0.51, 0.76), v(0, 0.86, 0.74), 0.23),
             ("neck", v(0, 0.90, 0.80), at["head"], 0.13),
             ("head", at["head"], v(0, 1.55, 0.78), 0.12)]
    ends = [at[f"tail{i}"] for i in range(1, 6)] + [v(0, -1.6, 0.68)]
    found += [(f"tail{i + 1}", a, b, 0.09 - i * 0.012) for i, (a, b) in enumerate(zip(ends, ends[1:]))]
    for s, x in (("R", 1), ("L", -1)):
        chain = lambda *names: [at[f"{n}_{s}"] for n in names]
        front = chain("fu", "fl", "fp") + [v(0.23 * x, 0.88, 0.03)]
        hind = chain("hu", "hl", "hm", "hp") + [v(0.25 * x, -0.04, 0.03)]
        found += [(f"{n}_{s}", a, b, r) for n, a, b, r in zip(("fu", "fl", "fp"), front, front[1:], (0.12, 0.055, 0.08))]
        found += [(f"{n}_{s}", a, b, r) for n, a, b, r in zip(("hu", "hl", "hm", "hp"), hind, hind[1:], (0.13, 0.07, 0.05, 0.08))]
    return found


def skin(body, rig):
    mesh = body.data
    p = np.array([v.co for v in mesh.vertices])
    x, y, z = p[:, 0], p[:, 1], p[:, 2]
    names, distance = [], []
    for name, a, b, radius in segments():
        way = b - a
        t = np.clip(((p - a) @ way) / (way @ way), 0, 1)
        d = np.linalg.norm(p - a - t[:, None] * way, axis=1) - radius
        if name[0] in "fh" and "_" in name:
            # Perna só puxa o próprio lado, e nada do que está no meio do corpo ou acima do ombro.
            side = 1 if name.endswith("R") else -1
            d = np.where((x * side > 0.02) & ((x * side > 0.11) | (z < 0.45)) & (z < 0.86), d, 9.0)
        elif name.startswith("tail"):
            d = np.where(z > 0.45, d, 9.0)
        else:
            d = np.where(z > 0.36, d, 9.0)
        names.append(name)
        distance.append(d)
    d = np.stack(distance)
    w = np.exp(-(d - d.min(0)) / 0.022)
    w /= w.sum(0)
    # A mandíbula é o que fica abaixo da linha da boca.
    mouth = np.interp(y, (1.19, 1.31, 1.45), (0.79, 0.69, 0.66))
    jaw = np.clip((y - 1.17) / 0.04, 0, 1) * np.clip((mouth - z) / 0.025, 0, 1) * (z > 0.5)
    w *= 1 - jaw
    names.append("jaw")
    w = np.vstack((w, jaw))
    # Média com os vizinhos, para não haver degrau entre uma parte e outra.
    edges = np.array([e.vertices for e in mesh.edges])
    ends = np.concatenate((edges, edges[:, ::-1]))
    count = np.maximum(np.bincount(ends[:, 0], minlength=len(p)), 1)
    for _ in range(4):
        around = np.stack([np.bincount(ends[:, 0], weights=row[ends[:, 1]], minlength=len(p)) for row in w]) / count
        w = w * 0.5 + around * 0.5
    groups = {b.name: body.vertex_groups.new(name=b.name) for b in rig.data.bones}
    order = np.argsort(-w, axis=0)[:4]
    for i in range(len(p)):
        best = [(names[j], w[j, i]) for j in order[:, i] if w[j, i] > 0.02]
        total = sum(value for _, value in best)
        for name, value in best:
            groups[name].add([i], value / total, "REPLACE")
    body.parent = rig
    body.modifiers.new("esqueleto", "ARMATURE").object = rig


def preview(rig, folder):
    scene = bpy.context.scene
    camera = bpy.data.objects.new("c", bpy.data.cameras.new("c"))
    scene.collection.objects.link(camera)
    scene.camera = camera
    camera.data.type, camera.data.ortho_scale = "ORTHO", 3.6
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light, scene.display.shading.color_type = "STUDIO", "TEXTURE"
    scene.render.resolution_x, scene.render.resolution_y = 1100, 560
    way = Vector((-1, 0.35, 0.18)).normalized()
    camera.location = Vector((0, 0, 0.6)) + way * 5
    camera.rotation_euler = (-way).to_track_quat("-Z", "Y").to_euler()
    # Uma folha por animação, com os quadros em sequência (esquerda para a direita, de cima para baixo).
    w, h = scene.render.resolution_x, scene.render.resolution_y = 500, 320
    for name, frames in (("Walk", range(0, 21, 3)), ("Run", range(0, 15, 2)), ("Leap", range(0, 14)), ("Land", (0, 2, 4, 7, 9, 11, 13, 15, 18)), ("Attack", (0, 3, 5, 6, 7, 9, 12, 16))):
        for track in rig.animation_data.nla_tracks:
            track.mute = track.name != name
        frames, columns = list(frames), 3
        rows = math.ceil(len(frames) / columns)
        sheet = np.ones((rows * h, columns * w, 4), np.float32)
        for i, frame in enumerate(frames):
            scene.frame_set(frame)
            scene.render.filepath = f"{folder}/q.png"
            bpy.ops.render.render(write_still=True)
            shot = bpy.data.images.load(scene.render.filepath)
            pixels = np.empty(w * h * 4, np.float32)
            shot.pixels.foreach_get(pixels)
            bpy.data.images.remove(shot)
            y, x = (rows - 1 - i // columns) * h, i % columns * w   # a imagem começa por baixo
            sheet[y:y + h, x:x + w] = pixels.reshape(h, w, 4)
            sheet[y:y + 2, x:x + w, :3] = sheet[y:y + h, x:x + 2, :3] = 0
        out = bpy.data.images.new(name, columns * w, rows * h, alpha=True)
        out.pixels.foreach_set(sheet.ravel())
        out.filepath_raw, out.file_format = f"{folder}/{name}.png", "PNG"
        out.save()


body = reduce()
glow(body)
rig = anima.armature()
skin(body, rig)
anima.animate(rig)

for o in bpy.context.scene.objects:
    o.select_set(o in (body, rig))
bpy.ops.export_scene.gltf(filepath=os.path.join(ROOT, "assets", "personagens", "corredor", "corredor.glb"), export_format="GLB", use_selection=True,
                          export_animation_mode="NLA_TRACKS", export_image_format="JPEG", export_jpeg_quality=90)
body.data.calc_loop_triangles()
print("TRIANGULOS", len(body.data.loop_triangles), "OSSOS", len(rig.data.bones))

if "ver" in ARGS:
    preview(rig, ARGS["ver"])
