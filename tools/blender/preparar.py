"""Cria bastiao.blend, para editar o modelo à mão, a partir do .glb que o jogo usa.

blender --background --python tools/blender/preparar.py

Não sobrescreve um .blend que já existe.
"""
import os
import sys

import bpy

here = os.path.dirname(os.path.abspath(__file__))
blend = os.path.join(here, "bastiao.blend")
if os.path.exists(blend):
    sys.exit("bastiao.blend já existe; apague antes se quiser recriar.")

bpy.ops.wm.read_factory_settings()
for obj in list(bpy.data.objects):
    bpy.data.objects.remove(obj)
for data in (bpy.data.meshes, bpy.data.materials):
    for item in list(data):
        data.remove(item)
bpy.ops.import_scene.gltf(filepath=os.path.join(here, "..", "..", "assets", "personagens", "bastiao", "bastiao.glb"))

# Cores parecidas com as do time azul; a pintura final é feita pelo jogo.
colors = {"paint": (0.03, 0.16, 0.65), "armor": (0.05, 0.055, 0.065), "metal": (0.22, 0.21, 0.2), "glow": (1.0, 0.45, 0.06)}
for material in bpy.data.materials:
    material.diffuse_color = (*colors.get(material.name, (0.5, 0.5, 0.5)), 1)
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type == "VIEW_3D":
            area.spaces.active.shading.type = "SOLID"
            area.spaces.active.shading.color_type = "MATERIAL"
            area.spaces.active.region_3d.view_location = (0, 0, 2)
            area.spaces.active.region_3d.view_distance = 10
bpy.ops.wm.save_as_mainfile(filepath=blend)
