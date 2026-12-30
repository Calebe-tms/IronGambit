"""Gera assets/personagens/bastiao/bastiao.glb: um andador de pernas invertidas, original do IronGambit.

blender --background --python tools/blender/bastiao.py

No Blender a frente é +Y e o alto é +Z (no Godot vira -Z e +Y). Medidas em metros do jogo.
As pernas são peças soltas, cada uma com a origem na própria junta; o jogo as posiciona.
"""
import os
import sys

import bmesh
from mathutils import Matrix, Vector

sys.dont_write_bytecode = True
sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import bpy
from pecas import export, marker, part, parts

# Bacia: liga as pernas e sustenta o giro do tronco.
pelvis = part("Pelvis", (0, 0, 2.0))
pelvis.prism([(0.42, -0.05, 0.22), (0.3, 0.2, 0.34), (-0.34, 0.2, 0.34), (-0.46, -0.05, 0.24), (-0.1, -0.3, 0.16), (0.2, -0.3, 0.16)], "armor", bevel=0.05)
pelvis.rod((-0.62, 0, -0.05), (0.62, 0, -0.05), 0.15, "metal", 14)
pelvis.rod((0, 0, 0.15), (0, 0, 0.3), 0.36, "metal", 20, 0.02)
pelvis.box((0, 0.42, -0.12), (0.26, 0.12, 0.3), "paint", 0.035, -0.25)

# Tronco: cunha blindada, visor, motor atrás.
torso = part("Torso", (0, 0, 2.25), pelvis)
torso.object.location = (0, 0, 0.25)
torso.prism([(0.6, 0.03, 0.34), (1.02, 0.26, 0.4), (1.12, 0.52, 0.44), (0.62, 0.66, 0.52), (-0.3, 0.6, 0.6), (-0.82, 0.35, 0.48), (-0.55, 0.03, 0.38)], "armor", bevel=0.05)
torso.prism([(1.16, 0.66, 0.4), (0.66, 1.14, 0.5), (-0.22, 1.3, 0.56), (-0.76, 1.04, 0.5), (-0.84, 0.62, 0.48), (-0.3, 0.64, 0.64), (0.64, 0.7, 0.58)], "paint", bevel=0.07)
# Visor recuado sob a testa.
torso.box((0, 1.0, 0.63), (0.66, 0.16, 0.14), "armor", 0.02)
torso.box((0, 1.085, 0.63), (0.54, 0.03, 0.05), "glow", 0.008)
for x in (-0.19, 0.19):
    torso.rod((x, 1.08, 0.27), (x, 1.16, 0.3), 0.055, "metal", 10)
    torso.rod((x, 1.15, 0.297), (x, 1.175, 0.306), 0.028, "glow", 10, 0)
# Queixo e placas laterais.
torso.box((0, 1.03, 0.18), (0.5, 0.14, 0.1), "paint", 0.025, 0.45)
for s in (-1, 1):
    torso.prism([(0.55, 0.14, 0.04), (0.78, 0.55, 0.04), (-0.35, 0.56, 0.04), (-0.55, 0.22, 0.04)], "paint", x=s * 0.6, bevel=0.02)
    for k in range(4):
        torso.box((s * 0.665, -0.2 + k * 0.17, 0.36), (0.02, 0.06, 0.24), "armor", 0.006, -0.35)
# Grelha do motor e escapamentos.
torso.box((0, -0.9, 0.62), (0.7, 0.24, 0.62), "armor", 0.05)
for k in range(5):
    torso.box((0, -1.04, 0.4 + k * 0.11), (0.56, 0.05, 0.045), "metal", 0.012, 0.4)
for s in (-1, 1):
    torso.rod((s * 0.45, -0.88, 0.5), (s * 0.48, -1.02, 1.32), 0.1, "metal", 14)
    torso.rod((s * 0.48, -1.02, 1.3), (s * 0.483, -1.04, 1.44), 0.125, "armor", 14)
# Ombreiras.
for s in (-1, 1):
    torso.rod((s * 0.55, 0.05, 0.7), (s * 0.98, 0.05, 0.7), 0.16, "metal", 14)
    torso.prism([(0.5, 0.82, 0.2), (0.34, 1.18, 0.16), (-0.36, 1.2, 0.16), (-0.54, 0.86, 0.2), (-0.4, 0.74, 0.22), (0.36, 0.74, 0.22)], "paint", x=s * 1.02, bevel=0.06)
    torso.box((s * 1.02, -0.02, 1.2), (0.2, 0.5, 0.06), "armor", 0.015)
# Lança-foguetes à esquerda e antenas à direita: a silhueta não é simétrica.
torso.box((-0.34, -0.36, 1.34), (0.16, 0.3, 0.2), "metal")
torso.box((-0.36, -0.3, 1.62), (0.62, 0.82, 0.4), "paint", 0.06, 0.09)
torso.box((-0.36, 0.11, 1.657), (0.54, 0.05, 0.32), "armor", 0.012, 0.09)
for i in range(3):
    for j in range(2):
        x, z = -0.54 + i * 0.18, 1.585 + j * 0.15
        torso.rod((x, 0.08, z), (x, 0.17, z + 0.008), 0.062, "metal", 10, 0.008)
        torso.rod((x, 0.165, z + 0.008), (x, 0.18, z + 0.009), 0.038, "armor", 10, 0)
torso.box((0.36, -0.55, 1.28), (0.26, 0.28, 0.16), "armor")
torso.rod((0.42, -0.6, 1.34), (0.46, -0.72, 2.15), 0.018, "metal", 6, 0)
torso.rod((0.3, -0.55, 1.34), (0.3, -0.6, 1.72), 0.014, "metal", 6, 0)
torso.box((0.26, 0.25, 1.3), (0.26, 0.3, 0.14), "armor", 0.04)
torso.box((0.26, 0.41, 1.3), (0.14, 0.03, 0.06), "glow", 0.008)

# Canhões duplos nos braços.
for s, tag in ((-1, "L"), (1, "R")):
    gun = part(f"Gun_{tag}", (s * 1.16, 0.08, 0.56), torso)
    gun.joint((0, 0, 0.12), 0.14, 0.24)
    gun.prism([(0.62, -0.1, 0.17), (0.5, 0.1, 0.19), (-0.34, 0.12, 0.19), (-0.5, -0.06, 0.16), (-0.32, -0.26, 0.15), (0.46, -0.26, 0.15)], "armor", bevel=0.045)
    gun.box((s * 0.17, 0.06, -0.06), (0.07, 0.66, 0.24), "paint", 0.022)
    gun.box((0, -0.14, -0.3), (0.22, 0.4, 0.14), "metal", 0.03)
    for x in (-0.09, 0.09):
        gun.rod((x, 0.55, -0.1), (x, 1.5, -0.1), 0.055, "metal", 12)
        gun.rod((x, 0.55, -0.1), (x, 0.92, -0.1), 0.082, "armor", 12)
        gun.rod((x, 1.42, -0.1), (x, 1.62, -0.1), 0.08, "armor", 10)
        gun.rod((x, 1.615, -0.1), (x, 1.63, -0.1), 0.045, "armor", 10, 0)
    gun.box((0, 1.2, -0.1), (0.3, 0.07, 0.11), "armor", 0.015)
    bmesh.ops.scale(gun.bm, vec=(1.3, 1.08, 1.3), verts=gun.bm.verts)
    marker(f"Muzzle_{tag}", (0, 1.86, -0.13), gun)

# Pernas. Coxa e canela apontam para baixo a partir da junta.
for s, tag in ((-1, "L"), (1, "R")):
    hip = (s * 0.74, 0, 1.95)
    thigh = part(f"Thigh_{tag}", hip)
    thigh.joint((0, 0, 0), 0.25, 0.34)
    thigh.prism([(0.16, -0.12, 0.13), (0.24, -0.45, 0.17), (0.13, -0.95, 0.11), (-0.13, -0.95, 0.11), (-0.2, -0.4, 0.15), (-0.13, -0.12, 0.13)], "armor", bevel=0.04)
    thigh.prism([(0.3, -0.14, 0.07), (0.36, -0.5, 0.09), (0.2, -0.86, 0.06), (-0.14, -0.7, 0.06), (-0.14, -0.2, 0.07)], "paint", x=s * 0.2, bevel=0.03)
    thigh.rod((-s * 0.1, -0.22, -0.18), (-s * 0.1, -0.2, -0.62), 0.065, "armor")
    thigh.rod((-s * 0.1, -0.2, -0.6), (-s * 0.1, -0.16, -0.96), 0.038, "metal")

    shin = part(f"Shin_{tag}", hip)
    shin.joint((0, 0, 0), 0.19, 0.42)
    shin.prism([(0.09, -0.08, 0.1), (0.1, -1.08, 0.08), (-0.1, -1.08, 0.08), (-0.13, -0.3, 0.1)], "armor", bevel=0.035)
    shin.prism([(0.14, 0.04, 0.12), (0.34, -0.22, 0.2), (0.24, -0.85, 0.16), (0.12, -0.98, 0.1), (0.08, -0.2, 0.14)], "paint", bevel=0.05)
    shin.box((0, 0.3, -0.42), (0.1, 0.04, 0.26), "armor", 0.01, -0.16)
    for x in (-0.13, 0.13):
        shin.rod((x, -0.16, -0.25), (x, -0.13, -0.98), 0.032, "metal", 8)

    foot = part(f"Foot_{tag}", hip)
    foot.joint((0, 0, 0), 0.15, 0.34)
    foot.prism([(0.13, -0.05, 0.11), (0.2, -0.36, 0.16), (-0.2, -0.36, 0.16), (-0.12, -0.05, 0.11)], "armor", bevel=0.035)
    foot.box((0, 0.0, -0.4), (0.42, 0.5, 0.14), "metal", 0.04)
    for x in (-0.19, 0.19):
        foot.prism([(0.18, -0.34, 0.1), (0.72, -0.47, 0.085), (0.82, -0.55, 0.075), (0.18, -0.55, 0.11)], "armor", x=x, bevel=0.03)
        foot.box((x, 0.42, -0.385), (0.13, 0.36, 0.05), "paint", 0.015, -0.24)
    foot.prism([(-0.2, -0.36, 0.12), (-0.56, -0.55, 0.09), (-0.2, -0.55, 0.13)], "armor", bevel=0.03)

for item in parts:
    if item.object.name.startswith(("Thigh", "Shin")):
        bmesh.ops.scale(item.bm, vec=(1.25, 1.2, 1.0), verts=item.bm.verts)
    item.finish()

# Pose de repouso, só para o arquivo abrir montado; o jogo recalcula as pernas.
for obj in bpy.data.objects:
    for tag, s in (("L", -1), ("R", 1)):
        if obj.name in (f"Shin_{tag}", f"Foot_{tag}"):
            obj.location = (s * 0.74, -0.85, 1.33) if obj.name.startswith("Shin") else (s * 0.74, -0.1, 0.55)

export("bastiao")
