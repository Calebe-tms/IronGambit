"""Vistas de conferência do Corredor, nos mesmos ângulos das imagens de referência."""
import math

import bpy
from mathutils import Vector

import corredor_corpo as corpo

# nome: (direção da câmera, largura do quadro em metros, resolução)
VIEWS = {
    # Na vista de lado e na de cima, um pixel da imagem vale um pixel da referência.
    "lado": ((-1, 0, 0), 1344 * corpo.S, (1344, 756)),
    "cima": ((0, 0, 1), 1344 * corpo.S, (1344, 756)),
    "frente": ((0, 1, 0), 1.7, (864, 1000)),
    "costas": ((0, -1, 0), 1.7, (864, 1000)),
    "tres_quartos": ((-0.72, 0.65, 0.28), 2.9, (1152, 864)),
}


def render(rig, folder, poses):
    scene = bpy.context.scene
    camera = bpy.data.objects.new("c", bpy.data.cameras.new("c"))
    scene.collection.objects.link(camera)
    scene.camera = camera
    camera.data.type = "ORTHO"
    scene.render.engine = "BLENDER_EEVEE"
    scene.view_settings.view_transform = "Standard"
    world = bpy.data.worlds.new("w")
    world.use_nodes = True
    back = world.node_tree.nodes["Background"]
    back.inputs["Color"].default_value = (0.62, 0.64, 0.66, 1)
    back.inputs["Strength"].default_value = 0.9
    scene.world = world
    for angle, energy in (((50, 0, -40), 2.6), ((60, 0, 120), 1.4), ((-40, 0, 180), 0.6)):
        sun = bpy.data.objects.new("sol", bpy.data.lights.new("sol", "SUN"))
        sun.data.energy = energy
        sun.rotation_euler = [math.radians(a) for a in angle]
        scene.collection.objects.link(sun)

    def shot(name, view, width, resolution):
        direction = Vector(view).normalized()
        # Lado: pixel 0 da referência em u = 0 e o chão em v = 640.
        middle = Vector((0, (corpo.CENTER - 672) * corpo.S, (corpo.GROUND - 378) * corpo.S))
        if view[0] == 0 and view[2] == 0:
            middle = Vector((0, 0, 0.62))
        elif view[2] == 1:
            middle.z = 0
        camera.location = middle + direction * 6
        camera.rotation_euler = (-direction).to_track_quat("-Z", "Y").to_euler()
        if view == (0, 0, 1):
            camera.rotation_euler = (0, 0, math.radians(-90))  # cabeça para a esquerda, como na referência
        camera.data.ortho_scale = width
        scene.render.resolution_x, scene.render.resolution_y = resolution
        scene.render.filepath = f"{folder}/{name}.png"
        bpy.ops.render.render(write_still=True)

    rig.data.pose_position = "REST"
    for name, (view, width, resolution) in VIEWS.items():
        shot(name, view, width, resolution)
    if not poses:
        return
    rig.data.pose_position = "POSE"
    for track_name, frames in (("Run", (0, 4, 9, 13)), ("Attack", (3, 5, 8, 12)), ("Idle", (15,))):
        for track in rig.animation_data.nla_tracks:
            track.mute = track.name != track_name
        for frame in frames:
            scene.frame_set(frame)
            shot(f"{track_name}_{frame:02d}", (-1, 0.25, 0.12), 3.7, (900, 500))
