"""Gera assets/personagens/tarantula/tarantula.glb: um quadrúpede blindado, original do IronGambit.

blender --background --python tools/blender/tarantula.py

No Blender a frente é +Y e o alto é +Z. As peças da perna apontam para +X a partir da junta
e são feitas uma vez só; o jogo faz as quatro cópias e as posiciona.
"""
import math
import os
import sys

import bmesh
from mathutils import Matrix, Vector

sys.dont_write_bytecode = True
sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import bpy
from pecas import export, marker, part

COXA, FEMUR, TIBIA = 0.6, 1.4, 1.7
UP, FRONT, RIGHT = Vector((0, 0, 1)), Vector((0, 1, 0)), Vector((1, 0, 0))


def rivet(p, at, normal, radius=0.028, material="metal"):
    at, normal = Vector(at), Vector(normal).normalized()
    p.rod(at - normal * 0.01, at + normal * 0.022, radius, material, 6, 0)


def rivets(p, start, end, normal, count, **kwargs):
    start, end = Vector(start), Vector(end)
    for i in range(count):
        rivet(p, start.lerp(end, (i + 0.5) / count), normal, **kwargs)


def hose(p, points, radius=0.035, material="armor"):
    """Cabo por cima de uma curva suave que passa pelos pontos de controle."""
    a, b, c = (Vector(v) for v in points)
    path = [a.lerp(b, t).lerp(b.lerp(c, t), t) for t in (i / 8 for i in range(9))]
    for start, end in zip(path, path[1:]):
        p.rod(start, end, radius, material, 7, 0)
    for end in (a, c):
        p.box(end, (radius * 3.2,) * 3, "metal", 0.012)


def piston(p, start, end, radius=0.06):
    start, end = Vector(start), Vector(end)
    middle = start.lerp(end, 0.58)
    p.rod(start, middle, radius, "armor", 10)
    p.rod(middle - (end - start) * 0.03, middle + (end - start) * 0.03, radius * 1.25, "trim", 10)
    p.rod(middle, end, radius * 0.55, "metal", 8)
    for v in (start, end):
        p.box(v, (radius * 2.4,) * 3, "metal", 0.015)


def plate(p, outline, z, thickness, material="paint", inset=0.07, studs=True):
    """Chapa horizontal [(x, y)] com moldura dourada por baixo e rebites nos cantos."""
    def slab(points, low, high, mat, bevel):
        piece = bmesh.new()
        bottom = [piece.verts.new((x, y, low)) for x, y in points]
        top = [piece.verts.new((x, y, high)) for x, y in points]
        piece.faces.new(bottom)
        piece.faces.new(top)
        for i in range(len(points)):
            j = (i + 1) % len(points)
            piece.faces.new((bottom[i], bottom[j], top[j], top[i]))
        p.add(piece, mat, bevel)

    center = sum((Vector(v) for v in outline), Vector((0, 0))) / len(outline)
    inner = [Vector(v) + (center - Vector(v)).normalized() * inset for v in outline]
    slab(outline, z, z + thickness * 0.45, "trim", 0.012)
    slab(inner, z + thickness * 0.3, z + thickness, material, 0.03)
    if studs:
        for v in inner:
            at = v + (center - v).normalized() * 0.1
            rivet(p, (at.x, at.y, z + thickness), UP)


def stencil(p, text, at, size, rotation):
    curve = bpy.data.curves.new("text", "FONT")
    curve.body, curve.size, curve.extrude = text, size, 0.008
    curve.align_x, curve.align_y = "CENTER", "CENTER"
    obj = bpy.data.objects.new("text", curve)
    bpy.context.collection.objects.link(obj)
    mesh = bpy.data.meshes.new_from_object(obj.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    piece = bmesh.new()
    piece.from_mesh(mesh)
    piece.transform(Matrix.Translation(at) @ rotation)
    p.add(piece, "armor", 0)
    bpy.data.objects.remove(obj)


def vent(p, center, size, count, material="metal"):
    """Moldura escura com aletas, deitada sobre uma face horizontal."""
    x, y, z = center
    w, d = size
    p.box((x, y, z), (w, d, 0.035), "armor", 0.008)
    for i in range(count):
        p.box((x, y - d / 2 + (i + 0.5) * d / count, z + 0.024), (w * 0.82, d / count * 0.45, 0.022), material, 0.004)


def loft(p, sections, material, bevel=0.09):
    """Casco facetado: cada seção é (y, [(meia largura, z) de baixo para cima]), espelhada em X."""
    piece = bmesh.new()
    rings = []
    for y, side in sections:
        points = [(w, z) for w, z in side] + [(-w, z) for w, z in reversed(side)]
        rings.append([piece.verts.new((x, y, z)) for x, z in points])
    for a, b in zip(rings, rings[1:]):
        for i in range(len(a)):
            j = (i + 1) % len(a)
            piece.faces.new((a[i], a[j], b[j], b[i]))
    piece.faces.new(rings[0])
    piece.faces.new(rings[-1])
    p.add(piece, material, bevel)


def panel(p, corners, material, lift=0.06, thickness=0.05):
    """Placa que acompanha uma face inclinada do casco; os quatro cantos estão sobre ela."""
    c = [Vector(v) for v in corners]
    normal = (c[1] - c[0]).cross(c[3] - c[0]).normalized()
    if normal.z < 0:
        normal = -normal
    piece = bmesh.new()
    low = [piece.verts.new(v + normal * (lift - thickness)) for v in c]
    high = [piece.verts.new(v + normal * lift) for v in c]
    piece.faces.new(low)
    piece.faces.new(high)
    for i in range(4):
        piece.faces.new((low[i], low[(i + 1) % 4], high[(i + 1) % 4], high[i]))
    p.add(piece, material, 0.018)
    middle = sum(c, Vector()) / 4
    for v in c:
        rivet(p, v.lerp(middle, 0.14) + normal * lift, normal, 0.032, "armor")


def disc(p, at, axis, radius, width):
    """Tambor de junta com anéis concêntricos nas duas faces."""
    at, axis = Vector(at), Vector(axis).normalized()
    half = axis * width / 2
    p.rod(at - half, at + half, radius, "armor", 24, 0.04)
    for s in (-1, 1):
        p.rod(at + half * s * 0.9, at + half * s * 1.12, radius * 0.76, "metal", 24, 0.02)
        p.rod(at + half * s, at + half * s * 1.22, radius * 0.56, "paint", 24, 0.02)
        p.rod(at + half * s, at + half * s * 1.32, radius * 0.3, "armor", 16, 0.02)
        p.rod(at + half * s, at + half * s * 1.4, radius * 0.11, "metal", 10, 0.008)
        u = axis.orthogonal().normalized()
        for i in range(8):
            d = Matrix.Rotation(i * math.tau / 8, 3, axis) @ u
            rivet(p, at + half * s * 1.12 + d * radius * 0.66, axis * s, radius * 0.06)


# ---------------- Chassi: baixo e curto, só para prender os quadris ----------------
hull = part("Hull", (0, 0, 1.6))
loft(hull, [(1.15, [(0.45, -0.3), (0.7, 0.0), (0.55, 0.28)]), (0.3, [(0.65, -0.55), (1.0, -0.05), (0.8, 0.34)]),
            (-0.6, [(0.65, -0.55), (1.0, -0.05), (0.8, 0.34)]), (-1.25, [(0.45, -0.3), (0.7, 0.0), (0.55, 0.28)])], "armor")
hull.rod((0, 0, 0.3), (0, 0, 0.55), 0.85, "metal", 32, 0.03)
hull.rod((0, 0, 0.4), (0, 0, 0.48), 0.9, "armor", 32)
for sx in (-1, 1):
    for sy in (-1, 1):
        at = Vector((sx * 0.95, sy * 0.85, 0.0))
        out = Vector((sx, sy, 0)).normalized()
        hull.rod((sx * 0.55, sy * 0.55, 0), at, 0.3, "metal", 16)
        disc(hull, at, UP, 0.46, 0.5)
        piston(hull, at + out * 0.1 - UP * 0.4, (sx * 0.4, sy * 0.3, -0.5), 0.07)
        hose(hull, [at + UP * 0.34, (sx * 1.15, sy * 0.35, 0.55), (sx * 0.6, sy * 0.2, 0.36)], 0.05)
for s in (-1, 1):
    hull.box((s * 0.98, -0.12, -0.05), (0.12, 0.8, 0.34), "paint", 0.04)
    for k in range(4):
        hull.box((s * 1.05, -0.4 + k * 0.18, -0.05), (0.03, 0.07, 0.28), "armor", 0.008)

# ---------------- Corpo: cunha larga que gira inteira para mirar ----------------
turret = part("Turret", (0, 0, 0.55), hull)
# Seções da frente para trás: (y, [(meia largura, z)]).
SHELL = [(2.0, [(0.3, 0.12), (0.46, 0.3), (0.26, 0.48)]),
         (1.25, [(0.62, 0.0), (1.02, 0.34), (0.5, 0.86)]),
         (0.1, [(0.85, 0.0), (1.38, 0.38), (0.66, 1.14)]),
         (-0.95, [(0.82, 0.02), (1.3, 0.42), (0.64, 1.08)]),
         (-1.65, [(0.6, 0.18), (0.9, 0.46), (0.44, 0.8)])]
loft(turret, SHELL, "armor", 0.11)


def deck(y, t, side=1):
    """Ponto na encosta de cima: t = 0 na beira larga, t = 1 na crista."""
    for (y0, a), (y1, b) in zip(SHELL, SHELL[1:]):
        if y1 <= y <= y0:
            k = (y0 - y) / (y0 - y1)
            edge = Vector(a[1]).lerp(Vector(b[1]), k)
            top = Vector(a[2]).lerp(Vector(b[2]), k)
            p = edge.lerp(top, t)
            return (side * p.x, y, p.y)
    raise ValueError(y)


for s in (-1, 1):
    # Placas sobrepostas, alternando preto e amarelo.
    for y0, y1, t0, t1, mat in ((1.9, 1.3, 0.1, 0.9, "paint"), (1.2, 0.15, 0.06, 0.52, "armor"), (1.2, 0.15, 0.58, 0.96, "armor"),
                                (0.05, -0.9, 0.06, 0.62, "armor"), (0.05, -0.9, 0.68, 0.96, "armor"), (-1.0, -1.6, 0.1, 0.9, "armor")):
        panel(turret, [deck(y0, t0, s), deck(y1, t0, s), deck(y1, t1, s), deck(y0, t1, s)], mat)
    panel(turret, [deck(1.05, 0.14, s), deck(0.35, 0.14, s), deck(0.35, 0.3, s), deck(1.05, 0.3, s)], "paint", 0.085)
    panel(turret, [deck(-0.15, 0.2, s), deck(-0.7, 0.2, s), deck(-0.7, 0.3, s), deck(-0.15, 0.3, s)], "team", 0.085)
    # Saia lateral em três gomos.
    for y, w in ((0.75, 1.2), (0.05, 1.38), (-0.65, 1.34)):
        turret.box((s * w, y, 0.3), (0.16, 0.6, 0.28), "armor", 0.05)
        turret.box((s * (w + 0.09), y + 0.08, 0.32), (0.04, 0.3, 0.16), "paint", 0.012)
        for k in range(3):
            turret.box((s * (w + 0.09), y - 0.12 - k * 0.06, 0.3), (0.025, 0.028, 0.18), "metal", 0.004)
# Crista central com o número.
loft(turret, [(1.05, [(0.3, 0.86), (0.2, 1.02)]), (0.15, [(0.44, 1.1), (0.34, 1.32)]), (-0.85, [(0.44, 1.05), (0.34, 1.27)])], "paint", 0.06)
stencil(turret, "07", (0, -0.2, 1.33), 0.46, Matrix.Rotation(math.pi, 4, "Z"))
for y in (0.12, -0.55):
    turret.box((0, y, 1.3), (0.62, 0.035, 0.05), "armor", 0.008)
vent(turret, (0, -1.15, 1.15), (0.6, 0.36), 6)
turret.rod((0.0, -0.72, 1.28), (0.0, -0.72, 1.4), 0.2, "armor", 20)
turret.rod((0.0, -0.72, 1.39), (0.0, -0.72, 1.44), 0.13, "metal", 20)
for x, h in ((-0.52, 0.85), (-0.42, 0.55)):
    turret.rod((x, -1.25, 0.95), (x, -1.35, 0.95 + h), 0.018, "metal", 6, 0)
# Sensores no nariz.
for s in (-1, 1):
    turret.rod((s * 0.16, 1.9, 0.33), (s * 0.16, 2.08, 0.33), 0.1, "metal", 16)
    turret.rod((s * 0.16, 2.07, 0.33), (s * 0.16, 2.1, 0.33), 0.065, "glow", 16, 0.008)
# Cilindros traseiros nervurados, apontados um pouco para cima.
for s in (-1, 1):
    for x, z, r in ((s * 0.98, 0.95, 0.34), (s * 0.52, 1.28, 0.24)):
        back, front = Vector((x, -2.35, z + 0.05)), Vector((x, -0.95, z + 0.3))
        axis = front - back
        turret.rod(back, front, r, "armor", 24, 0.04)
        for t, extra, mat in ((0.08, 1.14, "metal"), (0.3, 1.09, "armor"), (0.55, 1.12, "paint"), (0.8, 1.09, "armor"), (0.96, 1.14, "paint")):
            turret.rod(back + axis * (t - 0.04), back + axis * (t + 0.04), r * extra, mat, 24, 0.012)
        u = axis.normalized()
        turret.rod(front, front + u * 0.1, r * 0.82, "metal", 24, 0.02)
        for i in range(5):
            d = Matrix.Rotation(i * math.tau / 5, 3, u) @ u.orthogonal().normalized()
            hole = front + u * 0.08 + d * r * 0.5
            turret.rod(hole, hole + u * 0.05, r * 0.2, "armor", 10, 0)
        turret.rod(back - u * 0.08, back, r * 0.6, "metal", 16)
        turret.rod(back - u * 0.1, back - u * 0.07, r * 0.36, "team", 16, 0)
        turret.box((x * 0.82, -1.35, z - 0.12), (0.24, 0.5, 0.3), "armor", 0.04)
    hose(turret, [(s * 0.98, -2.2, 0.72), (s * 1.3, -1.2, 0.5), (s * 1.0, -0.4, 0.62)], 0.065)

# Canhões: longos, em caixa, lado a lado sob o nariz.
for s, tag in ((-1, "L"), (1, "R")):
    gun = part(f"Barrel_{tag}", (s * 0.38, 1.45, -0.04), turret)
    disc(gun, (s * 0.12, 0, 0), RIGHT, 0.26, 0.3)
    loft(gun, [(-0.2, [(0.2, -0.22), (0.26, 0.0), (0.18, 0.24)]), (1.15, [(0.2, -0.22), (0.26, 0.0), (0.18, 0.24)]),
               (1.4, [(0.14, -0.16), (0.18, 0.0), (0.12, 0.18)])], "armor", 0.04)
    gun.box((0, 0.45, 0.27), (0.3, 0.9, 0.07), "paint", 0.022)
    gun.box((s * 0.265, 0.4, 0.0), (0.05, 0.62, 0.2), "paint", 0.012)
    for k in range(5):
        gun.box((s * 0.3, 0.18 + k * 0.11, 0.0), (0.02, 0.05, 0.14), "armor", 0.004)
    gun.box((0, 1.95, 0.0), (0.24, 1.2, 0.3), "metal", 0.045)
    gun.box((0, 1.95, 0.17), (0.16, 1.1, 0.07), "armor", 0.02)
    for k in range(6):
        gun.box((0, 1.55 + k * 0.15, 0.0), (0.27, 0.05, 0.12), "armor", 0.008)
    gun.box((0, 1.5, 0.02), (0.34, 0.16, 0.4), "paint", 0.03)
    gun.box((0, 2.68, 0.0), (0.34, 0.42, 0.36), "armor", 0.06)
    gun.box((0, 2.68, 0.19), (0.24, 0.3, 0.05), "paint", 0.012)
    gun.rod((0, 2.88, 0), (0, 2.93, 0), 0.09, "metal", 14, 0.008)
    gun.rod((0, 2.925, 0), (0, 2.94, 0), 0.055, "armor", 12, 0)
    piston(gun, (0, 0.1, -0.3), (0, 1.5, -0.2), 0.055)
    hose(gun, [(0, -0.1, 0.28), (0, 0.5, 0.52), (0, 1.3, 0.22)], 0.035)
    marker(f"Muzzle_{tag}", (0, 3.0, 0), gun)

# ---------------- Perna: curta e pesada (o jogo faz as quatro cópias) ----------------
coxa = part("Coxa", (1.0, 0.9, 1.6))
coxa.box((COXA * 0.5, 0, 0), (COXA * 0.85, 0.5, 0.44), "armor", 0.08)
coxa.box((COXA * 0.45, 0, 0.26), (COXA * 0.7, 0.56, 0.12), "paint", 0.04)
disc(coxa, (COXA, 0, 0), FRONT, 0.36, 0.66)

femur = part("Femur", (1.6, 0.9, 1.6))
for s in (-1, 1):
    femur.box((FEMUR * 0.5, s * 0.24, 0), (FEMUR * 0.86, 0.14, 0.4), "armor", 0.045)
    rivets(femur, (0.35, s * 0.32, -0.1), (FEMUR - 0.35, s * 0.32, -0.1), (0, s, 0), 4, radius=0.04)
    femur.box((FEMUR * 0.5, s * 0.32, 0.05), (FEMUR * 0.45, 0.04, 0.16), "paint", 0.012)
femur.box((FEMUR * 0.5, 0, -0.02), (FEMUR * 0.6, 0.36, 0.22), "metal", 0.035)
plate(femur, [(0.22, -0.3), (1.0, -0.36), (1.2, -0.12), (1.2, 0.12), (1.0, 0.36), (0.22, 0.3)], 0.18, 0.2, "armor", 0.05)
plate(femur, [(0.36, -0.2), (0.9, -0.24), (1.02, 0), (0.9, 0.24), (0.36, 0.2)], 0.36, 0.09, "paint", 0.03)
piston(femur, (0.15, 0, -0.34), (FEMUR - 0.2, 0, -0.3), 0.11)
hose(femur, [(0.1, 0.3, 0.1), (0.75, 0.52, 0.3), (FEMUR - 0.1, 0.3, 0.12)], 0.05)
disc(femur, (FEMUR, 0, 0), FRONT, 0.42, 0.7)

tibia = part("Tibia", (3.1, 0.9, 1.6))
# Joelho em bloco, com capa amarela.
tibia.box((0.02, 0, 0.42), (0.56, 0.56, 0.34), "paint", 0.11)
tibia.box((0.02, 0, 0.62), (0.3, 0.32, 0.09), "armor", 0.03)
for s in (-1, 1):
    tibia.box((0.02, s * 0.17, 0.66), (0.22, 0.05, 0.04), "metal", 0.008)
    tibia.box((0.3, s * 0.37, 0.0), (0.56, 0.08, 0.3), "armor", 0.03)
tibia.box((0.75, 0, 0.0), (0.9, 0.42, 0.42), "armor", 0.08)
tibia.box((1.3, 0, 0.0), (0.6, 0.34, 0.34), "metal", 0.05)
plate(tibia, [(0.4, -0.27), (1.2, -0.3), (1.5, -0.14), (1.5, 0.14), (1.2, 0.3), (0.4, 0.27)], 0.2, 0.18, "armor", 0.05)
plate(tibia, [(0.55, -0.16), (1.15, -0.19), (1.35, 0), (1.15, 0.19), (0.55, 0.16)], 0.36, 0.08, "paint", 0.025)
for s in (-1, 1):
    tibia.box((0.95, s * 0.23, 0.0), (0.6, 0.04, 0.2), "paint", 0.012)
    piston(tibia, (0.2, s * 0.3, -0.24), (1.45, s * 0.2, -0.2), 0.065)
tibia.rod((TIBIA - 0.3, 0, 0), (TIBIA - 0.1, 0, 0), 0.25, "armor", 18, 0.03)

foot = part("Foot", (5.0, 0.9, 0.45))
disc(foot, (0, 0, 0), FRONT, 0.26, 0.52)
foot.rod((0, 0, -0.08), (0, 0, -0.28), 0.22, "metal", 18)
foot.rod((0, 0, -0.26), (0, 0, -0.45), 0.55, "armor", 8, 0.05, tip=0.42)
foot.rod((0, 0, -0.27), (0, 0, -0.22), 0.3, "paint", 8, 0.015)
for i in range(4):
    a = i * math.tau / 4
    d = Vector((math.cos(a), math.sin(a), 0))
    foot.box(d * 0.48 - UP * 0.36, (0.3, 0.3, 0.17), "armor", 0.05)
    foot.box(d * 0.46 - UP * 0.25, (0.18, 0.18, 0.06), "paint", 0.018)

# O corpo domina a silhueta: maior que o chassi e assentado nele.
for item in __import__("pecas").parts:
    name = item.object.name
    if name == "Turret" or name.startswith("Barrel"):
        bmesh.ops.scale(item.bm, vec=(1.16, 1.12, 1.12), verts=item.bm.verts)
    if name.startswith("Barrel"):
        bmesh.ops.scale(item.bm, vec=(1.15, 1.0, 1.15), verts=item.bm.verts)
        item.object.location = [a * b for a, b in zip(item.object.location, (1.16, 1.12, 1.12))]
        for child in item.object.children:
            child.location.y *= 1.12
    if name == "Turret":
        item.object.location.z = 0.45
    item.finish()
export("tarantula")
