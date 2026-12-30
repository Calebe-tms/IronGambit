"""Peças comuns aos modelos gerados por script."""
import os

import bmesh
import bpy
from mathutils import Matrix, Vector

# Os nomes dos materiais dizem ao jogo como pintar cada superfície.
MATERIALS = {
    "paint": (0.05, 0.2, 0.7),
    "armor": (0.12, 0.13, 0.14),
    "metal": (0.35, 0.35, 0.36),
    "glow": (1.0, 0.6, 0.2),
    "trim": (0.8, 0.55, 0.12),
    "team": (0.1, 0.3, 0.9),
}
bpy.ops.wm.read_factory_settings(use_empty=True)
materials = []
for name, color in MATERIALS.items():
    material = bpy.data.materials.new(name)
    material.diffuse_color = (*color, 1)
    materials.append(material)
SLOT = {name: i for i, name in enumerate(MATERIALS)}


class Part:
    """Um nó do modelo, feito de várias peças chanfradas."""

    def __init__(self, name, at=(0, 0, 0), parent=None):
        self.bm = bmesh.new()
        self.bm.loops.layers.float_color.new("Col")
        self.mesh = bpy.data.meshes.new(name)
        self.object = bpy.data.objects.new(name, self.mesh)
        self.object.location = at
        if parent:
            self.object.parent = parent.object
        bpy.context.collection.objects.link(self.object)

    def add(self, piece, material, bevel):
        """Chanfra a peça e marca o chanfro no canal vermelho, onde a tinta gasta."""
        bmesh.ops.recalc_face_normals(piece, faces=piece.faces)
        layer = piece.loops.layers.float_color.new("Col")
        edges = []
        if bevel:
            edges = [e for e in piece.edges if len(e.link_faces) == 2 and e.calc_face_angle(0) > 0.6]
        chamfer = set()
        if edges:
            piece.normal_update()
            flat = [f.normal.copy() for f in piece.faces]
            bmesh.ops.bevel(piece, geom=edges, offset=bevel, segments=1, affect="EDGES",
                                     offset_type="OFFSET", profile=0.5, clamp_overlap=True)
            # Chanfro é a face virada para onde nenhuma face original olhava.
            piece.normal_update()
            chamfer = {f for f in piece.faces if all(f.normal.dot(n) < 0.97 for n in flat)}
        for face in piece.faces:
            face.material_index = SLOT[material]
            for loop in face.loops:
                loop[layer] = (1.0 if face in chamfer else 0.0, 0, 0, 1)
        temp = bpy.data.meshes.new("temp")
        piece.to_mesh(temp)
        self.bm.from_mesh(temp)
        bpy.data.meshes.remove(temp)
        piece.free()

    def prism(self, profile, material, x=0.0, bevel=0.035):
        """Perfil lateral [(y, z, meia largura)] esticado em X; a largura pode mudar a cada ponto."""
        piece = bmesh.new()
        left = [piece.verts.new((x - w, y, z)) for y, z, w in profile]
        right = [piece.verts.new((x + w, y, z)) for y, z, w in profile]
        piece.faces.new(left)
        piece.faces.new(right)
        for i in range(len(profile)):
            j = (i + 1) % len(profile)
            piece.faces.new((left[i], left[j], right[j], right[i]))
        self.add(piece, material, bevel)

    def box(self, center, size, material, bevel=0.03, tilt=0.0):
        piece = bmesh.new()
        matrix = Matrix.Translation(center) @ Matrix.Rotation(tilt, 4, "X") @ Matrix.Diagonal((*size, 1))
        bmesh.ops.create_cube(piece, size=1, matrix=matrix)
        self.add(piece, material, bevel)

    def rod(self, start, end, radius, material, sides=12, bevel=0.015, tip=None):
        start, end = Vector(start), Vector(end)
        axis = end - start
        matrix = Matrix.Translation((start + end) / 2) @ axis.to_track_quat("Z", "Y").to_matrix().to_4x4()
        piece = bmesh.new()
        bmesh.ops.create_cone(piece, cap_ends=True, segments=sides, radius1=radius,
                              radius2=radius if tip is None else tip, depth=axis.length, matrix=matrix)
        self.add(piece, material, bevel)

    def joint(self, center, radius, width):
        """Tambor de junta, deitado no eixo X, com tampa e parafusos."""
        c = Vector(center)
        side = Vector((width / 2, 0, 0))
        self.rod(c - side, c + side, radius, "armor", 16, 0.025)
        for s in (-1, 1):
            self.rod(c + side * s, c + side * s * 1.25, radius * 0.55, "metal", 12)
            for k in range(6):
                offset = Matrix.Rotation(k * 1.0472, 3, "X") @ Vector((0, radius * 0.76, 0))
                self.rod(c + side * s + offset, c + side * s * 1.14 + offset, radius * 0.09, "metal", 6, 0)

    def finish(self):
        self.bm.to_mesh(self.mesh)
        self.bm.free()
        self.mesh.color_attributes.active_color_index = 0
        self.mesh.color_attributes.render_color_index = 0
        for material in materials:
            self.mesh.materials.append(material)


def marker(name, at, parent):
    empty = bpy.data.objects.new(name, None)
    empty.location = at
    empty.parent = parent.object
    bpy.context.collection.objects.link(empty)


parts = []


def part(*args, **kwargs):
    parts.append(Part(*args, **kwargs))
    return parts[-1]


def export(name):
    root = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
    bpy.ops.export_scene.gltf(
        filepath=os.path.join(root, "assets", "personagens", name, name + ".glb"),
        export_format="GLB", export_vertex_color="ACTIVE", export_all_vertex_colors=False, export_materials="EXPORT")
    print("TRIANGULOS", sum(len(p.vertices) - 2 for o in bpy.data.objects if o.type == "MESH" for p in o.data.polygons))
