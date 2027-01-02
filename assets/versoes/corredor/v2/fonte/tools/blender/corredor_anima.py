"""Esqueleto e animações do Corredor: parado, galope e bote.

Todos os ossos têm descanso sem rotação: a pose de cada um é só o giro em relação ao modelo. O pé manda
na perna: primeiro se define onde cada pata pisa; ombro, cotovelo, joelho e jarrete são calculados.
"""
import math

import bpy
from mathutils import Matrix, Vector

SIDES = ("R", "L")

# Juntas medidas na malha (frente em +Y, direita em +X, metros). A direita é descrita; a esquerda é o espelho.
PARENTS, J = {}, {"root": Vector()}


def joint(name, parent, x, y, z):
    PARENTS[name], J[name] = parent, Vector((x, y, z))


joint("hips", "root", 0, 0.00, 0.76)
joint("spine", "hips", 0, 0.38, 0.79)
joint("chest", "spine", 0, 0.64, 0.76)
joint("neck", "chest", 0, 0.93, 0.78)
joint("head", "neck", 0, 1.14, 0.81)
joint("jaw", "head", 0, 1.19, 0.76)
for _i, _y in enumerate((-0.18, -0.44, -0.70, -0.96, -1.22)):
    joint(f"tail{_i + 1}", "hips" if _i == 0 else f"tail{_i}", 0, _y, 0.74)
for _s, _x in (("R", 1), ("L", -1)):
    joint(f"fu_{_s}", "chest", 0.19 * _x, 0.74, 0.74)
    joint(f"fl_{_s}", f"fu_{_s}", 0.23 * _x, 0.62, 0.46)
    joint(f"fp_{_s}", f"fl_{_s}", 0.21 * _x, 0.72, 0.15)
    joint(f"hu_{_s}", "hips", 0.15 * _x, 0.00, 0.73)
    joint(f"hl_{_s}", f"hu_{_s}", 0.23 * _x, 0.05, 0.46)
    joint(f"hm_{_s}", f"hl_{_s}", 0.21 * _x, -0.26, 0.26)
    joint(f"hp_{_s}", f"hm_{_s}", 0.21 * _x, -0.18, 0.08)

FPS = 30
RUN_FRAMES, RUN_SPEED = 18, 3.8   # 0,6 s por ciclo, na velocidade em que a pata apoiada não desliza
DUTY = 0.24                       # parte do ciclo em que a pata fica no chão
PHASE = {"hp_R": 0.0, "hp_L": 0.1, "fp_R": 0.46, "fp_L": 0.56}


def armature():
    data = bpy.data.armatures.new("esqueleto")
    rig = bpy.data.objects.new("esqueleto", data)
    bpy.context.scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    for name in ["root", *PARENTS]:
        bone = data.edit_bones.new(name)
        bone.head = J[name]
        bone.tail = J[name] + Vector((0, 0.06, 0))
        bone.roll = 0
    for name, parent in PARENTS.items():
        data.edit_bones[name].parent = data.edit_bones[parent]
    bpy.ops.object.mode_set(mode="OBJECT")
    for bone in rig.pose.bones:
        bone.rotation_mode = "QUATERNION"
    return rig


def turn(x=0, y=0, z=0):
    """Graus: x positivo levanta a frente, y tomba para a direita, z vira para a esquerda."""
    return Matrix.Rotation(math.radians(z), 3, "Z") @ Matrix.Rotation(math.radians(y), 3, "Y") @ Matrix.Rotation(math.radians(x), 3, "X")


def smooth(a, b, x):
    t = min(1.0, max(0.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def keys(t, points):
    """Interpola uma lista de (tempo, valor) com partida e chegada suaves."""
    for (t0, v0), (t1, v1) in zip(points, points[1:]):
        if t <= t1:
            return v0 + (v1 - v0) * smooth(t0, t1, t)
    return points[-1][1]


def basis(a, b):
    a = a.normalized()
    b = (b - a * b.dot(a)).normalized()
    return Matrix((a, b, a.cross(b))).transposed()


def two_bones(start, goal, a, b, c):
    """Giros dos ossos a->b e b->c para o fim ficar em goal; a junta dobra para o mesmo lado do descanso."""
    first, second = J[b] - J[a], J[c] - J[b]
    rest_way = (J[c] - J[a]).normalized()
    pole = first - rest_way * first.dot(rest_way)
    reach = goal - start
    length = max(abs(first.length - second.length) + 0.01, min(reach.length, (first.length + second.length) * 0.998))
    way = reach.normalized()
    cosine = max(-1, min(1, (first.length ** 2 + length ** 2 - second.length ** 2) / (2 * first.length * length)))
    out = (pole - way * pole.dot(way)).normalized()
    middle = start + (way * cosine + out * math.sqrt(1 - cosine * cosine)) * first.length
    end = start + way * length
    rest_hinge = first.cross(second).normalized()
    hinge = (middle - start).cross(end - middle).normalized()
    return (basis(middle - start, hinge) @ basis(first, rest_hinge).transposed(),
            basis(end - middle, hinge) @ basis(second, rest_hinge).transposed())


class Pose:
    def __init__(self, offset=(0, 0, 0), hips=0, spine=0, chest=0, neck=0, head=0, jaw=0, yaw=0, neck_yaw=0, tail=None):
        self.R, self.at = {"root": Matrix.Identity(3)}, {"root": Vector()}
        self.at["hips"], self.R["hips"] = J["hips"] + Vector(offset), turn(x=hips)
        self.place("spine", turn(x=spine))
        self.place("chest", turn(x=chest, z=yaw))
        self.place("neck", turn(x=neck, z=neck_yaw * 0.5))
        self.place("head", turn(x=head, z=neck_yaw))
        self.place("jaw", self.R["head"] @ turn(x=jaw))
        for i, (up, side) in enumerate(tail or [(0, 0)] * 5):
            self.place(f"tail{i + 1}", turn(x=-up, z=side))

    def place(self, name, rotation):
        parent = PARENTS[name]
        self.at[name] = self.at[parent] + self.R[parent] @ (J[name] - J[parent])
        self.R[name] = rotation

    def start(self, name):
        parent = PARENTS[name]
        return self.at[parent] + self.R[parent] @ (J[name] - J[parent])

    def front(self, s, move=(0, 0, 0), paw=0):
        """Pata da frente: move é o quanto ela sai do lugar de descanso; paw, o giro da pata."""
        target = J[f"fp_{s}"] + Vector(move)
        upper, lower = two_bones(self.start(f"fu_{s}"), target, f"fu_{s}", f"fl_{s}", f"fp_{s}")
        self.place(f"fu_{s}", upper)
        self.place(f"fl_{s}", lower)
        self.place(f"fp_{s}", turn(x=paw))

    def hind(self, s, move=(0, 0, 0), paw=0, shank=0):
        """Pata de trás: shank gira o osso entre o jarrete e a pata."""
        target = J[f"hp_{s}"] + Vector(move)
        lean = turn(x=shank)
        hock = target - lean @ (J[f"hp_{s}"] - J[f"hm_{s}"])
        upper, lower = two_bones(self.start(f"hu_{s}"), hock, f"hu_{s}", f"hl_{s}", f"hm_{s}")
        self.place(f"hu_{s}", upper)
        self.place(f"hl_{s}", lower)
        self.place(f"hm_{s}", lean)
        self.place(f"hp_{s}", turn(x=paw))


def idle(i, count):
    t = i / count * math.tau
    wave = lambda lag, turns=1: math.sin(t * turns - lag)
    pose = Pose((0, 0.008 * wave(1.0), -0.02 + 0.010 * wave(0)), hips=0.6 * wave(0.5), spine=1.0 * wave(0.9), chest=1.4 * wave(1.3),
                neck=2.0 * wave(2.0), head=-1.5 * wave(2.6, 2), jaw=2 + 4 * wave(0.3, 2), neck_yaw=13 * wave(0.8),
                tail=[(1.5 * wave(0.6 * k, 2), (4 + k) * wave(0.7 * k)) for k in range(5)])
    for s in SIDES:
        pose.front(s)
        pose.hind(s)
    return pose


def step(phase, reach):
    """Onde a pata está no ciclo: (avanço, altura, giro)."""
    if phase < DUTY:
        return reach * (0.5 - phase / DUTY), 0.0, 0.0
    k = (phase - DUTY) / (1 - DUTY)
    return reach * (smooth(0, 1, k) - 0.5), 0.20 * math.sin(math.pi * k ** 0.8), -55 * math.sin(math.pi * k ** 0.65)


def run(i):
    p = i / RUN_FRAMES
    t = p * math.tau
    reach = RUN_SPEED * (RUN_FRAMES / FPS) * DUTY
    # As traseiras empurram juntas, o corpo estica no ar e as dianteiras aterrissam.
    flex = math.cos(t - 0.5)
    lift = 0.045 * math.cos(2 * t - 2.6)
    pose = Pose((0, 0.03 * math.sin(t), -0.07 + lift), hips=5 * flex, spine=1 * flex, chest=-6 * flex, neck=3 * flex - 4, head=2.5 * flex + 3, jaw=-3 + 3 * math.sin(t),
                tail=[(5 + 4 * math.sin(t - 0.8 * k), 3 * math.sin(t - 1.1 * k)) for k in range(5)])
    for s in SIDES:
        y, z, roll = step((p - PHASE[f"fp_{s}"]) % 1, reach)
        pose.front(s, (0, y, z), roll)
        y, z, roll = step((p - PHASE[f"hp_{s}"]) % 1, reach)
        pose.hind(s, (0, y, z), roll, -y * 35)
    return pose


def attack(t):
    """Encolhe, dá o bote com a mandíbula aberta, fecha com força e volta; a garra direita desce junto."""
    forward = keys(t, [(0, 0), (0.10, -0.08), (0.24, 0.20), (0.42, 0.17), (0.8, 0)])
    down = keys(t, [(0, 0), (0.10, -0.09), (0.24, -0.05), (0.45, -0.07), (0.8, 0)])
    neck = keys(t, [(0, 0), (0.10, 12), (0.24, -10), (0.34, -6), (0.42, -13), (0.8, 0)])
    head = keys(t, [(0, 0), (0.10, 10), (0.24, 8), (0.34, -8), (0.40, 4), (0.8, 0)])
    jaw = keys(t, [(0, 0), (0.12, -30), (0.24, -36), (0.33, 12), (0.5, 10), (0.8, 0)])
    shake = 14 * math.sin((t - 0.33) * 42) * smooth(0.33, 0.37, t) * (1 - smooth(0.45, 0.55, t))
    pose = Pose((0, forward, down), hips=keys(t, [(0, 0), (0.10, 5), (0.24, -4), (0.8, 0)]), chest=keys(t, [(0, 0), (0.10, 7), (0.26, -8), (0.8, 0)]),
                neck=neck, head=head, jaw=jaw, neck_yaw=shake,
                tail=[(keys(t, [(0, 0), (0.15, 6), (0.3, -3), (0.8, 0)]), 5 * k * math.sin(t * 9) * math.sin(math.pi * t / 0.8)) for k in range(5)])
    claw_y = keys(t, [(0, 0), (0.10, 0.05), (0.18, 0.24), (0.28, 0.26), (0.5, 0.20), (0.8, 0)])
    claw_z = keys(t, [(0, 0), (0.10, 0.18), (0.18, 0.40), (0.28, 0.0), (0.5, 0.0), (0.68, 0.07), (0.8, 0)])
    claw_roll = keys(t, [(0, 0), (0.18, 45), (0.28, -20), (0.4, 0), (0.8, 0)])
    pose.front("R", (0, claw_y, claw_z), claw_roll)
    pose.front("L")
    for s in SIDES:
        pose.hind(s, shank=keys(t, [(0, 0), (0.24, 10), (0.8, 0)]))
    return pose


def record(rig, name, poses):
    action = bpy.data.actions.new(name)
    rig.animation_data_create()
    rig.animation_data.action = action
    last = {}
    for frame, pose in enumerate(poses):
        for bone in rig.pose.bones:
            n = bone.name
            if n == "root":
                continue
            spin = (pose.R[PARENTS[n]].transposed() @ pose.R[n]).to_quaternion()
            if n in last and last[n].dot(spin) < 0:
                spin.negate()
            last[n] = spin.copy()
            bone.rotation_quaternion = spin
            bone.keyframe_insert("rotation_quaternion", frame=frame)
            if n == "hips":
                bone.location = pose.at[n] - J[n]
                bone.keyframe_insert("location", frame=frame)
    print("ANIMACAO", name, len(poses))
    track = rig.animation_data.nla_tracks.new()
    track.name = name
    track.strips.new(name, 0, action).name = name
    track.mute = True
    rig.animation_data.action = None


def animate(rig):
    bpy.context.scene.render.fps = FPS
    record(rig, "Idle", [idle(i, 60) for i in range(61)])
    record(rig, "Run", [run(i % RUN_FRAMES) for i in range(RUN_FRAMES + 1)])
    record(rig, "Attack", [attack(i / FPS) for i in range(25)])
    for bone in rig.pose.bones:
        bone.rotation_quaternion = (1, 0, 0, 0)
        bone.location = (0, 0, 0)
