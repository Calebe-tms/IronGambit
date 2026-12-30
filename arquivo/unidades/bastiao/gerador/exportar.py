"""Leva o bastiao.blend editado à mão para o jogo.

blender --background tools/blender/bastiao.blend --python tools/blender/exportar.py
"""
import os

import bpy

root = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
bpy.ops.export_scene.gltf(
    filepath=os.path.join(root, "assets", "personagens", "bastiao", "bastiao.glb"),
    export_format="GLB", export_vertex_color="ACTIVE", export_all_vertex_colors=False, export_materials="EXPORT")
