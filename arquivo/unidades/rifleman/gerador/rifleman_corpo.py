"""O miolo escuro por baixo das placas e as mãos fechadas em volta do fuzil.

Cada volume é simples; todos se fundem num campo de distância que vira uma malha só.
As medidas são os pixels da prancha (ver rifleman_base). As mãos são feitas no espaço do fuzil.
"""
import bpy
import numpy as np
import openvdb
from mathutils import Vector

import rifleman_anima as anima
import rifleman_base as base
import rifleman_modelo as modelo

J = {k: np.array(v, float) for k, v in modelo.JOINTS.items()}


# ---------- volumes ----------

def cone(a, b, ra, rb, k=10, muscle=True):
    """Cápsula que afina de ra para rb."""
    a, b = np.array(a, float), np.array(b, float)

    def distance(p):
        way = b - a
        t = np.clip((p - a) @ way / (way @ way), 0, 1)
        return np.linalg.norm(p - a - t[..., None] * way, axis=-1) - (ra + (rb - ra) * t)
    return distance, k, muscle


def ball(center, radii, k=10, muscle=True, along=None):
    """Elipsoide; along inclina o eixo vertical (o segundo raio)."""
    center, radii = np.array(center, float), np.array(radii, float)
    turn = np.eye(3)
    if along is not None:
        y = np.array(along, float) / np.linalg.norm(along)
        x = np.cross(y, (0, 0, 1.0))
        x /= np.linalg.norm(x)
        turn = np.stack((x, y, np.cross(x, y)))

    def distance(p):
        q = (p - center) @ turn.T
        k0 = np.linalg.norm(q / radii, axis=-1)
        k1 = np.linalg.norm(q / radii ** 2, axis=-1)
        return k0 * (k0 - 1) / np.maximum(k1, 1e-9)
    return distance, k, muscle


def field(shapes, p):
    total = None
    for distance, k, _ in shapes:
        d = distance(p)
        if total is None:
            total = d
        else:
            h = np.maximum(k - np.abs(total - d), 0) / k
            total = np.minimum(total, d) - h * h * k / 4
    return total


def crease(shapes, p, wide=6):
    """1 no vinco entre dois músculos, 0 no meio de cada um."""
    d = np.sort(np.stack([f(p) for f, _, muscle in shapes if muscle]), axis=0)
    return np.clip(1 - (d[1] - d[0]) / wide, 0, 1) * (np.abs(d[0]) < 14)


def carve(shapes, low, high, step, folded):
    """Malha da superfície do campo. folded: metade esquerda espelhada."""
    axes = [np.arange(a, b + step, step) for a, b in zip(low, high)]
    values = np.empty([len(a) for a in axes], np.float32)
    for i, x in enumerate(axes[0]):
        y, f = np.meshgrid(axes[1], axes[2], indexing="ij")
        values[i] = field(shapes, np.stack((np.full_like(y, abs(x) if folded else x), y, f), -1))
    grid = openvdb.FloatGrid(100.0)
    grid.copyFromArray(np.clip(values, -100, 100))
    points, quads = grid.convertToQuads(0.0)
    return points * step + np.array(low), quads


def smoothstep(value, low, high):
    t = np.clip((value - low) / (high - low), 0, 1)
    return t * t * (3 - 2 * t)


def build(name, points, quads, groove, flex, weights, place, budget):
    """Objeto do Blender com vincos, zonas sanfonadas e pesos por osso."""
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([place(*p) for p in points], [], quads.tolist())
    mesh.attributes.new("vinco", "FLOAT", "POINT").data.foreach_set("value", groove.astype(np.float32))
    mesh.attributes.new("sanfona", "FLOAT", "POINT").data.foreach_set("value", flex.astype(np.float32))
    thing = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(thing)
    for bone, value in weights.items():
        group = thing.vertex_groups.new(name=bone)
        for i in np.nonzero(value > 0.004)[0]:
            group.add([int(i)], float(value[i]), "REPLACE")
    bpy.context.view_layer.objects.active = thing
    count = sum(len(p.vertices) - 2 for p in mesh.polygons)
    less = thing.modifiers.new("menos", "DECIMATE")
    less.ratio = min(1, budget / count)
    bpy.ops.object.modifier_apply(modifier=less.name)
    # As faces têm de olhar para fora.
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(thing.data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(thing.data)
    bm.free()
    for polygon in thing.data.polygons:
        polygon.use_smooth = True
        polygon.material_index = base.MATERIALS.index("suit")
    return thing


# ---------- corpo ----------

def figure():
    A = lambda o, t, n: J["forearm"] + np.array(modelo.OUTER) * o + np.array(modelo.ALONG) * t + np.array(modelo.FORWARD) * n
    arm = J["forearm"] - J["upper_arm"]
    shapes = [
        # Só o miolo escuro que aparece entre as placas: a forma do mecha é da armadura e das juntas.
        ball((0, 370, 262), (118, 140, 84), 1),
        ball((0, 570, 250), (68, 170, 56), 40),
        ball((0, 705, 250), (78, 66, 58), 30),
        cone((0, 290, 280), (0, 176, 300), 44, 38, 16),
        cone((70, 318, 238), J["upper_arm"], 38, 34, 16),
        cone(J["upper_arm"], J["forearm"], 34, 25, 14),
        cone(A(0, 0, 0), A(4, 255, 0), 28, 22, 14),
        cone((124, 700, 250), (184, 870, 272), 48, 46, 20),
        cone((184, 870, 272), J["shin"], 46, 32, 20),
        cone(J["shin"], (226, 1200, 232), 32, 30, 16),
        cone((226, 1200, 232), J["foot"], 30, 22, 16),
    ]
    points, quads = carve(shapes, (-400, 160, 60), (400, 1470, 430), 5, True)
    half = points * (1, 1, 1)
    half[:, 0] = np.abs(half[:, 0])
    # Zonas que dobram ganham sanfona.
    bend = np.zeros(len(half))
    for joint, size in (("forearm", 58), ("shin", 74), ("foot", 60)):
        bend = np.maximum(bend, 1 - smoothstep(np.linalg.norm(half - J[joint], axis=1), size * 0.72, size))
    bend = np.maximum(bend, (1 - smoothstep(np.abs(half[:, 1] - 232), 22, 34)) * (half[:, 0] < 62))
    return build("corpo", points, quads, crease(shapes, half, 12), bend, weights(points, half), base.P, 7000)


def weights(points, half):
    """Peso de cada osso, com passagem suave em cada junta."""
    def beyond(joint, way, size):
        way = np.array(way, float)
        return smoothstep((half - J[joint]) @ (way / np.linalg.norm(way)), -size, size)
    left = smoothstep(points[:, 0], -26, 26)
    result = {}

    def share(name, value):
        result[name] = result.get(name, 0) + value

    def sides(name, value):
        share(name + ".L", value * left)
        share(name + ".R", value * (1 - left))
    # Braço: tudo que passa do plano do ombro.
    low = half[:, 1]
    to_arm = smoothstep((half - J["upper_arm"]) @ np.array((0.93, 0.37, 0)), -62, 22) * (low < 860) * (half[:, 0] > 128)
    # Antebraço e mão ficam sempre longe do tronco; abaixo do peito, só conta quem está fora.
    border = 225 + (low - 470) * 0.2
    to_arm = np.where(low > 470, (half[:, 0] >= border) & (low < 860), to_arm)
    # O glúteo fica quase todo na bacia; senão pende quando a coxa sobe.
    behind = 75 * smoothstep(-half[:, 2], -262, -200)
    to_leg = np.where(to_arm > 0, 0, smoothstep(low + 0.25 * half[:, 0] - behind, 690, 800))
    trunk = 1 - to_arm - to_leg
    elbow = beyond("forearm", (J["forearm"] - J["upper_arm"]) / 209 + (J["hand"] - J["forearm"]) / 255, 34)
    sides("upper_arm", to_arm * (1 - elbow))
    sides("forearm", to_arm * elbow)
    knee, ankle = beyond("shin", (0.15, 1, 0), 44), beyond("foot", (0.1, 1, 0), 26)
    sides("thigh", to_leg * (1 - knee))
    sides("shin", to_leg * knee * (1 - ankle))
    sides("foot", to_leg * knee * ankle)
    # Coluna: cada vértebra entra aos poucos.
    chain = ["hips", "spine1", "spine2", "chest", "neck", "head"]
    above = [np.ones(len(half))] + [smoothstep(J[n][1] - low, -s, s) for n, s in zip(chain[1:], (46, 46, 40, 26, 22))]
    for i, name in enumerate(chain):
        share(name, trunk * above[i] * (1 - (above[i + 1] if i + 1 < len(chain) else 0)))
    total = sum(result.values())
    return {k: v / np.maximum(total, 1e-6) for k, v in result.items()}


# ---------- mãos ----------

def hand_place(s):
    """Do espaço do fuzil (u ao longo do cano, v para cima, w para a esquerda) para a mão em descanso."""
    from mathutils import Matrix
    rotation, wrist = anima.hand_target(Matrix.Identity(4), s)
    back = rotation.transposed()
    home = anima.J[f"hand.{s}"]
    return lambda u, v, w: home + back @ (Vector((w, -u, v)) / 1000 - wrist)


# Juntas dos dedos: nó, meio, ponta e extremidade, mais o raio. Indicador, médio, anelar e mínimo.
FINGERS = {
    "R": [([(264, -70, -37), (302, -68, -39), (320, -69, -20), (316, -70, 3)], 10.5),
          ([(267, -94, -38), (300, -103, -22), (296, -105, 15), (272, -105, 26)], 10.5),
          ([(262, -114, -37), (295, -123, -21), (290, -125, 15), (267, -124, 26)], 10),
          ([(253, -132, -33), (284, -142, -19), (280, -143, 12), (260, -142, 24)], 9)],
    "L": [([(547, -92, -6), (553, -80, -40), (552, -48, -38), (550, -30, -33)], 10.5),
          ([(526, -95, -11), (531, -82, -43), (531, -47, -39), (530, -30, -34)], 10.5),
          ([(505, -96, -11), (509, -83, -42), (510, -50, -39), (510, -33, -33)], 10),
          ([(486, -95, -6), (488, -83, -36), (490, -56, -37), (491, -41, -32)], 9)],
}
# Polegar: base, nó, junta e ponta.
THUMB = {"R": [(200, -78, -10), (224, -58, 6), (250, -61, 27), (278, -65, 27)], "L": [(490, -108, 42), (512, -86, 42), (536, -62, 35), (558, -46, 32)]}
# Para que lado fica o dorso.
DORSUM = {"R": (0, 0.05, -1), "L": (-0.35, -0.9, -0.35)}


def hand(s):
    wrist = np.array(anima.HANDS[s][0], float)
    out = np.array(DORSUM[s], float)
    out /= np.linalg.norm(out)
    place = hand_place(s)
    fingers, thumb = [([np.array(p, float) for p in line], r) for line, r in FINGERS[s]], [np.array(p, float) for p in THUMB[s]]
    knuckles = [line[0] for line, _ in fingers]
    shapes = [cone(wrist - (knuckles[1] - wrist) * 0.35, wrist, 23, 24, 12, False)]
    middle = sum(knuckles) / 4
    for k in knuckles:
        # Metacarpos: saem juntos do punho e abrem até os nós.
        root = wrist + (k - middle) * 0.45
        shapes.append(cone(root, k, 17, 13.5, 14, False))
    # Almofadas da palma: base do polegar e lado do mínimo.
    shapes.append(cone(wrist * 0.8 + thumb[0] * 0.2, thumb[1], 18, 14, 14))
    shapes.append(cone(wrist * 0.75 + knuckles[3] * 0.25 - out * 6, knuckles[3] - out * 5, 17, 11, 14))
    for line, r in fingers:
        for i, (a, b) in enumerate(zip(line, line[1:])):
            shapes.append(cone(a, b, r * (1.08 - 0.08 * i), r * (0.98 - 0.08 * i), 4, True))
    for i, (a, b) in enumerate(zip(thumb, thumb[1:])):
        shapes.append(cone(a, b, (15, 12.5, 11.5)[i], (12.5, 11.5, 9.5)[i], 8 if i == 0 else 4))
    every = np.array([wrist, *knuckles, *thumb, *(p for line, _ in fingers for p in line)])
    points, quads = carve(shapes, every.min(0) - 44, every.max(0) + 44, 2.4, False)
    joints = np.array([p for line, _ in fingers for p in line[1:3]] + [thumb[2]])
    bend = 1 - smoothstep(np.min(np.linalg.norm(points[:, None] - joints[None], axis=2), axis=1), 8, 13)
    thing = build("mao." + s, points, quads, crease(shapes, points), bend, {f"hand.{s}": np.ones(len(points))}, place, 5200)
    guards(s, wrist, fingers, thumb, out, place)
    return thing


def guards(s, wrist, fingers, thumb, out, place):
    """Placas da luva: dorso, nós e as duas primeiras falanges de cada dedo."""
    bone = f"hand.{s}"
    knuckles = [line[0] for line, _ in fingers]

    def slab(a, b, wide_a, wide_b, up_a, up_b, low, high, material="paint", bevel=1.6):
        """Chapa de a até b, com o topo mais estreito que a base."""
        points = []
        for at, wide, up in ((a, wide_a, up_a), (b, wide_b, up_b)):
            for sign in (-1, 1):
                points += [tuple(at + wide * sign + up * low), tuple(at + wide * sign * 0.72 + up * high)]
        # O topo encolhe também no comprimento.
        way = (b - a) / np.linalg.norm(b - a) * (high - low) * 0.45
        points = [tuple(np.array(p) + (way if i < 4 else -way) * (i % 2)) for i, p in enumerate(points)]
        return base.hull(bone, material, points, bevel, mirror=False, place=place)
    across = (knuckles[0] - knuckles[3]) / 2
    middle = (knuckles[0] + knuckles[3]) / 2
    along = middle - wrist
    normal = np.cross(along, across)
    normal /= np.linalg.norm(normal)
    if normal @ out < 0:
        normal = -normal
    slab(wrist + along * 0.16, wrist + along * 0.84, across * 0.75, across * 1.05, normal, normal, 7, 22, bevel=2.5)
    slab(wrist + along * 0.34, wrist + along * 0.62, across * 0.36, across * 0.42, normal, normal, 19, 24.5, "metal", 1.2)
    for line, r in fingers:
        a, b, c = line[0], line[1], line[2]
        for i, (p, q) in enumerate(((a, b), (b, c))):
            way = (q - p) / np.linalg.norm(q - p)
            # Para fora: o lado oposto ao que o dedo dobra.
            inner = (c - b) if i == 0 else (line[3] - c) - (b - a) * 0.4
            up = -(inner - way * (inner @ way))
            up /= np.linalg.norm(up)
            wide = np.cross(way, up) * r * 0.86
            slab(p + way * (r * 0.75), q - way * (r * 0.55), wide, wide * 0.92, up, up, r * 0.55, r * (1.42 - 0.08 * i))
        up = normal
        wide = across / np.linalg.norm(across) * r * 0.8
        way = along / np.linalg.norm(along)
        slab(a - way * 13, a + way * 7, wide, wide, up, up, r * 0.5, r * 1.5)
    a, b = thumb[1], thumb[2]
    way = (b - a) / np.linalg.norm(b - a)
    up = {"R": np.array((-0.2, 0.2, 1.0)), "L": np.array((-0.3, 0.2, 1.0))}[s]
    up = up - way * (up @ way)
    up /= np.linalg.norm(up)
    wide = np.cross(way, up) * 9
    slab(a + way * 6, b - way * 5, wide, wide * 0.9, up, up, 7, 15.5)


def make():
    """Chamado antes de juntar a armadura, porque as luvas têm placas."""
    return [figure(), hand("R"), hand("L")]
