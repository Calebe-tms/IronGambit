"""Ferramentas do Rifleman: peças traçadas sobre a prancha de referência, com sulcos, parafusos e luzes.

As medidas são os pixels da prancha ampliada 2x: x a partir do meio do corpo, y para baixo e f para a frente.
As três vistas estão na mesma escala, então x e y saem da vista de frente e f da vista lateral.
"""
import math
from contextlib import contextmanager

import bmesh
import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

FLOOR, MIDDLE = 1515, 250
# light, paint e dark são tons da mesma pintura; chrome é o aço polido de pistões e pinos.
MATERIALS = ["paint", "metal", "suit", "gun", "glow", "light", "dark", "chrome", "accent"]
# Ajuste aplicado a todos os pontos enquanto uma parte do corpo é montada (ver warped).
WARP = None


def P(x, y, f):
    """Pixels da prancha para o Blender: frente em -Y, alto em +Z, milésimos de pixel."""
    if WARP:
        x, y, f = WARP(x, y, f)
    return Vector((x, MIDDLE - f, FLOOR - y)) / 1000


@contextmanager
def warped(center, scale, move=(0, 0, 0)):
    """Aumenta ou encolhe em volta de um ponto tudo que for criado dentro do bloco."""
    global WARP
    WARP = lambda *p: tuple(c + (v - c) * k + m for v, c, k, m in zip(p, center, scale, move))
    try:
        yield
    finally:
        WARP = None


def direction(name):
    return {"front": Vector((0, -1, 0)), "back": Vector((0, 1, 0)), "out": Vector((1, 0, 0)),
            "in": Vector((-1, 0, 0)), "up": Vector((0, 0, 1)), "down": Vector((0, 0, -1))}[name] if isinstance(name, str) else name.normalized()


class Piece:
    """Uma peça sólida presa a um osso."""
    all = []

    def __init__(self, bm, bone, material, mirror):
        self.bone, self.material, self.mirror = bone, material, mirror
        self.mesh = bpy.data.meshes.new(bone)
        bm.normal_update()
        bm.to_mesh(self.mesh)
        bm.free()
        self.object = bpy.data.objects.new(bone, self.mesh)
        bpy.context.collection.objects.link(self.object)
        Piece.all.append(self)

    def tree(self):
        bm = bmesh.new()
        bm.from_mesh(self.mesh)
        tree = BVHTree.FromBMesh(bm)
        bm.free()
        return tree

    def cut(self, bm):
        """Tira um volume da peça."""
        mesh = bpy.data.meshes.new("corte")
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(mesh)
        bm.free()
        cutter = bpy.data.objects.new("corte", mesh)
        bpy.context.collection.objects.link(cutter)
        modifier = self.object.modifiers.new("corte", "BOOLEAN")
        modifier.operation, modifier.solver, modifier.use_self, modifier.object = "DIFFERENCE", "EXACT", True, cutter
        bpy.context.view_layer.update()
        result = bpy.data.meshes.new_from_object(self.object.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        self.object.modifiers.clear()
        if len(result.polygons) > 3:
            self.object.data = self.mesh = result
        else:
            print("corte vazio em", self.bone)
        bpy.data.objects.remove(cutter)
        return self

    def hit(self, tree, point, way):
        location, normal, _, _ = tree.ray_cast(point + way * 0.6, -way)
        return (location, normal) if location else (None, None)

    def groove(self, way, *paths, width=3.0, depth=4.5):
        """Sulco na superfície, projetado na direção dada. Cada caminho é uma lista de pontos."""
        way = direction(way)
        for path in paths:
            tree = self.tree()
            points = [P(*p) for p in path]
            dense = []
            for a, b in zip(points, points[1:]):
                steps = max(1, int((b - a).length * 1000 / 5))
                dense += [a.lerp(b, i / steps) for i in range(steps)]
            dense.append(points[-1])
            line = [self.hit(tree, p, way) for p in dense]
            line = [h for h in line if h[0]]
            # Fica só com os pontos onde o caminho dobra.
            kept = []
            for i, (at, normal) in enumerate(line):
                if 0 < i < len(line) - 1:
                    before, after = (at - kept[-1][0]), (line[i + 1][0] - at)
                    if before.length > 1e-6 and after.length > 1e-6 and before.angle(after) < 0.03:
                        continue
                kept.append((at, normal))
            if len(kept) < 2:
                print("sulco fora da peça", self.bone, path[0])
                continue
            bm = bmesh.new()
            rings = []
            for i, (at, normal) in enumerate(kept):
                before = (at - kept[max(i - 1, 0)][0]).normalized()
                after = (kept[min(i + 1, len(kept) - 1)][0] - at).normalized()
                along = (before + after).normalized()
                side = way.cross(along).normalized()
                bend = max(0.5, math.sqrt(max(0, (1 + before.dot(after)) / 2))) if before.length and after.length else 1
                half = side * (width / 2000 / bend)
                deep, high = way * (depth / 1000), way * 0.006
                end = along * 0.0005 * (-1 if i == 0 else 1 if i == len(kept) - 1 else 0)
                rings.append([bm.verts.new(at + end + v) for v in (half + high, -half + high, -half - deep, half - deep)])
            for a, b in zip(rings, rings[1:]):
                for k in range(4):
                    bm.faces.new((a[k], a[(k + 1) % 4], b[(k + 1) % 4], b[k]))
            bm.faces.new(rings[0])
            bm.faces.new(rings[-1][::-1])
            self.cut(bm)
        return self

    def frame(self, tree, point, way, up=(0, 0, 1)):
        at, normal = self.hit(tree, P(*point), direction(way))
        if at is None:
            print("ponto fora da peça", self.bone, point)
            return None
        side = Vector(up).cross(normal).normalized()
        return Matrix((side, normal.cross(side), normal)).transposed().to_4x4(), at

    def bolts(self, way, *points, radius=4.2):
        """Parafusos rentes, com fenda."""
        tree = self.tree()
        for point in points:
            frame = self.frame(tree, point, way)
            if not frame:
                continue
            turn, at = frame
            bm = bmesh.new()
            place = Matrix.Translation(at) @ turn @ Matrix.Rotation(sum(point) * 1.7, 4, "Z")
            bmesh.ops.create_cone(bm, cap_ends=True, segments=8, radius1=radius / 1000, radius2=radius * 0.72 / 1000, depth=0.003, matrix=place)
            Piece(bm, self.bone, "metal", self.mirror)
        return self

    def slot(self, way, point, width, height, depth=7, fill="glow", bar=(0.86, 0.5), up=(0, 0, 1), sink=0.55):
        """Rebaixo retangular; dentro vai uma luz, uma tampa escura ou nada."""
        frame = self.frame(self.tree(), point, way, up)
        if not frame:
            return self
        turn, at = frame

        def box(w, h, low, high):
            bm = bmesh.new()
            bmesh.ops.create_cube(bm, size=1, matrix=Matrix.Translation(at) @ turn @ Matrix.Translation((0, 0, (low + high) / 2000)) @ Matrix.Diagonal((w / 1000, h / 1000, (high - low) / 1000, 1)))
            return bm
        self.cut(box(width, height, -depth, 6))
        Piece(box(width - 0.4, height - 0.4, -depth - 1, -depth + 0.8), self.bone, "metal", self.mirror)
        if fill:
            Piece(box(width * bar[0], height * bar[1], -depth, -depth * (1 - sink)), self.bone, fill, self.mirror)
        return self

    def louvers(self, way, point, width, height, count, depth=9, up=(0, 0, 1)):
        """Grade de ventilação: rebaixo com aletas inclinadas."""
        frame = self.frame(self.tree(), point, way, up)
        if not frame:
            return self
        self.slot(way, point, width, height, depth, None, up=up)
        turn, at = frame
        for i in range(count):
            bm = bmesh.new()
            z = ((i + 0.5) / count - 0.5) * height
            place = Matrix.Translation(at) @ turn @ Matrix.Translation((0, z / 1000, -depth * 0.45 / 1000)) @ Matrix.Rotation(-0.6, 4, "X")
            bmesh.ops.create_cube(bm, size=1, matrix=place @ Matrix.Diagonal(((width - 1) / 1000, height / count * 0.42 / 1000, depth * 0.8 / 1000, 1)))
            Piece(bm, self.bone, "metal", self.mirror)
        return self


def finish(bm, bevel, flat=0.05):
    """Junta faces no mesmo plano e chanfra as quinas vivas."""
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.dissolve_limit(bm, angle_limit=flat, verts=bm.verts, edges=bm.edges)
    if bevel:
        edges = [e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0) > 0.11]
        bmesh.ops.bevel(bm, geom=edges, offset=bevel * 1.5 / 1000, segments=2, affect="EDGES", offset_type="OFFSET", profile=0.5, clamp_overlap=True)
    return bm


def ball_directions():
    """Direções de uma esfera de 42 pontos."""
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1)
    result = [v.co.normalized() for v in bm.verts]
    bm.free()
    return result


SPHERE = ball_directions()
ROUND = 1.25  # raio da quina para cada unidade de bevel


def rounded(points, radius):
    """Arredonda o volume por igual: encolhe os pontos e passa uma esfera em volta deles."""
    low = Vector([min(p[i] for p in points) for i in range(3)])
    high = Vector([max(p[i] for p in points) for i in range(3)])
    middle, half = (low + high) / 2, (high - low) / 2
    radius = min(radius, min(half) * 0.5)
    inner = [Vector([middle[i] + (p[i] - middle[i]) * (1 - radius / half[i]) for i in range(3)]) for p in points]
    bm = bmesh.new()
    bmesh.ops.convex_hull(bm, input=[bm.verts.new(p) for p in inner])
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    # Pontos quase no meio de uma face não criam quina.
    bmesh.ops.dissolve_limit(bm, angle_limit=0.06, verts=bm.verts, edges=bm.edges)
    corners = [v.co.copy() for v in bm.verts]
    bm.free()
    return [c + d * radius for c in corners for d in SPHERE]


def hull(bone, material, points, bevel=3.0, mirror=True, both=False, place=P):
    """Menor volume convexo com os pontos. both repete os pontos do outro lado do corpo."""
    points = [place(*p) for p in points]
    if both:
        points += [Vector((-p.x, p.y, p.z)) for p in points]
    if bevel >= 1.5:
        points = rounded(points, bevel * ROUND / 1000)
        bevel = 0
    bm = bmesh.new()
    verts = [bm.verts.new(p) for p in points]
    result = bmesh.ops.convex_hull(bm, input=verts)
    extra = {v for v in result["geom_interior"] + result["geom_unused"] if isinstance(v, bmesh.types.BMVert) and v.is_valid}
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v in extra or not v.link_faces], context="VERTS")
    return Piece(finish(bm, bevel), bone, material, mirror and not both)


def plate(bone, material, outline, low, high, bevel=3.0, mirror=True, inset=0, place=None, axis="x"):
    """Contorno qualquer esticado. axis x: contorno (f, y) entre dois x; axis f: contorno (x, y) entre dois f."""
    place = place or ((lambda a, y, d: P(d, y, a)) if axis == "x" else (lambda a, y, d: P(a, y, d)))
    bm = bmesh.new()
    a = [bm.verts.new(place(u, v, low)) for u, v in outline]
    b = [bm.verts.new(place(u, v, high)) for u, v in outline]
    n = len(outline)
    bm.faces.new(a)
    top = bm.faces.new(b[::-1])
    for i in range(n):
        bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
    if inset:
        # Encolhe a face de cima: vira uma chapa com a borda larga inclinada.
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        before = {v: v.co.copy() for v in b}
        ring = [before[v] for v in b]
        normal = top.normal.copy()
        for i, v in enumerate(b):
            p, c, q = ring[i - 1], ring[i], ring[(i + 1) % n]
            e1, e2 = (c - p).normalized(), (q - c).normalized()
            s1, s2 = normal.cross(e1), normal.cross(e2)
            middle = sum(ring, Vector()) / n
            if s1.dot(middle - c) + s2.dot(middle - c) < 0:
                s1, s2 = -s1, -s2
            v.co = c + (s1 + s2) / max(0.4, 1 + s1.dot(s2)) * (inset / 1000)
    return Piece(finish(bm, bevel, 0.01), bone, material, mirror)


def rod(bone, material, a, b, radius, end=None, sides=16, mirror=True, bevel=1.5, place=P):
    """Cilindro ou cone entre dois pontos."""
    a, b = place(*a), place(*b)
    way = b - a
    bm = bmesh.new()
    turn = way.to_track_quat("Z", "Y").to_matrix().to_4x4()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=sides, radius1=radius / 1000, radius2=(radius if end is None else end) / 1000,
                          depth=way.length, matrix=Matrix.Translation((a + b) / 2) @ turn)
    if bevel:
        caps = [e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0) > 0.9]
        bmesh.ops.bevel(bm, geom=caps, offset=bevel / 1000, segments=2, affect="EDGES", profile=0.5, clamp_overlap=True)
    return Piece(bm, bone, material, mirror)


def joint(bone, center, axis, radius, half, mirror=True, place=P):
    """Junta redonda como a da prancha: tambor, aro, disco e fenda."""
    c, w = Vector(center), Vector(axis)
    rod(bone, "metal", c - w * half, c + w * half, radius, sides=24, bevel=3, mirror=mirror, place=place)
    for s in (-1, 1):
        rod(bone, "metal", c + w * s * (half - 2), c + w * s * (half + 6), radius * 0.8, radius * 0.76, sides=24, mirror=mirror, place=place)
        cap = rod(bone, "metal", c + w * s * (half + 4), c + w * s * (half + 10), radius * 0.56, radius * 0.5, sides=20, mirror=mirror, place=place)
        # Fenda do pino.
        at = place(*(c + w * s * (half + 10)))
        way = (place(*(c + w * s)) - place(*c)).normalized()
        turn = way.to_track_quat("Z", "Y").to_matrix().to_4x4()
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1, matrix=Matrix.Translation(at) @ turn @ Matrix.Rotation(0.7, 4, "Z") @ Matrix.Diagonal((radius * 0.9 / 1000, 0.004, 0.006, 1)))
        cap.cut(bm)


def cable(bone, points, radius=6, material="suit", mirror=True, ribs=False, place=P):
    """Mangueira lisa ou sanfonada passando pelos pontos."""
    line = [place(*p) for p in points]
    steps = 7
    path = []
    for i in range(len(line) - 1):
        a, b, c, d = line[max(i - 1, 0)], line[i], line[i + 1], line[min(i + 2, len(line) - 1)]
        for s in range(steps):
            t = s / steps
            path.append(0.5 * ((2 * b) + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    path.append(line[-1])
    bm = bmesh.new()
    rings, side = [], None
    for i, at in enumerate(path):
        along = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
        side = (side - along * side.dot(along)).normalized() if side else along.orthogonal().normalized()
        up = along.cross(side)
        r = radius / 1000 * (0.82 if ribs and i % 2 else 1)
        rings.append([bm.verts.new(at + (side * math.cos(k * math.tau / 8) + up * math.sin(k * math.tau / 8)) * r) for k in range(8)])
    for a, b in zip(rings, rings[1:]):
        for k in range(8):
            bm.faces.new((a[k], a[(k + 1) % 8], b[(k + 1) % 8], b[k]))
    bm.faces.new(rings[0][::-1])
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return Piece(bm, bone, material, mirror)


def shares(bone, z):
    """Peso de cada osso. "chest|spine2|hips" reparte pela altura, para a peça dobrar com a coluna."""
    names = bone.split("|")
    if len(names) == 1:
        return [(bone, 1.0)]
    y = FLOOR - z * 1000
    heights = [SPINE[n] for n in names]
    if y <= heights[0]:
        return [(names[0], 1.0)]
    for (a, ya), (b, yb) in zip(zip(names, heights), zip(names[1:], heights[1:])):
        if y <= yb:
            t = (y - ya) / (yb - ya)
            return [(a, 1 - t), (b, t)]
    return [(names[-1], 1.0)]


# Altura em que cada osso da coluna manda sozinho.
SPINE = {"head": 170, "neck": 215, "chest": 440, "spine2": 520, "spine1": 590, "hips": 660}


def join(name):
    """Espelha o que falta e junta tudo em uma malha com um grupo de vértices por osso."""
    bm = bmesh.new()
    groups = []
    layer = bm.verts.layers.deform.verify()
    tone = bm.faces.layers.float.new("tom")
    for number, piece in enumerate(Piece.all):
        for flip in ([False, True] if piece.mirror else [False]):
            bone = piece.bone.replace(".L", ".R") if flip else piece.bone
            for each in bone.split("|"):
                if each not in groups:
                    groups.append(each)
            part = bmesh.new()
            part.from_mesh(piece.mesh)
            for old in list(part.verts.layers.deform):
                part.verts.layers.deform.remove(old)
            if flip:
                bmesh.ops.scale(part, vec=(-1, 1, 1), verts=part.verts)
                bmesh.ops.reverse_faces(part, faces=part.faces)
            shade = part.faces.layers.float.get("tom") or part.faces.layers.float.new("tom")
            weights = part.verts.layers.deform.verify()
            for v in part.verts:
                for each, share in shares(bone, v.co.z):
                    v[weights][groups.index(each)] = share
            for f in part.faces:
                f.material_index = MATERIALS.index(piece.material)
                f.smooth = True
                f[shade] = (number * 0.618034) % 1
            temp = bpy.data.meshes.new("temp")
            part.to_mesh(temp)
            part.free()
            bm.from_mesh(temp)
            bpy.data.meshes.remove(temp)
    mesh = bpy.data.meshes.new(name)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    bm.to_mesh(mesh)
    bm.free()
    thing = bpy.data.objects.new(name, mesh)
    for bone in groups:
        thing.vertex_groups.new(name=bone)
    for piece in Piece.all:
        bpy.data.objects.remove(piece.object)
    Piece.all.clear()
    bpy.context.collection.objects.link(thing)
    return thing
