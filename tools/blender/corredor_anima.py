"""Esqueleto e animações do Corredor: parado, trote, galope, bote (salta, aterrissa) e mordida.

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
# Quadros por ciclo, velocidade em que a pata apoiada não desliza (a mesma da vista) e parte do ciclo no chão.
RUN_FRAMES, RUN_SPEED, RUN_DUTY = 15, 7.0, 0.20
WALK_FRAMES, WALK_SPEED, WALK_DUTY = 21, 3.0, 0.32
# Galope: as traseiras quase juntas, voo esticado, as dianteiras, voo encolhido.
RUN_PHASE = {"hp_R": 0.0, "hp_L": 0.08, "fp_R": 0.45, "fp_L": 0.55}
WALK_PHASE = {"hp_R": 0.0, "fp_L": 0.04, "hp_L": 0.5, "fp_R": 0.54}   # trote: em diagonal
# O voo do bote é o da simulação (13 passos de 1/30 s).
LEAP_TIME, LAND_TIME, BITE_TIME = 13 / 30, 0.6, 0.55
SHIFTING = ("spine", "chest", "fu_R", "fu_L")   # juntas que também deslizam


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
    """Curva contínua por uma lista de (tempo, valor): passa pelas chaves sem frear em cada uma.
    Só para onde o movimento inverte, no começo e no fim."""
    def slope(i):
        if i == 0 or i == len(points) - 1:
            return 0.0
        (t0, v0), (t1, v1), (t2, v2) = points[i - 1], points[i], points[i + 1]
        before, after = (v1 - v0) / (t1 - t0), (v2 - v1) / (t2 - t1)
        if before * after <= 0:
            return 0.0
        return math.copysign(min(abs((v2 - v0) / (t2 - t0)), 3 * abs(before), 3 * abs(after)), before)

    if t <= points[0][0]:
        return points[0][1]
    for i, ((t0, v0), (t1, v1)) in enumerate(zip(points, points[1:])):
        if t <= t1:
            h = t1 - t0
            u = (t - t0) / h
            return ((2 * u ** 3 - 3 * u ** 2 + 1) * v0 + (u ** 3 - 2 * u ** 2 + u) * h * slope(i)
                    + (-2 * u ** 3 + 3 * u ** 2) * v1 + (u ** 3 - u ** 2) * h * slope(i + 1))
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
    def __init__(self, offset=(0, 0, 0), hips=0, spine=0, chest=0, neck=0, head=0, jaw=0, yaw=0, neck_yaw=0, tail=None, hip_yaw=0, shift=None):
        # shift: quanto uma junta sai do lugar no próprio pai (a omoplata que avança, a coluna que estica).
        self.shift = {name: Vector(v) for name, v in (shift or {}).items()}
        self.R, self.at = {"root": Matrix.Identity(3)}, {"root": Vector()}
        self.at["hips"], self.R["hips"] = J["hips"] + Vector(offset), turn(x=hips, z=hip_yaw)
        self.place("spine", turn(x=spine))
        self.place("chest", turn(x=chest, z=yaw))
        self.place("neck", turn(x=neck, z=neck_yaw * 0.5))
        self.place("head", turn(x=head, z=neck_yaw))
        self.place("jaw", self.R["head"] @ turn(x=jaw))
        for i, (up, side) in enumerate(tail or [(0, 0)] * 5):
            self.place(f"tail{i + 1}", turn(x=-up, z=side))

    def place(self, name, rotation):
        parent = PARENTS[name]
        self.at[name] = self.start(name)
        self.R[name] = rotation

    def start(self, name):
        parent = PARENTS[name]
        return self.at[parent] + self.R[parent] @ (J[name] - J[parent] + self.shift.get(name, Vector()))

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


def step(phase, duty, reach, height):
    """Onde a pata está no ciclo: (avanço, altura, giro)."""
    if phase < duty:
        return reach * (0.5 - phase / duty), 0.0, 0.0
    k = (phase - duty) / (1 - duty)
    return reach * (smooth(0, 1, k) - 0.5), height * math.sin(math.pi * k ** 0.8), -60 * math.sin(math.pi * k ** 0.65)


def feet(pose, p, phases, duty, reach, height):
    for s in SIDES:
        y, z, roll = step((p - phases[f"fp_{s}"]) % 1, duty, reach, height)
        pose.front(s, (0, y + 0.05, z), roll)
        y, z, roll = step((p - phases[f"hp_{s}"]) % 1, duty, reach, height)
        pose.hind(s, (0, y + 0.03, z), roll, -y * 38)


def run(i):
    p = i / RUN_FRAMES
    wave = lambda at, turns=1: math.cos(math.tau * turns * (p - at))
    # flex 1: coluna arqueada, patas de trás por baixo do corpo; -1: corpo esticado no ar.
    flex = wave(0.90)
    pitch = 6 * wave(0.12)                          # o nariz sobe no empurrão das traseiras
    lift = 0.075 * wave(0.37, 2) + 0.02 * wave(0.37)  # alto nos dois voos, mais no esticado
    pose = Pose((0, 0.04 * wave(0.15), -0.11 + lift), hips=pitch + 11 * flex, spine=pitch + 2 * flex, chest=pitch - 11 * flex,
                neck=-7 + 2 * flex, head=2 + 1.5 * flex, jaw=-9 + 4 * wave(0.4),
                # A cauda é o contrapeso: sobe quando a frente desce, cada gomo atrasado em relação ao anterior.
                tail=[(8 - 1.4 * pitch + (6 + 2 * k) * math.sin(math.tau * p - 0.9 * k), (3 + k) * math.sin(math.tau * p - 1.0 * k)) for k in range(5)])
    feet(pose, p, RUN_PHASE, RUN_DUTY, RUN_SPEED * (RUN_FRAMES / FPS) * RUN_DUTY, 0.24)
    return pose


def walk(i):
    p = i / WALK_FRAMES
    wave = lambda at, turns=1: math.cos(math.tau * turns * (p - at))
    pose = Pose((0.015 * wave(0.1), 0, -0.07 + 0.022 * wave(0.4, 2)), hips=2 * wave(0.1, 2), spine=1.0 * wave(0.25, 2), chest=-2 * wave(0.1, 2),
                neck=-3 + 2 * wave(0.3, 2), head=1, jaw=-4, neck_yaw=3 * wave(0.2),
                tail=[(5 + 2 * math.sin(math.tau * 2 * p - 0.8 * k), (4 + 2 * k) * math.sin(math.tau * p - 0.9 * k)) for k in range(5)])
    feet(pose, p, WALK_PHASE, WALK_DUTY, WALK_SPEED * (WALK_FRAMES / FPS) * WALK_DUTY, 0.15)
    return pose


def stance(pose, front=0.0, hind=0.0):
    """Patas plantadas, um pouco mais à frente ou atrás do descanso."""
    for s in SIDES:
        pose.front(s, (0, front, 0))
        pose.hind(s, (0, hind, 0), 0, -hind * 60)
    return pose


def pounce(t):
    """O bote inteiro numa linha do tempo só, para nada parar entre uma fase e outra, como o de um felino:
    sai direto da corrida empurrando com as patas de trás, voa esticado com as garras à frente, fecha por cima
    da presa, bate com as dianteiras, as traseiras chegam depois e ele se recompõe. t começa no salto."""
    E = LEAP_TIME                                 # contato
    at = lambda leap: leap * LEAP_TIME            # momento dado como fração do voo
    v = lambda points, late=0.0: keys(t - late, points)

    shake = math.sin((t - E - 0.07) * 38) * smooth(E + 0.05, E + 0.12, t) * (1 - smooth(E + 0.2, E + 0.36, t))

    # Corpo: onde está o quadril e como a coluna se dobra. Estica no ar e faz um C na chegada.
    y = v([(0, -0.06), (at(0.25), 0.06), (at(0.6), 0.10), (at(1), 0.08), (E + 0.09, 0.17), (E + 0.25, 0.08), (E + LAND_TIME, 0)])
    z = v([(0, -0.14), (at(0.25), 0.02), (at(0.55), 0.13), (at(0.85), 0.02), (at(1), -0.09), (E + 0.08, -0.23), (E + 0.2, -0.17), (E + 0.38, 0.0), (E + 0.5, -0.04), (E + LAND_TIME, -0.02)])
    hips = v([(0, 12), (at(0.22), 27), (at(0.5), 12), (at(0.75), -4), (at(1), -8), (E + 0.09, 13), (E + 0.22, 9), (E + 0.4, -2), (E + LAND_TIME, 0)])
    spine = v([(0, 6), (at(0.22), 26), (at(0.5), 8), (at(0.75), -12), (at(1), -17), (E + 0.09, -8), (E + 0.25, -3), (E + LAND_TIME, 0)], 0.015)
    chest = v([(0, -4), (at(0.22), 27), (at(0.5), 12), (at(0.75), -8), (at(1), -24), (E + 0.08, -19), (E + 0.22, -10), (E + 0.4, 3), (E + LAND_TIME, 0)], 0.03)
    stretch = v([(0, -0.02), (at(0.4), 0.075), (at(0.75), 0.055), (at(1), 0.0), (E + 0.08, -0.04), (E + 0.3, 0)])
    # A cabeça chega atrasada e fica apontada para a presa.
    neck = v([(0, -2), (at(0.3), 6), (at(0.6), 11), (at(1), -16), (E + 0.08, -15), (E + 0.24, -4), (E + 0.4, 6), (E + LAND_TIME, 0)], 0.04)
    head = v([(0, 5), (at(0.3), 16), (at(0.6), 18), (at(1), -14), (E + 0.08, -10), (E + 0.26, 4), (E + 0.42, 7), (E + LAND_TIME, 0)], 0.055)
    jaw = v([(0, -14), (at(0.5), -42), (at(0.82), -44), (at(1), 10), (E + 0.3, 11), (E + 0.4, -12), (E + LAND_TIME, -3)])
    # A cauda segue o corpo com atraso, cada gomo um pouco depois.
    tail = []
    for i in range(5):
        up = v([(0, 8 + 2 * i), (at(0.25), -14 - 3 * i), (at(0.6), 5 + 2 * i), (at(1), 20 + 7 * i), (E + 0.14, 2), (E + 0.3, -7 - 2 * i), (E + 0.46, 6 + i), (E + LAND_TIME, 3)], 0.028 * i)
        tail.append((up, -4 * i * shake))

    reach = {s: v([(0, 0.0), (at(0.3), 0.01), (at(0.62), 0.17), (at(1), 0.10), (E + 0.1, 0.0)], lag) for s, lag in (("R", 0), ("L", 0.025))}
    pose = Pose((0.012 * shake, y, z), hips=hips, spine=spine, chest=chest, neck=neck, head=head, jaw=jaw,
                neck_yaw=17 * shake, yaw=4 * shake, tail=tail,
                shift={"spine": (0, stretch, 0), "chest": (0, stretch, 0), "fu_R": (0, reach["R"], reach["R"] * 0.35), "fu_L": (0, reach["L"], reach["L"] * 0.35)})

    for s, lag, wide in (("R", 0.0, 1), ("L", 0.025, -1)):
        # Dianteiras: saem do chão primeiro, recolhem junto ao peito, disparam à frente abertas e descem na presa.
        fy = v([(0, 0.14), (at(0.2), 0.10), (at(0.36), 0.15), (at(0.65), 0.74), (at(0.83), 0.76), (at(1), 0.46), (E + 0.12, 0.40), (E + 0.3, 0.30), (E + 0.42, 0.12), (E + LAND_TIME, 0.03)], lag)
        fz = v([(0, 0.04), (at(0.2), 0.20), (at(0.36), 0.36), (at(0.65), 0.34), (at(0.83), 0.22), (at(1), 0.01), (E + 0.3, 0), (E + 0.37, 0.09), (E + 0.46, 0.0)], lag)
        paw = v([(0, -20), (at(0.25), -70), (at(0.65), 38), (at(0.85), 30), (at(1), -6), (E + 0.12, 0), (E + 0.36, -35), (E + 0.46, 0)], lag)
        fx = v([(0, 0.03), (at(0.3), -0.02), (at(0.75), 0.17), (at(1), 0.09), (E + 0.3, 0.05), (E + LAND_TIME, 0)], lag) * wide
        pose.front(s, (fx, fy, fz), paw)
        # Traseiras: empurram ficando para trás enquanto o corpo vai embora e voltam para baixo dele.
        hy = v([(0, 0.12), (at(0.22), -0.30), (at(0.45), -0.46), (at(0.7), -0.20), (at(1), 0.12), (E + 0.12, 0.22), (E + 0.3, 0.16), (E + LAND_TIME, 0.03)], lag)
        hz = v([(0, 0), (at(0.24), 0.01), (at(0.45), 0.24), (at(0.72), 0.40), (at(1), 0.18), (E + 0.11, 0.0), (E + LAND_TIME, 0)], lag * 1.6)
        toe = v([(0, 0), (at(0.22), -42), (at(0.45), -75), (at(0.75), -25), (at(1), 12), (E + 0.11, 0)], lag)
        shank = v([(0, -4), (at(0.25), 34), (at(0.5), 42), (at(0.75), 5), (at(1), -16), (E + 0.12, -10), (E + LAND_TIME, 0)], lag)
        pose.hind(s, (wide * 0.02, hy, hz), toe, shank)
    return pose


def leap(t):
    return pounce(t)


def land(t):
    return pounce(LEAP_TIME + t)


def attack(t):
    """A mordida de quem já está encostado: recua e abre (o preparo), dá o tranco com o corpo todo, fecha e sacode."""
    v = lambda points: keys(t, points)
    shake = math.sin((t - 0.23) * 40) * smooth(0.23, 0.27, t) * (1 - smooth(0.34, 0.44, t))
    pose = Pose((0.02 * shake, v([(0, 0), (0.15, -0.13), (0.22, 0.27), (0.36, 0.22), (BITE_TIME, 0)]),
                 v([(0, -0.02), (0.15, -0.13), (0.22, -0.06), (0.36, -0.12), (BITE_TIME, -0.02)])),
                hips=v([(0, 0), (0.15, 5), (0.22, -4), (BITE_TIME, 0)]), chest=v([(0, 0), (0.15, 6), (0.23, -12), (BITE_TIME, 0)]),
                neck=v([(0, 0), (0.15, 14), (0.22, -10), (0.36, -12), (BITE_TIME, 0)]), head=v([(0, 0), (0.15, 12), (0.21, 8), (0.27, -8), (BITE_TIME, 0)]),
                jaw=v([(0, 0), (0.14, -34), (0.20, -40), (0.24, 12), (0.42, 9), (BITE_TIME, 0)]), neck_yaw=16 * shake, yaw=4 * shake,
                tail=[(v([(0, 0), (0.15, -4), (0.24, 12), (BITE_TIME, 0)]), -4 * i * shake) for i in range(5)])
    claw_y = v([(0, 0), (0.10, 0.04), (0.17, 0.22), (0.24, 0.30), (0.38, 0.22), (BITE_TIME, 0)])
    claw_z = v([(0, 0), (0.10, 0.16), (0.17, 0.34), (0.24, 0.0), (0.38, 0.0), (0.46, 0.07), (BITE_TIME, 0)])
    pose.front("R", (0, claw_y, claw_z), v([(0, 0), (0.17, 40), (0.24, -15), (0.38, 0)]))
    pose.front("L")
    for s in SIDES:
        pose.hind(s, shank=v([(0, 0), (0.22, 14), (BITE_TIME, 0)]))
    return pose


def seconds(pose, time):
    return [pose(i / FPS) for i in range(round(time * FPS) + 1)]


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
            elif n in SHIFTING:
                bone.location = pose.shift.get(n, Vector())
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
    record(rig, "Walk", [walk(i % WALK_FRAMES) for i in range(WALK_FRAMES + 1)])
    record(rig, "Run", [run(i % RUN_FRAMES) for i in range(RUN_FRAMES + 1)])
    record(rig, "Leap", seconds(leap, LEAP_TIME))
    record(rig, "Land", seconds(land, LAND_TIME))
    record(rig, "Attack", seconds(attack, BITE_TIME))
    for bone in rig.pose.bones:
        bone.rotation_quaternion = (1, 0, 0, 0)
        bone.location = (0, 0, 0)
