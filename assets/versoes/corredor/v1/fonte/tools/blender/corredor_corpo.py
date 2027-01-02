"""Corpo do Corredor, o básico dos Nhar'ek: metal líquido endurecido.

Músculos, pescoço, pernas e cauda são volumes que se fundem (campo de distância) em uma malha só; placas,
cabeça, dentes, garras e a lâmina da cauda são peças de quina viva. As medidas são os pixels das imagens de
referência (docs/jogo/unidades/imagens): u e v vêm da vista de lado esquerdo, w é a meia largura, das vistas
de cima e de frente. Frente em +Y, direita em +X, em metros.
"""
import math

import bmesh
import bpy
import numpy as np
import openvdb
from mathutils import Vector

S = 0.0027                      # metros por pixel da vista de lado
CENTER, GROUND = 520.0, 640.0   # pixel que fica na origem e pixel do chão
STEP = 0.0045                   # grão da escultura
MATERIALS = ("metal", "placa", "junta", "osso", "boca", "acido")
SIDES = ("R", "L")


def P(u, v, w=0.0):
    return Vector((w * S, (CENTER - u) * S, (GROUND - v) * S))


def mirror(p, side):
    return Vector((-p.x, p.y, p.z)) if side == "L" else p


# ---------- esqueleto ----------

PARENTS, JOINTS = {}, {}


def joint(name, parent, at):
    PARENTS[name], JOINTS[name] = parent, at


joint("hips", "root", P(675, 325))
joint("spine", "hips", P(560, 300))
joint("chest", "spine", P(430, 310))
joint("neck", "chest", P(315, 290))
joint("head", "neck", P(235, 290))
joint("jaw", "head", P(208, 325))
TAIL = [(720, 325), (810, 325), (900, 332), (985, 335), (1065, 335), (1140, 335)]
for _i, (_u, _v) in enumerate(TAIL[:-1]):
    joint(f"tail{_i + 1}", "hips" if _i == 0 else f"tail{_i}", P(_u, _v))
# Patas: (junta, pai, u, v, w). A última é a ponta das garras, só para medir.
FRONT = [("fu", "chest", 372, 350, 66), ("fl", "fu", 418, 455, 96), ("fp", "fl", 345, 578, 120)]
HIND = [("hu", "hips", 680, 330, 55), ("hl", "hu", 652, 445, 98), ("hm", "hl", 740, 538, 106), ("hp", "hm", 722, 608, 116)]
for _s in SIDES:
    for _chain in (FRONT, HIND):
        for _name, _parent, _u, _v, _w in _chain:
            joint(f"{_name}_{_s}", _parent if _parent in ("chest", "hips") else f"{_parent}_{_s}", mirror(P(_u, _v, _w), _s))
JOINTS["root"] = Vector()


# ---------- volumes que se fundem (só o lado direito e o meio) ----------

solids, holes = [], []


class Tube:
    """Fio de esferas ao longo de pontos (u, v, w); bones: um osso, ou um por ponto."""

    def __init__(self, points, radii, bones, k=10, squash=(1, 1, 1)):
        p = np.array([tuple(P(*q)) for q in points])
        r = np.array(radii, float) * S
        names = [bones] * len(p) if isinstance(bones, str) else list(bones)
        if len(p) > 2:
            p, r, names = self.curve(p, r, names, 4)
        self.p, self.r, self.names, self.k = p, r, names, k * S
        self.squash = np.array(squash, float)

    @staticmethod
    def curve(p, r, names, n):
        """Catmull-Rom, para as curvas não terem quinas."""
        ends = np.vstack((2 * p[0] - p[1], p, 2 * p[-1] - p[-2]))
        out, radius, who = [], [], []
        for i in range(len(p) - 1):
            a, b, c, d = ends[i:i + 4]
            for j in range(n):
                t = j / n
                out.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
                radius.append(r[i] + (r[i + 1] - r[i]) * t)
                who.append(names[i if t < 0.5 else i + 1])
        return np.array(out + [p[-1]]), np.array(radius + [r[-1]]), who + [names[-1]]

    def segments(self):
        for i in range(len(self.p) - 1):
            yield self.p[i], self.p[i + 1], self.r[i], self.r[i + 1], self.names[i]

    def distance(self, x, y, z, a, b, ra, rb):
        sx, sy, sz = self.squash
        dx, dy, dz = (b - a) / self.squash
        px, py, pz = (x - a[0]) / sx, (y - a[1]) / sy, (z - a[2]) / sz
        length = dx * dx + dy * dy + dz * dz
        t = np.clip((px * dx + py * dy + pz * dz) / length, 0, 1) if length > 1e-12 else 0.0
        d = np.sqrt((px - dx * t) ** 2 + (py - dy * t) ** 2 + (pz - dz * t) ** 2) - (ra + (rb - ra) * t)
        return d * min(self.squash)


def add(points, radii, bones, k=10, squash=(1, 1, 1)):
    solids.append(Tube(points, radii, bones, k, squash))


def cut(points, radii, k=4, squash=(1, 1, 1)):
    holes.append(Tube(points, radii, "", k, squash))


def describe():
    # ---------- tronco: peito fundo, cintura fina, quadril ----------
    add([(300, 300, 0), (370, 325, 0), (430, 320, 0), (500, 310, 0), (570, 315, 0), (640, 320, 0), (690, 325, 0)],
        [34, 56, 60, 52, 31, 34, 40], ["neck", "chest", "chest", "chest", "spine", "hips", "hips"], k=22, squash=(1.1, 1, 1))
    add([(345, 385, 0), (395, 372, 0), (460, 352, 0), (540, 330, 0)], [30, 36, 28, 16], ["chest", "chest", "chest", "spine"], k=20, squash=(1.05, 1, 1))
    add([(330, 400, 12), (375, 340, 30), (430, 300, 34)], [15, 24, 20], "chest", k=16)
    # Quadril.
    add([(650, 320, 20), (690, 330, 34), (720, 325, 18)], [24, 30, 20], "hips", k=14)
    # ---------- pescoço ----------
    add([(355, 320, 0), (300, 292, 0), (255, 285, 0), (225, 288, 0)], [44, 35, 31, 31], ["chest", "neck", "neck", "head"], k=16)
    add([(345, 355, 14), (285, 330, 18), (225, 318, 22)], [15, 11, 12], ["chest", "neck", "head"], k=8)
    add([(350, 300, 24), (290, 270, 22), (235, 265, 24)], [12, 9, 10], ["chest", "neck", "head"], k=8)
    # Miolo da cabeça, que as placas cobrem.
    add([(245, 285, 0), (195, 300, 0), (140, 325, 0)], [30, 26, 14], "head", k=10)
    # ---------- cauda ----------
    add([(690, 322, 0), (760, 325, 0), (850, 328, 0), (940, 334, 0), (1040, 336, 0), (1145, 338, 0)],
        [40, 28, 22, 18, 14, 8], ["hips", "tail1", "tail2", "tail3", "tail4", "tail5"], k=12, squash=(0.9, 1, 1))
    # ---------- pata da frente ----------
    add([(395, 318, 45), (372, 350, 66), (392, 400, 83), (418, 452, 96)], [29, 35, 24, 14], ["fu_R"] * 4, k=12, squash=(0.9, 1, 1))  # braço
    add([(360, 340, 66), (352, 385, 78), (385, 430, 91)], [21, 23, 10], "fu_R", k=6)                                   # músculo da frente
    add([(405, 335, 62), (428, 390, 81), (430, 440, 94)], [17, 18, 8], "fu_R", k=6)                                   # tríceps
    add([(415, 455, 96), (388, 492, 105), (360, 545, 116), (345, 578, 120)], [15, 18, 10, 11], "fl_R", k=7)               # antebraço
    add([(426, 462, 98), (398, 515, 110), (360, 575, 120)], [7, 10, 6], "fl_R", k=3)
    add([(345, 578, 120), (336, 600, 121), (326, 615, 122)], [12, 16, 17], "fp_R", k=7, squash=(1.2, 1, 0.9))
    # ---------- pata de trás ----------
    add([(688, 300, 32), (682, 340, 62), (668, 392, 84), (652, 440, 97)], [25, 39, 29, 14], "hu_R", k=12, squash=(0.82, 1, 1))  # coxa
    add([(665, 310, 55), (650, 360, 84), (646, 415, 96)], [20, 25, 11], "hu_R", k=5)
    add([(712, 315, 50), (712, 370, 80), (672, 435, 97)], [17, 22, 10], "hu_R", k=5)
    add([(654, 445, 98), (688, 476, 101), (720, 515, 104), (740, 538, 106)], [16, 20, 10, 10], "hl_R", k=7)                # canela
    add([(672, 450, 101), (710, 478, 105), (745, 528, 108)], [8, 10, 5], "hl_R", k=3)
    add([(740, 538, 106), (733, 575, 111), (722, 608, 116)], [12, 9, 11], "hm_R", k=6)
    add([(722, 608, 116), (712, 620, 117), (702, 626, 118)], [12, 15, 15], "hp_R", k=7, squash=(1.2, 1, 0.9))
    # Cintura fina e vão entre as costelas e o quadril.
    cut([(585, 385, 55), (590, 355, 48)], [24, 16], k=14, squash=(1, 1.4, 1))
    # Sulcos que separam os músculos.
    cut([(388, 345, 104), (402, 410, 110), (410, 440, 108)], [4, 4, 3], k=4)
    cut([(690, 345, 113), (676, 395, 117), (662, 420, 112)], [4, 4, 3], k=4)


def field():
    low = np.array((0.0, (CENTER - 1170) * S, -0.02))
    high = np.array((0.46, (CENTER - 100) * S, 1.18))
    count = np.round((high - low) / STEP).astype(int) + 1
    values = np.full(count, 0.05, np.float32)
    axes = [low[i] + np.arange(count[i]) * STEP for i in range(3)]

    def apply(tube, carve):
        # Primeiro o tubo inteiro, depois a fusão com o corpo: assim as emendas do tubo não engordam.
        margin = max(tube.r) * max(tube.squash) + 0.04 + tube.k
        lo = np.maximum(((tube.p.min(0) - margin - low) / STEP).astype(int), 0)
        hi = np.minimum(((tube.p.max(0) + margin - low) / STEP).astype(int) + 1, count)
        if np.any(hi <= lo):
            return
        box = tuple(slice(a, b) for a, b in zip(lo, hi))
        x, y, z = np.meshgrid(*(axes[i][box[i]].astype(np.float32) for i in range(3)), indexing="ij", sparse=True)
        d = None
        for a, b, ra, rb, _ in tube.segments():
            part = tube.distance(x, y, z, a, b, ra, rb)
            d = part if d is None else np.minimum(d, part)
        old, k = values[box], tube.k
        if carve:
            d = -d
            h = np.clip(0.5 - 0.5 * (old - d) / k, 0, 1)
            values[box] = old + (d - old) * h + k * h * (1 - h)
        else:
            h = np.clip(0.5 + 0.5 * (old - d) / k, 0, 1)
            values[box] = old + (d - old) * h - k * h * (1 - h)

    for tube in solids:
        apply(tube, False)
    for tube in holes:
        apply(tube, True)
    return values, low


def sculpt():
    describe()
    values, low = field()
    whole = np.concatenate((values[:0:-1], values), axis=0)
    grid = openvdb.FloatGrid(0.05)
    grid.copyFromArray(np.clip(whole, -0.05, 0.05).astype(np.float32))
    points, quads = grid.convertToQuads(0.0)
    points = np.asarray(points, float) * STEP + np.array((-(values.shape[0] - 1) * STEP, low[1], low[2]))
    mesh = bpy.data.meshes.new("pele")
    mesh.from_pydata(points.tolist(), [], np.asarray(quads)[:, ::-1].tolist())
    mesh.update()
    bm = bmesh.new()
    bm.from_mesh(mesh)
    if bm.calc_volume(signed=True) < 0:
        bmesh.ops.reverse_faces(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    return mesh


def skin_weights(points):
    """Peso de cada ponto da pele pela distância a cada volume, no máximo quatro ossos."""
    x, y, z = np.abs(points[:, 0]), points[:, 1], points[:, 2]
    found = {}
    for tube in solids:
        for a, b, ra, rb, bone in tube.segments():
            d = tube.distance(x, y, z, a, b, ra, rb)
            found[bone] = np.minimum(found[bone], d) if bone in found else d
    names = list(found)
    d = np.stack([found[n] for n in names])
    w = np.exp(-(d - d.min(0)) / 0.018)
    order = np.argsort(-w, axis=0)[:4]
    for i in range(len(points)):
        left = points[i, 0] < 0
        best = [(names[j], w[j, i]) for j in order[:, i] if w[j, i] > 0.03]
        total = sum(v for _, v in best)
        yield [(n[:-1] + "L" if left and n.endswith("_R") else n, v / total) for n, v in best]


# ---------- peças de quina viva ----------

parts = []  # (nome do osso, material, vértices, faces, suave)


def piece(bone, material, verts, faces, smooth=False):
    parts.append((bone, material, [Vector(v) for v in verts], faces, smooth))


def loft(bone, material, rings, smooth=False, cap=True):
    """Liga anéis com o mesmo número de pontos; um anel de um ponto só vira bico."""
    verts, starts = [], []
    for ring in rings:
        starts.append((len(verts), len(ring)))
        verts += ring
    faces = []
    for (a, n), (b, m) in zip(starts, starts[1:]):
        count = max(n, m)
        for i in range(count):
            j = (i + 1) % count
            quad = [a + i % n, a + j % n, b + j % m, b + i % m]
            faces.append([v for k, v in enumerate(quad) if v not in quad[:k]])
    if cap:
        for (a, n), flip in ((starts[0], True), (starts[-1], False)):
            if n > 2:
                face = list(range(a, a + n))
                faces.append(face[::-1] if flip else face)
    piece(bone, material, verts, faces, smooth)


def frame(way):
    way = way.normalized()
    side = way.cross(Vector((0, 0, 1)))
    if side.length < 1e-4:
        side = Vector((1, 0, 0))
    side.normalize()
    return side, side.cross(way).normalized()


def tube(bone, material, points, radii, sides=7, smooth=True, flat=1.0):
    """Cano ao longo de pontos já em metros; raio zero no fim vira ponta."""
    rings = []
    for i, (p, r) in enumerate(zip(points, radii)):
        way = points[min(i + 1, len(points) - 1)] - points[max(i - 1, 0)]
        side, up = frame(way)
        if r <= 0:
            rings.append([p])
        else:
            rings.append([p + side * math.cos(a) * r * flat + up * math.sin(a) * r for a in (k * math.tau / sides for k in range(sides))])
    loft(bone, material, rings, smooth)


def bezier(a, b, c, n=8):
    return [a.lerp(b, t).lerp(b.lerp(c, t), t) for t in (i / n for i in range(n + 1))]


def scale_plate(bone, u, v, length, width, rise, wrap, material="placa"):
    """Escama do dorso: um V com a crista no meio, a ponta de trás levantada e as bordas descendo pelos lados.

    (u, v) é o ponto do meio do dorso onde ela nasce; rise, quanto a ponta sobe acima dele.
    """
    ring = lambda du, top, half, drop, thick: [
        P(u + du, v - top - thick, 0), P(u + du, v - top + drop * 0.35, half * 0.62), P(u + du, v - top + drop, half),
        P(u + du, v - top + drop + thick * 0.7, half * 0.9), P(u + du, v - top + thick * 0.9, 0),
        P(u + du, v - top + drop + thick * 0.7, -half * 0.9), P(u + du, v - top + drop, -half), P(u + du, v - top + drop * 0.35, -half * 0.62)]
    loft(bone, material, [
        ring(-length * 0.45, -2, width * 0.62, wrap * 0.6, 4),
        ring(0, rise * 0.35, width, wrap, 7),
        ring(length * 0.40, rise * 0.70, width * 0.72, wrap * 0.75 + rise * 0.4, 6),
        [P(u + length * 0.80, v - rise, 0)],
    ])


def outline(bone, material, points, thick, side, bevel=0.55):
    """Placa a partir de um contorno (u, v, w): face de fora chanfrada sobre uma base."""
    outer = [mirror(P(*p), side) for p in points]
    out = Vector((-1 if side == "L" else 1, 0, 0.35)).normalized()
    middle = sum(outer, Vector()) / len(outer)
    rings = [
        [p - out * thick * S for p in outer],
        outer,
        [middle.lerp(p, bevel) + out * thick * S for p in outer],
    ]
    if side == "L":
        rings = [r[::-1] for r in rings]
    loft(bone, material, rings)


def surface(u, w):
    """Altura (v) da pele vista de cima em (u, w)."""
    x, y = abs(w) * S, (CENTER - u) * S
    z = np.arange(1.20, 0.30, -0.004)
    best = np.full(len(z), 9.0)
    for t in solids:
        for a, b, ra, rb, _ in t.segments():
            best = np.minimum(best, t.distance(np.full(len(z), x), np.full(len(z), y), z, a, b, ra, rb))
    inside = np.nonzero(best < 0)[0]
    return GROUND - z[inside[0]] / S if len(inside) else 300


def muscles():
    """Feixes saltados, meio enterrados, que dão o desenho de músculo esculpido."""
    for side in SIDES:
        x = -1 if side == "L" else 1
        for bone, points, r in (
                ("fu", ((372, 330, 80), (378, 378, 106), (412, 440, 108)), 0.024),
                ("fu", ((398, 332, 78), (412, 380, 108), (428, 438, 108)), 0.020),
                ("fu", ((354, 350, 74), (356, 395, 95), (398, 448, 98)), 0.018),
                ("fl", ((420, 458, 104), (392, 492, 122), (352, 570, 128)), 0.016),
                ("hu", ((668, 300, 64), (650, 362, 108), (650, 434, 108)), 0.027),
                ("hu", ((698, 300, 62), (692, 365, 114), (660, 438, 108)), 0.024),
                ("hu", ((716, 318, 60), (718, 372, 94), (670, 440, 108)), 0.018),
                ("hl", ((664, 450, 112), (700, 478, 118), (736, 530, 114)), 0.018)):
            a, b, c = (P(u, v, w * x) for u, v, w in points)
            tube(f"{bone}_{side}", "metal", bezier(a, b, c, 7), [0.004, r * 0.75, r, r, r * 0.9, r * 0.7, r * 0.45, 0.003], sides=7)
        # Costelas do pescoço.
        for a, b, c in (((340, 306, 36), (292, 284, 40), (232, 280, 32)), ((352, 340, 34), (300, 322, 36), (236, 312, 30))):
            tube("neck", "junta", bezier(P(a[0], a[1], a[2] * x), P(b[0], b[1], b[2] * x), P(c[0], c[1], c[2] * x), 6), [0.012, 0.016, 0.017, 0.017, 0.016, 0.014, 0.01], sides=6)
        # Vincos do crânio.
        for points, r in ((((70, 350, 5), (150, 300, 30), (262, 232, 30)), 0.009), (((128, 332, 28), (196, 316, 55), (262, 276, 38)), 0.011)):
            a, b, c = (P(u, v, w * x) for u, v, w in points)
            tube("head", "placa", bezier(a, b, c, 6), [0.002, r * 0.8, r, r, r, r * 0.7, 0], sides=4, smooth=False)


def head():
    def ring(u, top, crest, half, brow, bottom, lip):
        """Corte do crânio: crista no alto, testa, face e a linha dos dentes."""
        return [P(u, top, 0), P(u, crest, half * 0.55), P(u, brow, half), P(u, lip, half * 0.78),
                P(u, bottom, half * 0.42), P(u, bottom, -half * 0.42), P(u, lip, -half * 0.78), P(u, brow, -half), P(u, crest, -half * 0.55)]
    # Casco da cabeça: uma cunha lisa do focinho até a crista.
    loft("head", "osso" if False else "placa", [
        [P(52, 357, 0)],
        ring(85, 328, 335, 13, 345, 352, 350),
        ring(125, 298, 309, 27, 327, 345, 338),
        ring(170, 268, 282, 44, 307, 333, 322),
        ring(212, 242, 262, 58, 292, 318, 308),
        ring(240, 232, 255, 40, 287, 312, 302),
        ring(262, 222, 240, 20, 265, 290, 280),
        [P(292, 206, 0)],
    ])
    for side in SIDES:
        x = -1 if side == "L" else 1
        # Rebarba da face, que faz a sombra da órbita sem olho.
        outline("head", "placa", [(128, 326, 24), (175, 292, 45), (232, 268, 56), (268, 272, 52), (228, 292, 60), (200, 308, 58), (168, 318, 48)], 6, side)
        outline("head", "junta", [(178, 300, 47), (203, 286, 56), (214, 293, 59), (196, 306, 56)], 4, side, 0.5)
        outline("head", "placa", [(208, 310, 50), (240, 300, 54), (268, 318, 46), (238, 322, 44), (222, 342, 40)], 7, side)
        # Dentes de cima.
        for u, v, w, length in ((66, 358, 6, 12), (79, 358, 10, 20), (95, 356, 14, 16), (110, 352, 19, 25), (128, 347, 23, 17), (145, 342, 28, 19), (163, 336, 32, 13), (180, 330, 35, 11)):
            base = P(u, v - 4, w * x)
            tip = P(u + 3, v + length, (w - 1) * x)
            tube("head", "osso", bezier(base, base.lerp(tip, 0.5) + Vector((x * 0.012, 0.008, 0)), tip, 4), [0.014, 0.012, 0.009, 0.005, 0], sides=5, smooth=False)
    # Mandíbula de baixo.
    def jaw(u, top, middle, bottom, half):
        return [P(u, top, half * 0.72), P(u, middle, half), P(u, bottom, half * 0.45), P(u, bottom, -half * 0.45), P(u, middle, -half), P(u, top, -half * 0.72)]
    loft("jaw", "placa", [
        [P(100, 400, 0)],
        jaw(112, 388, 396, 404, 11),
        jaw(140, 382, 397, 407, 21),
        jaw(175, 362, 381, 396, 31),
        jaw(208, 328, 352, 374, 40),
        jaw(228, 316, 334, 350, 30),
    ])
    # Dentro da boca.
    tube("jaw", "boca", [P(118, 388), P(160, 372), P(205, 340), P(225, 322)], [0.012, 0.04, 0.052, 0.03], flat=1.5)
    tube("head", "boca", [P(100, 345), P(150, 338), P(195, 322), P(225, 312)], [0.01, 0.035, 0.055, 0.04], flat=1.4)
    for side in SIDES:
        x = -1 if side == "L" else 1
        for u, v, w, length in ((110, 389, 8, 22), (126, 387, 15, 15), (143, 383, 19, 26), (162, 372, 24, 15), (180, 360, 28, 13), (196, 345, 32, 10)):
            base = P(u, v + 4, w * x)
            tip = P(u - 4, v - length, (w - 1) * x)
            tube("jaw", "osso", bezier(base, base.lerp(tip, 0.5) + Vector((x * 0.01, -0.006, 0)), tip, 4), [0.013, 0.011, 0.008, 0.005, 0], sides=5, smooth=False)
    # Tendões que prendem a mandíbula.
    for side in SIDES:
        x = -1 if side == "L" else 1
        for a, b, c in (((196, 300, 44), (222, 325, 46), (212, 352, 34)), ((240, 296, 38), (246, 325, 40), (224, 345, 30))):
            tube("head", "junta", [P(a[0], a[1], a[2] * x), P(b[0], b[1], b[2] * x), P(c[0], c[1], c[2] * x)], [0.014, 0.011, 0.012], sides=6)


def dorsal():
    # (u, v do meio do dorso, comprimento, meia largura, quanto a ponta sobe, quanto a borda desce, osso)
    for u, v, length, width, rise, wrap, bone in (
            (252, 262, 40, 24, 24, 18, "neck"), (285, 262, 44, 27, 30, 19, "neck"), (322, 261, 48, 30, 36, 20, "chest"),
            (360, 256, 52, 33, 42, 21, "chest"), (400, 252, 54, 35, 44, 21, "chest"), (440, 253, 54, 35, 40, 21, "chest"),
            (480, 261, 52, 33, 36, 20, "chest"), (518, 272, 50, 30, 32, 19, "spine"), (555, 283, 48, 28, 30, 18, "spine"),
            (592, 292, 46, 27, 28, 18, "spine"), (630, 297, 46, 29, 27, 19, "hips"), (668, 298, 46, 31, 26, 20, "hips"),
            (706, 300, 46, 30, 25, 20, "hips"), (744, 305, 44, 27, 24, 19, "tail1"), (780, 308, 42, 25, 22, 19, "tail1"),
            (815, 310, 40, 23, 20, 19, "tail2"), (849, 312, 40, 22, 19, 19, "tail2"), (882, 315, 38, 20, 18, 18, "tail2"),
            (915, 318, 38, 19, 17, 18, "tail3"), (947, 320, 36, 18, 16, 18, "tail3"), (978, 322, 36, 17, 15, 18, "tail3"),
            (1009, 323, 36, 16, 15, 17, "tail4"), (1040, 324, 34, 15, 14, 17, "tail4"), (1070, 325, 34, 14, 13, 16, "tail5"),
            (1100, 326, 32, 13, 12, 15, "tail5"), (1128, 327, 30, 12, 11, 14, "tail5")):
        scale_plate(bone, u, v, length * 1.18, width * (0.74 if u < 760 else 1.15), rise, wrap * (0.75 if u < 760 else 1.25))
        # Escamas menores de cada lado, abaixo da linha verde.
        if u < 760:
            for side in SIDES:
                w = width * 1.15 + 8
                top = surface(u + 10, w) - 5
                outline(bone, "placa", [(u - 22, top + 8, w - 10), (u + 8, top - 3, w - 5), (u + 44, top - 7, w + 2), (u + 12, top + 16, w + 7)], 7, side)
    # Placas de baixo da cauda.
    for i in range(12):
        u = 765 + i * 32
        v = 352 - i * 0.6
        half = 20 - i * 1.0
        bone = f"tail{min(5, max(1, 1 + (u - 720) // 85))}"
        loft(bone, "placa", [
            [P(u - 16, v - 12, half * 0.8), P(u - 16, v - 2, 0), P(u - 16, v - 12, -half * 0.8), P(u - 16, v - 16, 0)],
            [P(u + 6, v - 8, half), P(u + 6, v + 5, 0), P(u + 6, v - 8, -half), P(u + 6, v - 14, 0)],
            [P(u + 24, v + 2, 0)],
        ])
    # Lâmina da cauda.
    def blade(u, top, mid, bottom, half):
        return [P(u, top, 0), P(u, mid, half), P(u, bottom, 0), P(u, mid, -half)]
    loft("tail5", "osso", [
        blade(1122, 324, 337, 350, 12), blade(1145, 320, 338, 352, 13), blade(1158, 326, 342, 368, 8),
        blade(1180, 326, 342, 356, 10), blade(1225, 333, 350, 366, 9), blade(1270, 351, 362, 374, 5), [P(1306, 374, 0)],
    ])


def flanks():
    for side in SIDES:
        x = -1 if side == "L" else 1
        # Linha verde do dorso: corre de cada lado, apoiada nas costas, e se junta no meio delas.
        line = [(228, 20), (262, 27), (300, 31), (340, 33), (385, 32), (430, 28), (475, 20), (520, 8), (575, 6), (620, 13), (665, 22), (705, 27), (740, 20)]
        points = [P(u, surface(u, w) + 1, w * x) for u, w in line]
        for i, (a, b) in enumerate(zip(points, points[1:])):
            u = line[i][0]
            bone = "neck" if u < 320 else "chest" if u < 500 else "spine" if u < 640 else "hips"
            tube(bone, "acido", [a, a.lerp(b, 0.5), b], [0.015, 0.016, 0.015], sides=6, flat=1.15)
        # Flanco de placas entre o dorso e as costelas.
        for u, v, w, bone in ((330, 292, 44, "chest"), (375, 286, 52, "chest"), (425, 286, 55, "chest"), (475, 292, 52, "chest"), (522, 303, 40, "spine"), (566, 312, 30, "spine")):
            outline(bone, "placa", [(u - 24, v - 12, w - 14), (u + 8, v - 14, w - 8), (u + 40, v - 2, w - 12), (u + 14, v + 8, w), (u - 18, v + 6, w - 1)], 5, side)
        # Costelas: fendas verdes no vão escuro, com os arcos de metal entre elas.
        for i in range(6):
            u = 428 + i * 22
            deep = (0, 8, 10, 6, -2, -14)[i]
            w = (53, 55, 53, 49, 42, 34)[i]
            bone = "chest" if i < 4 else "spine"
            top, middle, bottom = (u + 16, 318 - i, w - 8), (u - 6, 350, w + 3), (u + 2, 384 + deep * 0.9 - i * 3, w - 20)
            curve = lambda du, grow: bezier(P(top[0] + du, top[1], (top[2] + grow) * x), P(middle[0] + du, middle[1], (middle[2] + grow + 6) * x), P(bottom[0] + du, bottom[1], (bottom[2] + grow) * x), 7)
            tube(bone, "placa", curve(0, 0), [0.012, 0.017, 0.019, 0.020, 0.019, 0.017, 0.013, 0.008], sides=6)
            if i < 5:
                tube(bone, "acido", curve(11, -4)[1:-1], [0.007, 0.012, 0.014, 0.012, 0.009, 0.004], sides=6)
        # Costelas do peito, acesas, em diagonal.
        for i, (a, b, c) in enumerate((((338, 372, 34), (356, 377, 47), (378, 366, 52)), ((332, 392, 28), (352, 400, 44), (382, 388, 49)),
                                       ((334, 412, 22), (352, 421, 33), (378, 412, 40)))):
            points = bezier(P(a[0], a[1], a[2] * x), P(b[0], b[1], (b[2] + 8) * x), P(c[0], c[1], c[2] * x), 6)
            tube("chest", "acido", points, [0.006, 0.014, 0.019, 0.019, 0.016, 0.011, 0.005], sides=6)
            lower = [p + Vector((0, 0, -0.034)) for p in points]
            tube("chest", "placa", lower, [0.008, 0.013, 0.015, 0.015, 0.014, 0.012, 0.007], sides=6)
        # Placa do ombro, a barbatana que sobe pelas costas.
        outline("chest", "placa", [(322, 322, 55), (372, 296, 72), (442, 246, 78), (432, 292, 80), (428, 332, 82), (405, 362, 80), (385, 338, 84), (352, 342, 70)], 9, side, 0.6)
        tube("chest", "junta", [P(355, 330, 68 * x), P(405, 292, 80 * x), P(437, 255, 79 * x)], [0.011, 0.009, 0.002], sides=5, smooth=False)
        # Placa do quadril.
        outline("hips", "placa", [(636, 304, 36), (668, 290, 44), (716, 296, 42), (700, 318, 70), (668, 316, 66)], 7, side)
        # Esporões do cotovelo e do jarrete.
        for bone, points, radii in ((f"fu_{side}", ((418, 447, 96), (440, 430, 100), (468, 398, 106)), (0.022, 0.015, 0)),
                                    (f"fl_{side}", ((420, 462, 98), (438, 458, 102), (452, 438, 106)), (0.014, 0.009, 0)),
                                    (f"hm_{side}", ((742, 532, 107), (756, 528, 109), (766, 508, 111)), (0.014, 0.009, 0))):
            tube(bone, "placa", [P(u, v, w * x) for u, v, w in points], radii, sides=5, smooth=False)


def paws():
    for side in SIDES:
        x = -1 if side == "L" else 1
        # Juntas à mostra.
        for name, r in (("fl", 0.040), ("fp", 0.034), ("hl", 0.042), ("hm", 0.034), ("hp", 0.030)):
            at = JOINTS[f"{name}_{side}"]
            tube(f"{name}_{side}", "junta", [at + Vector((x * d, 0, 0)) for d in (-r, -r * 0.6, r * 0.6, r)], [r * 0.5, r, r, r * 0.5], sides=10, smooth=False)
        # Três dedos para a frente e um para trás em cada pata.
        for bone, root, center, spread in ((f"fp_{side}", (336, 606), 122, 1.0), (f"hp_{side}", (716, 615), 118, 0.95)):
            du = root[0]
            for k, reach in ((-1, 0.9), (0, 1.0), (1, 0.9)):
                w = center + k * 12 * spread
                base = P(du, root[1], w * x)
                knuckle = P(du - 24 * reach, root[1] + 6, (center + k * 30 * spread) * x)
                tip = P(du - 40 * reach, 626, (center + k * 39 * spread) * x)
                point = P(du - 48 * reach, 642, (center + k * 42 * spread) * x)
                tube(bone, "metal", bezier(base, base.lerp(knuckle, 0.5) + Vector((0, 0, 0.012)), knuckle, 3), [0.034, 0.029, 0.025, 0.028], sides=6)
                tube(bone, "junta", bezier(knuckle, knuckle.lerp(tip, 0.5) + Vector((0, 0.004, 0.022)), tip, 3), [0.028, 0.022, 0.021, 0.025], sides=6)
                tube(bone, "osso", bezier(tip, tip.lerp(point, 0.3) + Vector((0, 0.03, 0.018)), point, 5), [0.025, 0.023, 0.019, 0.014, 0.008, 0], sides=5, smooth=False)
            base = P(du + 14, root[1] + 2, (center - 8) * x)
            tube(bone, "osso", bezier(base, P(du + 34, root[1], (center - 14) * x), P(du + 40, 636, (center - 18) * x), 4), [0.018, 0.014, 0.010, 0.006, 0], sides=5, smooth=False)


def hard_parts():
    parts.clear()
    head()
    dorsal()
    flanks()
    paws()
    muscles()
    return parts
