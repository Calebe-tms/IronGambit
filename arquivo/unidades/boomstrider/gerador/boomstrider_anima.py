"""Esqueleto e animações do Boomstrider.

Frente em +Y, direita em +X. Todos os ossos têm descanso sem rotação: a pose de cada um é só o giro em
relação à escultura. Os pés são resolvidos a partir do chão, para não escorregar.
"""
import math

import bpy
from mathutils import Matrix, Vector

SIDE = {"L": -1, "R": 1}
PARENTS = {"hips": "root", "spine": "hips", "chest": "spine", "neck": "chest", "neck_up": "neck", "head": "neck_up", "jaw": "head"}
J = {"root": Vector(), "hips": Vector((0, -0.02, 1.38)), "spine": Vector((0, 0, 1.56)), "chest": Vector((0, 0.01, 1.80)), "neck": Vector((0, 0.02, 2.10)),
     "neck_up": Vector((0, 0.085, 2.30)), "head": Vector((0, 0.12, 2.52)), "jaw": Vector((0, 0.10, 2.55))}
LIMBS = {"upper_arm": ("chest", (0.285, 0.0, 2.045)), "forearm": ("upper_arm", (0.478, -0.060, 1.650)), "hand": ("forearm", (0.620, 0.120, 1.240)),
         "claw": ("hand", (0.648, 0.170, 1.120)), "thigh": ("hips", (0.140, 0.0, 1.340)), "shin": ("thigh", (0.190, 0.145, 0.880)),
         "foot": ("shin", (0.200, -0.120, 0.340)), "pod": ("chest", (0.300, -0.050, 2.160)), "pod_tail": ("pod", (0.385, -0.335, 2.040))}
SIDED = tuple(LIMBS)
for _name, (_parent, (_x, _y, _z)) in LIMBS.items():
    for _s, _sign in SIDE.items():
        PARENTS[f"{_name}_{_s}"] = _parent if _parent in ("chest", "hips") else f"{_parent}_{_s}"
        J[f"{_name}_{_s}"] = Vector((_x * _sign, _y, _z))
SOLE = Vector((0, 0.24, -0.338))  # do tornozelo ao ponto da lâmina que apoia no chão

RUN_FRAMES, RUN_STRIDE, RUN_DUTY = 20, 2.8, 0.34
BRACE_FRAMES = 24  # o mesmo número de passos de chargeWindupTicks


def turn(x=0, y=0, z=0):
    """Graus: x positivo levanta a frente, y tomba para a direita, z vira para a esquerda."""
    return Matrix.Rotation(math.radians(z), 3, "Z") @ Matrix.Rotation(math.radians(y), 3, "Y") @ Matrix.Rotation(math.radians(x), 3, "X")


def smooth(a, b, x):
    t = min(1.0, max(0.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def mix(a, b, k):
    return a.to_quaternion().slerp(b.to_quaternion(), k).to_matrix()


def basis(a, b):
    a = a.normalized()
    b = (b - a * b.dot(a)).normalized()
    return Matrix((a, b, a.cross(b))).transposed()


class Pose:
    def __init__(self):
        self.R, self.at, self.size = {"root": Matrix.Identity(3)}, {"root": Vector()}, {}

    def place(self, name, rotation):
        parent = PARENTS[name]
        self.at[name] = self.at[parent] + self.R[parent] @ (J[name] - J[parent])
        self.R[name] = rotation

    def trunk(self, offset, hips, chest, head, jaw=0):
        self.at["hips"], self.R["hips"] = J["hips"] + Vector(offset), hips
        self.place("spine", mix(hips, chest, 0.5))
        self.place("chest", chest)
        self.place("neck", mix(chest, head, 0.35))
        self.place("neck_up", mix(chest, head, 0.7))
        self.place("head", head)
        self.place("jaw", head @ turn(x=-jaw))

    def pods(self, spread=0, lift=0, tail=0, swell=1.0):
        for s, k in SIDE.items():
            self.place(f"pod_{s}", self.R["chest"] @ turn(x=lift, y=-spread * k))
            self.place(f"pod_tail_{s}", self.R[f"pod_{s}"] @ turn(x=tail, y=-spread * 0.6 * k))
            self.size[f"pod_{s}"] = swell

    def leg(self, s, ankle, foot):
        names = [f"{n}_{s}" for n in ("thigh", "shin", "foot")]
        a, b, c = (J[n] for n in names)
        start = self.at["hips"] + self.R["hips"] @ (a - J["hips"])
        first, second = b - a, c - b
        reach = ankle - start
        length = min(reach.length, (first.length + second.length) * 0.995)
        way = reach.normalized()
        cosine = max(-1, min(1, (first.length ** 2 + length ** 2 - second.length ** 2) / (2 * first.length * length)))
        pole = Vector((0.10 * SIDE[s], 1, 0.25))
        out = (pole - way * pole.dot(way)).normalized()
        middle = start + (way * cosine + out * math.sqrt(1 - cosine * cosine)) * first.length
        end = start + way * length
        hinge = Vector((1, 0, 0))
        self.place(names[0], basis(middle - start, hinge) @ basis(first, hinge).transposed())
        self.place(names[1], basis(end - middle, hinge) @ basis(second, hinge).transposed())
        self.place(names[2], foot)

    def stand(self, s, x, y, pitch=0, yaw=0):
        """Lâmina apoiada em (x, y)."""
        foot = turn(x=pitch, z=yaw)
        self.leg(s, Vector((x, y, 0)) - foot @ SOLE, foot)

    def arm(self, s, upper, fore, hand=0, curl=0):
        """Direções do braço e do antebraço; x é para fora."""
        k = SIDE[s]
        for name, child, way in (("upper_arm", "forearm", upper), ("forearm", "hand", fore)):
            rest = (J[f"{child}_{s}"] - J[f"{name}_{s}"]).normalized()
            goal = Vector((way[0] * k, way[1], way[2])).normalized()
            self.place(f"{name}_{s}", rest.rotation_difference(goal).to_matrix())
        self.place(f"hand_{s}", self.R[f"forearm_{s}"] @ turn(x=hand))
        self.place(f"claw_{s}", self.R[f"hand_{s}"] @ turn(x=curl))


def armature():
    data = bpy.data.armatures.new("esqueleto")
    rig = bpy.data.objects.new("esqueleto", data)
    bpy.context.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    order = ["root"]
    while len(order) <= len(PARENTS):
        order += [n for n, p in PARENTS.items() if p in order and n not in order]
    for name in order:
        bone = data.edit_bones.new(name)
        bone.head = J[name]
        bone.tail = bone.head + Vector((0, 0.1, 0))
        bone.roll = 0
        if name in PARENTS:
            bone.parent = data.edit_bones[PARENTS[name]]
    bpy.ops.object.mode_set(mode="OBJECT")
    for bone in rig.pose.bones:
        bone.rotation_mode = "QUATERNION"
    return rig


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
            if n.startswith("pod_") and not n.startswith("pod_tail"):
                bone.scale = Vector((1, 1, 1)) * pose.size.get(n, 1)
                bone.keyframe_insert("scale", frame=frame)
    print("ANIMACAO", name, len(poses))
    track = rig.animation_data.nla_tracks.new()
    track.name = name
    track.strips.new(name, 0, action).name = name
    track.mute = True
    rig.animation_data.action = None


# ---------- poses ----------

def idle(i, count=96):
    """Respira pelos jatos, pesa de um pé para o outro e vira a cabeça aos trancos, como ave."""
    t = i / count * math.tau
    breath = math.sin(t * 2)
    look = 16 * (smooth(8, 12, i) - smooth(38, 42, i)) - 20 * (smooth(50, 54, i) - smooth(84, 88, i))
    nod = 7 * (smooth(24, 27, i) - smooth(33, 36, i)) + 6 * (smooth(64, 67, i) - smooth(74, 78, i))
    pose = Pose()
    pose.trunk((0.025 * math.sin(t), -0.05, -0.115 + 0.010 * breath), turn(x=-13, y=1.5 * math.sin(t)), turn(x=-15 + 1.8 * breath, y=-1.5 * math.sin(t), z=look * 0.15),
               turn(x=3 - nod, y=look * 0.12, z=look), 3 + 2 * max(0, breath))
    pose.pods(1.5 * breath, 5, -2 * breath, 1 + 0.025 * breath)
    pose.stand("R", 0.23, 0.26, 0, -8)
    pose.stand("L", -0.22, -0.06, 0, 10)
    for s, k in SIDE.items():
        sway = 0.03 * math.sin(t * 2 - 0.9 + k * 0.4)
        pose.arm(s, (0.36, -0.22 + sway, -0.9), (0.18, 0.46 + sway, -0.85), 6 + 4 * math.sin(t + k), 8 + 9 * math.sin(t * 2 + k))
    return pose


def stride(phase, length, duty, reach, height, push):
    """Tornozelo e giro da lâmina em um passo: apoia, empurra com a ponta, recolhe alto e estende."""
    if phase < duty:
        k = phase / duty
        foot = turn(x=8 - (8 + push) * smooth(0.25, 1.0, k))
        ground = Vector((0, reach - length * duty * k, 0))
        return ground - foot @ SOLE, foot
    k = (phase - duty) / (1 - duty)
    leave, land = turn(x=-push), turn(x=8)
    start = Vector((0, reach - length * duty, 0)) - leave @ SOLE
    end = Vector((0, reach, 0)) - land @ SOLE
    ankle = start.lerp(end, smooth(0.0, 0.92, k))
    ankle.z += height * math.sin(math.pi * k ** 0.8)
    return ankle, turn(x=-push - 45 * math.sin(math.pi * min(1, k * 1.25)) + (push + 8) * smooth(0.35, 1.0, k))


def run(i, count=RUN_FRAMES, length=RUN_STRIDE, duty=RUN_DUTY, lean=0, sweep=0):
    t = i / count * math.tau
    bounce = math.cos(2 * t - 0.6)
    swing = math.cos(t)
    pose = Pose()
    pose.trunk((0, -0.10, -0.235 - 0.05 * lean + 0.055 * bounce), turn(x=-30 - 12 * lean + 3 * bounce, y=3 * swing, z=-7 * swing),
               turn(x=-46 - 18 * lean - 3 * bounce, y=-3 * swing, z=8 * swing), turn(x=-6 - 8 * lean + 3 * math.cos(2 * t + 0.6), z=1.5 * swing), 5 + 9 * lean)
    pose.pods(3 + 2 * bounce, 4 - 3 * bounce, 10 + 8 * math.cos(2 * t + 0.9) + 10 * lean, 1 + 0.03 * bounce + 0.05 * lean)
    for s, k in SIDE.items():
        phase = (i / count + (0 if k > 0 else 0.5)) % 1
        ankle, foot = stride(phase, length, duty, length * duty * 0.58 - 0.08, 0.36, 42)
        ankle.x = 0.13 * k
        pose.leg(s, ankle, foot)
        beat = -swing * k  # o braço vai contra a perna
        pose.arm(s, (0.48, -0.55 - 0.5 * sweep + 0.42 * beat, -0.72 + 0.25 * sweep), (0.24, 0.10 - 0.9 * sweep + 0.55 * beat, -0.75 + 0.35 * sweep), 10 * beat, 16 + 10 * beat)
    return pose


def crouch(k, shake=0.0):
    """Agachado como corredor na largada: um pé atrás, garras abertas, jatos cheios."""
    pose = Pose()
    pose.trunk((0, -0.10 - 0.12 * k, -0.16 - 0.36 * k), turn(x=-20 - 16 * k + shake), turn(x=-26 - 24 * k + shake * 1.5, z=4 * k), turn(x=4 + 5 * k - shake, z=-2 * k), 3 + 16 * k)
    pose.pods(9 * k + shake, 6 + 8 * k, 6 + 14 * k, 1 + 0.17 * k)
    pose.stand("R", 0.26, 0.44, 0, -6)
    pose.stand("L", -0.25, -0.40, -24 * k, 8)
    for s, side in SIDE.items():
        pose.arm(s, (0.62 + 0.25 * k, -0.35 - 0.25 * k, -0.8 + 0.12 * k), (0.30 + 0.1 * k, 0.55 + 0.25 * k, -0.8), 8 + 10 * k, 8 - 22 * k + 3 * shake * side)
    return pose


def brace(i):
    k = smooth(0, 13, i)
    strain = smooth(8, BRACE_FRAMES, i)
    return crouch(k + 0.10 * strain, strain * math.sin(i * 2.4) * 1.1)


def slash(i):
    """Um golpe de cada garra; o primeiro já chega no quarto quadro."""
    base = idle(0)
    # Uma garra desce enquanto a outra arma.
    first = smooth(0, 5, i) - smooth(9, 20, i)
    second = smooth(7, 12, i) - smooth(15, 23, i)
    lean = max(first, second)
    pose = Pose()
    pose.trunk((0, 0.02 * lean, -0.115 - 0.05 * lean), turn(x=-13 - 8 * lean), turn(x=-15 - 15 * lean, z=26 * first - 26 * second), turn(x=2 - 14 * lean, z=8 * first - 8 * second), 3 + 24 * lean)
    pose.pods(4 * lean, 5, 6 * lean)
    for s, hit, wind in (("R", first, 0.0), ("L", second, smooth(1, 6, i) - smooth(7, 11, i))):
        raised = Vector((0.75, 0.10, 0.45))
        upper = Vector((0.36, -0.22, -0.9)).lerp(Vector((0.18, 0.85, -0.40)), hit).lerp(raised, wind)
        fore = Vector((0.18, 0.46, -0.85)).lerp(Vector((-0.35, 0.85, -0.45)), hit).lerp(Vector((0.35, 0.4, 0.85)), wind)
        pose.arm(s, upper, fore, 6 + 14 * hit, 8 + 24 * hit - 24 * wind)
    for s in "LR":
        for n in ("thigh", "shin", "foot"):
            pose.place(f"{n}_{s}", base.R[f"{n}_{s}"])
    return pose


def fall(i, count=34):
    """As pernas falham em plena corrida: mergulha de bico, vira de lado e fica."""
    k = i / (count - 1)
    drop = smooth(0.0, 0.55, k) ** 1.4
    settle = math.exp(-max(0, k - 0.55) * 9) * math.sin(max(0, k - 0.55) * 26) if k > 0.55 else 0
    roll = 74 * smooth(0.25, 0.75, k)
    pose = Pose()
    pose.trunk((0, 0.45 * drop, -0.2 - 0.86 * drop + 0.06 * settle), turn(x=-30 - 38 * drop + 5 * settle, y=roll), turn(x=-46 - 34 * drop - 5 * settle, y=roll * 0.9, z=10 * drop),
               turn(x=-10 - 58 * drop + 9 * settle, y=roll * 0.7, z=26 * drop), 8 + 20 * drop)
    pose.pods(-3 * drop, 5 + 6 * settle, 10 - 14 * drop, 1 - 0.10 * drop)
    for s, side in SIDE.items():
        late = smooth(0.1, 0.8, k)
        thigh = pose.R["hips"] @ turn(x=(38 if side > 0 else -8) * late + 25)
        pose.place(f"thigh_{s}", thigh)
        pose.place(f"shin_{s}", thigh @ turn(x=-(46 if side > 0 else 20) * late - 12))
        pose.place(f"foot_{s}", pose.R[f"shin_{s}"] @ turn(x=-30 * late))
        pose.arm(s, (0.55 - 0.3 * late, -0.3 + 0.9 * drop, -0.7 + 0.45 * drop), (0.3, 0.35 + 0.4 * late, -0.7 + 0.5 * drop), 10, 24 * late)
    return pose


def animate(rig):
    record(rig, "Idle", [idle(i) for i in range(97)])
    record(rig, "Run", [run(i) for i in range(RUN_FRAMES + 1)])
    record(rig, "Brace", [brace(i) for i in range(BRACE_FRAMES + 1)])
    # Na investida as pernas só dão a impressão de velocidade: a passada é a maior que a perna alcança.
    record(rig, "Dash", [run(i, 10, 3.4, 0.28, 1, 1) for i in range(11)])
    record(rig, "Slash", [slash(i) for i in range(24)])
    record(rig, "Fall", [fall(i) for i in range(34)])
    print("PASSADA de Run:", round(RUN_STRIDE * 30 / RUN_FRAMES, 2), "m/s")
