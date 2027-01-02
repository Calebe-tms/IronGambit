"""Esqueleto e animações do Rifleman.

Todos os ossos têm descanso sem rotação, então a pose de cada um é só o giro em relação à prancha.
As pernas de andar e correr vêm da captura de movimento do soldado.glb (CC0); tronco, braços e fuzil são
resolvidos aqui. Parado, o fuzil fica abaixado na mão direita; no resto, as duas mãos alcançam a arma.
"""
import math

import bpy
from mathutils import Matrix, Quaternion, Vector

import rifleman_base as base
import rifleman_modelo as modelo

FPS = 30
PARENTS = {"hips": "root", "spine1": "hips", "spine2": "spine1", "chest": "spine2", "neck": "chest", "head": "neck"}
for s in "LR":
    PARENTS |= {f"shoulder.{s}": "chest", f"pauldron.{s}": f"shoulder.{s}", f"upper_arm.{s}": f"shoulder.{s}", f"forearm.{s}": f"upper_arm.{s}", f"hand.{s}": f"forearm.{s}",
                f"thigh.{s}": "hips", f"shin.{s}": f"thigh.{s}", f"foot.{s}": f"shin.{s}", f"toe.{s}": f"foot.{s}"}
PARENTS["rifle"] = "hand.R"
SIDE = {"L": 1, "R": -1}
J = {"root": Vector()}
for name, at in modelo.JOINTS.items():
    if name in ("hips", "spine1", "spine2", "chest", "neck", "head"):
        J[name] = base.P(*at)
    elif name not in ("top", "fingers", "tip"):
        for s, sign in SIDE.items():
            J[f"{name}.{s}"] = base.P(at[0] * sign, at[1], at[2])
for s in "LR":
    J[f"pauldron.{s}"] = J[f"upper_arm.{s}"].copy()
J["rifle"] = J["hand.R"].copy()


def turn(x=0, y=0, z=0):
    """Graus: x inclina para a frente, y tomba para a direita do robô, z gira o lado esquerdo para trás."""
    return Matrix.Rotation(math.radians(z), 3, "Z") @ Matrix.Rotation(math.radians(y), 3, "Y") @ Matrix.Rotation(math.radians(x), 3, "X")


# O joelho dobra para trás em volta do eixo lateral. A perna da prancha é aberta para o lado, então
# tirar o eixo dos próprios ossos torceria a canela para dentro.
KNEE = Vector((1, 0, 0))


def basis(a, b):
    """Base ortonormal com o primeiro eixo em a e o segundo o mais perto possível de b."""
    a = a.normalized()
    b = (b - a * b.dot(a)).normalized()
    return Matrix((a, b, a.cross(b))).transposed()


def flip(v, sign):
    return Vector((v.x * sign, v.y, v.z))


def pixel(v):
    """Direção em pixels da prancha (x, y, f) para direção no Blender."""
    return Vector((v[0], -v[2], -v[1]))


ALONG, OUTER, THUMB = (pixel(v).normalized() for v in (modelo.ALONG, modelo.OUTER, modelo.FORWARD))
# Punho, nó do dedo médio e lado do polegar de cada mão, no espaço do fuzil (u, v, w em milésimos).
HANDS = {"R": ((188, -90, -22), (267, -94, -38), (0.24, 0.97, 0)), "L": ((476, -124, 40), (526, -95, -11), (1, 0, 0))}


def hand_target(rifle, s, slide=0.0):
    """Giro da mão e lugar do punho para segurar a arma; slide corre a mão pelo cano, em metros."""
    sign = SIDE[s]
    rest = basis(flip(ALONG, sign), flip(THUMB, sign))
    wrist, knuckle, thumb = (Vector((w, -u, v)) for u, v, w in HANDS[s])
    rotation = rifle.to_3x3() @ basis(knuckle - wrist, thumb) @ rest.transposed()
    return rotation, rifle @ (wrist / 1000 + Vector((0, -slide, 0)))


def limb(start, goal, names, pole, axis=None):
    """Dois ossos até o alvo; devolve o giro dos dois. pole diz para que lado a junta dobra.

    axis é o eixo da dobradiça na prancha; sem ele, sai do ângulo entre os dois ossos.
    """
    a, b, c = (J[n] for n in names)
    first, second = b - a, c - b
    reach = goal - start
    length = min(reach.length, (first.length + second.length) * 0.999)
    way = reach.normalized()
    cosine = (first.length ** 2 + length ** 2 - second.length ** 2) / (2 * first.length * length)
    cosine = max(-1, min(1, cosine))
    out = (pole - way * pole.dot(way)).normalized()
    middle = start + (way * cosine + out * math.sqrt(1 - cosine * cosine)) * first.length
    end = start + way * length
    hinge = axis or first.cross(second)
    new_hinge = (middle - start).cross(end - middle)
    if new_hinge.length < 1e-7:
        new_hinge = hinge
    return (basis(middle - start, new_hinge) @ basis(first, hinge).transposed(), basis(end - middle, new_hinge) @ basis(second, hinge).transposed(), reach.length / (first.length + second.length))


class Pose:
    def __init__(self):
        self.R, self.at = {"root": Matrix.Identity(3)}, {"root": Vector()}
        self.reach = {}

    def place(self, name, rotation):
        parent = PARENTS[name]
        self.at[name] = self.at[parent] + self.R[parent] @ (J[name] - J[parent])
        self.R[name] = rotation

    def trunk(self, offset, hips, bend, head):
        """bend: giro do peito em relação à bacia, repartido pela coluna. head: giro da cabeça no mundo."""
        self.at["hips"], self.R["hips"] = J["hips"] + Vector(offset), hips
        full = bend.to_quaternion()
        for name, part in (("spine1", 0.33), ("spine2", 0.66), ("chest", 1.0)):
            self.place(name, hips @ Quaternion().slerp(full, part).to_matrix())
        self.place("neck", self.R["chest"].to_quaternion().slerp(head.to_quaternion(), 0.5).to_matrix())
        self.place("head", head)

    def arms(self, rifle, slide=0.0, shrug=(0, 0)):
        """Leva as duas mãos ao fuzil."""
        for s in "RL":
            sign = SIDE[s]
            self.place(f"shoulder.{s}", self.R["chest"] @ turn(y=-shrug[s == "L"] * sign))
            if s == "R":
                rotation, wrist = hand_target(rifle, s)
                pole = self.R["chest"] @ Vector((-0.75, 0.35, -0.75))
            else:
                rotation, wrist = hand_target(rifle, s, slide)
                pole = self.R["chest"] @ Vector((0.65, 0.1, -0.9))
            start = self.at[f"shoulder.{s}"] + self.R[f"shoulder.{s}"] @ (J[f"upper_arm.{s}"] - J[f"shoulder.{s}"])
            upper, fore, self.reach[f"arm.{s}"] = limb(start, wrist, [f"{n}.{s}" for n in ("upper_arm", "forearm", "hand")], pole)
            self.place(f"upper_arm.{s}", upper)
            self.place(f"forearm.{s}", fore)
            self.place(f"hand.{s}", rotation)
            # Quanto o punho dobra em relação ao antebraço, em graus.
            self.reach[f"punho.{s}"] = math.degrees((fore @ flip(ALONG, sign)).angle(rotation @ flip(ALONG, sign)))
            self.reach[f"giro.{s}"] = math.degrees((fore.transposed() @ rotation).to_quaternion().angle)
            # A ombreira acompanha só parte do giro do braço, para não entrar na cabeça.
            self.place(f"pauldron.{s}", self.R["chest"].to_quaternion().slerp(upper.to_quaternion(), 0.22).to_matrix())
        self.at["rifle"], self.R["rifle"] = rifle.to_translation(), rifle.to_3x3()

    def stand(self, s, ankle, foot, thigh, shin):
        """Perna na linha da prancha: do quadril estreito ao pé aberto. thigh e shin são os giros para fora, em graus.

        Os dois giros são separados porque virar a coxa junto com o joelho joga o alto dela para fora da cintura.
        """
        start = self.at["hips"] + self.R["hips"] @ (J[f"thigh.{s}"] - J["hips"])
        a, b, c = (J[f"{n}.{s}"] for n in ("thigh", "shin", "foot"))
        # A folga da perna vai para a frente; para o lado, só o bastante para o joelho cair na linha da prancha.
        pole = Vector((0.12 * SIDE[s], -1, 0))
        self.reach[f"leg.{s}"] = (Vector(ankle) - start).length / ((b - a).length + (c - b).length)
        upper, _, _ = limb(start, Vector(ankle), [f"{n}.{s}" for n in ("thigh", "shin", "foot")], pole)
        knee = start + upper @ (b - a)
        for name, bone, way, out in (("thigh", b - a, knee - start, thigh), ("shin", c - b, Vector(ankle) - knee, shin)):
            self.place(f"{name}.{s}", basis(way, turn(z=out * SIDE[s]) @ KNEE) @ basis(bone, KNEE).transposed())
        self.place(f"foot.{s}", foot)
        self.place(f"toe.{s}", foot)

    def leg(self, s, ankle, foot, pole=(0, -1, 0), toe=0):
        start = self.at["hips"] + self.R["hips"] @ (J[f"thigh.{s}"] - J["hips"])
        thigh, shin, self.reach[f"leg.{s}"] = limb(start, Vector(ankle), [f"{n}.{s}" for n in ("thigh", "shin", "foot")], Vector(pole), KNEE)
        self.place(f"thigh.{s}", thigh)
        self.place(f"shin.{s}", shin)
        self.place(f"foot.{s}", foot)
        self.place(f"toe.{s}", foot @ turn(x=toe))


def ankle(s, x=0.0, forward=0.0, up=0.0):
    """Tornozelo da prancha deslocado; x para fora."""
    return J[f"foot.{s}"] + Vector((x * SIDE[s], -forward, up))


def armature(scale):
    data = bpy.data.armatures.new("esqueleto")
    rig = bpy.data.objects.new("esqueleto", data)
    bpy.context.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    for name in ["root", *PARENTS]:
        bone = data.edit_bones.new(name)
        bone.head = J[name] * scale
        bone.tail = bone.head + Vector((0, 0.1, 0))
        bone.roll = 0
        if name in PARENTS:
            bone.parent = data.edit_bones[PARENTS[name]]
    bpy.ops.object.mode_set(mode="OBJECT")
    for bone in rig.pose.bones:
        bone.rotation_mode = "QUATERNION"
    return rig


def record(rig, name, poses, scale):
    """Grava uma animação de uma lista de poses, uma por quadro."""
    action = bpy.data.actions.new(name)
    rig.animation_data_create()
    rig.animation_data.action = action
    last = {}
    for frame, pose in enumerate(poses):
        for bone in rig.pose.bones:
            if bone.name == "root":
                continue
            parent = PARENTS[bone.name]
            spin = (pose.R[parent].transposed() @ pose.R[bone.name]).to_quaternion()
            if bone.name in last and last[bone.name].dot(spin) < 0:
                spin.negate()
            last[bone.name] = spin.copy()
            bone.rotation_quaternion = spin
            bone.keyframe_insert("rotation_quaternion", frame=frame)
            if bone.name in ("hips", "rifle"):
                rest = J[bone.name] - J[parent]
                bone.location = (pose.R[parent].transposed() @ (pose.at[bone.name] - pose.at[parent]) - rest) * scale
                bone.keyframe_insert("location", frame=frame)
    worst = {k: round(max(p.reach.get(k, 0) for p in poses), 2) for k in poses[0].reach}
    print("ANIMACAO", name, len(poses), "alcance", worst)
    track = rig.animation_data.nla_tracks.new()
    track.name = name
    track.strips.new(name, 0, action).name = name
    track.mute = True
    rig.animation_data.action = None
    return action


def rifle_at(place, rotation):
    return Matrix.Translation(Vector(place)) @ rotation.to_4x4()


# ---------- poses ----------

# Coronha no ombro direito, cano reto para a frente. (x, y, z) da coronha no Blender.
SHOULDERED = Vector((-0.172, 0.02, 1.262))


def aiming(pose, low, lean, breath=0.0, kick=0.0, climb=0.0, sideways=0.0):
    """Tronco de lado, cabeça na mira. low desce tudo; kick é o recuo em metros."""
    hips = turn(x=lean * 0.35, z=-8)
    pose.trunk((0.0 + sideways, 0.0 + low[1] + kick * 0.35, low[0] + breath * 0.4), hips, turn(x=lean * 0.65 - climb * 0.35, y=-3, z=-34 - kick * 40), turn(x=7 - climb * 0.3, y=9, z=-6))
    shift = pose.at["chest"] - J["chest"]
    butt = SHOULDERED + Vector((shift.x * 0.8, shift.y + kick, shift.z + breath + climb * 0.0012))
    pose.arms(rifle_at(butt, turn(x=-climb)), shrug=(4, -2))


def stand_aim(t=0.0, kick=0.0, climb=0.0):
    pose = Pose()
    breath = 0.0025 * math.sin(t * math.tau)
    aiming(pose, (-0.075, 0.0), 13, breath, kick, climb)
    pose.leg("L", ankle("L", 0.0, 0.2), turn(z=6), (0.25, -1, 0))
    pose.leg("R", ankle("R", 0.045, -0.24, 0.012), turn(x=5, z=-24), (-0.45, -1, 0), toe=-5)
    return pose


def kneel_aim(t=0.0, kick=0.0, climb=0.0):
    pose = Pose()
    breath = 0.002 * math.sin(t * math.tau)
    aiming(pose, (-0.40, 0.03), 9, breath, kick * 0.7, climb * 0.7)
    pose.leg("L", ankle("L", 0.0, 0.25), turn(z=4), (0.3, -1, 0.3))
    pose.leg("R", ankle("R", 0.0, -0.36, 0.115), turn(x=62, z=-10), (-0.35, -1, -0.6), toe=-55)
    return pose


def ready(pose, sway=0.0, bob=0.0, down=0.0):
    """Fuzil cruzado na frente do corpo, cano para baixo e para a esquerda."""
    chest = pose.R["chest"]
    rotation = chest @ turn(z=55 + sway) @ turn(x=28 + down) @ turn(y=-14)
    butt = pose.at["chest"] + chest @ Vector((-0.14, -0.12, 0.10 + bob))
    pose.arms(rifle_at(butt, rotation), slide=-0.03)


def relaxed(pose, slow=0.0):
    """Braços da prancha: o esquerdo solto, o direito com o fuzil apontado para o chão ao lado da perna."""
    chest = pose.R["chest"]
    for s in "RL":
        sign = SIDE[s]
        shoulder = f"shoulder.{s}"
        pose.place(shoulder, chest)
        start = pose.at[shoulder] + chest @ (J[f"upper_arm.{s}"] - J[shoulder])
        names = [f"{n}.{s}" for n in ("upper_arm", "forearm", "hand")]
        a, b, c = (J[n] for n in names)
        wrist = start + (c - a) + Vector((-0.024 * sign, -0.006 * slow, 0.002 * slow))
        line = (c - a).normalized()
        upper, fore, pose.reach[f"arm.{s}"] = limb(start, wrist, names, (b - a) - line * (b - a).dot(line))
        if s == "R":
            aim = LOWERED @ turn(x=0.8 * slow)
            grip = Vector((HANDS[s][0][2], -HANDS[s][0][0], HANDS[s][0][1])) / 1000
            rifle = rifle_at(wrist - aim @ grip, aim)
            hand, _ = hand_target(rifle, s)
            pose.at["rifle"], pose.R["rifle"] = rifle.to_translation(), rifle.to_3x3()
        else:
            hand = fore @ turn(x=1.5 * slow)
        pose.place(names[0], upper)
        pose.place(names[1], fore)
        pose.place(names[2], hand)
        pose.reach[f"punho.{s}"] = math.degrees((fore @ flip(ALONG, sign)).angle(hand @ flip(ALONG, sign)))
        pose.reach[f"giro.{s}"] = math.degrees((fore.transposed() @ hand).to_quaternion().angle)
        pose.place(f"pauldron.{s}", chest.to_quaternion().slerp(upper.to_quaternion(), 0.22).to_matrix())


# Fuzil abaixado: cano para o chão, um pouco para a frente e para fora.
LOWERED = turn(z=-10) @ turn(x=58)


def idle(t):
    pose = Pose()
    wave, slow = math.sin(t * math.tau), math.sin(t * math.tau + 0.9)
    pose.trunk((0.006 * wave, 0.0, -0.008 + 0.003 * slow), turn(z=-1), turn(x=1 + 1.1 * slow, z=1.0 * wave), turn(x=1 - 0.5 * slow, z=5 * wave))
    relaxed(pose, slow)
    # Postura da prancha: estreita na cintura, pés afastados, joelhos e pés um pouco para fora.
    pose.stand("L", ankle("L", -0.012, 0.012), turn(z=5), 0, 5)
    pose.stand("R", ankle("R", -0.012, -0.012), turn(z=-6), 0, 6)
    return pose


class Mocap:
    """Lê as pernas e a bacia da captura de movimento."""

    def __init__(self, path):
        before, actions = set(bpy.data.objects), set(bpy.data.actions)
        bpy.ops.import_scene.gltf(filepath=path)
        self.new = [o for o in bpy.data.objects if o not in before]
        self.actions = {a.name: a for a in bpy.data.actions if a not in actions}
        self.rig = next(o for o in self.new if o.type == "ARMATURE")
        self.names = {b.name.replace("DEF-", "").replace(".", "").lower(): b.name for b in self.rig.data.bones}
        for track in list(self.rig.animation_data.nla_tracks):
            self.rig.animation_data.nla_tracks.remove(track)

    def bone(self, name):
        return self.rig.pose.bones[self.names[name.replace(".", "").lower()]]

    def clip(self, name):
        action = next(a for key, a in self.actions.items() if key.split(".")[0].lower().startswith(name.lower()))
        self.rig.animation_data.action = action
        if hasattr(action, "slots") and action.slots:
            self.rig.animation_data.action_slot = action.slots[0]
        return action

    def frames(self, name, count):
        """count amostras igualmente espaçadas de uma volta."""
        first, last = self.clip(name).frame_range
        for i in range(count):
            at = first + (last - first) * i / count
            bpy.context.scene.frame_set(int(at), subframe=at % 1)
            world, result = self.rig.matrix_world, {}
            for part in ("hips", "spine003", "thigh.L", "thigh.R", "shin.L", "shin.R", "foot.L", "foot.R", "toe.L", "toe.R"):
                bone = self.bone(part)
                rest = (world @ bone.bone.matrix_local).to_3x3().normalized()
                now = (world @ bone.matrix).to_3x3().normalized()
                result[part] = now @ rest.transposed()
                result[part + ".at"] = (world @ bone.matrix).to_translation()
                result[part + ".rest"] = (world @ bone.bone.matrix_local).to_translation()
            yield i / count, result

    def close(self):
        for o in self.new:
            bpy.data.objects.remove(o)
        for a in self.actions.values():
            bpy.data.actions.remove(a)


def soften(rotation, amount):
    return Quaternion().slerp(rotation.to_quaternion(), amount).to_matrix()


def moving(mocap, clip, count, lean, bob, running):
    poses = []
    ratio = (J["thigh.L"].z - 0.09) / 0.92
    for t, m in mocap.frames(clip, count):
        pose = Pose()
        move = (m["hips.at"] - m["hips.rest"]) * ratio
        hips = soften(m["hips"], 0.7) @ turn(x=lean * 0.4)
        chest = soften(m["spine003"], 0.35) @ turn(x=lean, z=-6)
        phase = math.sin(t * 2 * math.tau)
        pose.trunk((move.x * 0.8, 0.0, move.z), hips, hips.transposed() @ chest, turn(x=lean * 0.5, z=0) @ soften(m["spine003"], 0.12))
        ready(pose, sway=2.2 * math.sin(t * math.tau), bob=bob * phase, down=-14 if running else 0)
        for s in "LR":
            # Meio caminho entre as pernas abertas da prancha e as retas da captura.
            for name, child in ((f"thigh.{s}", f"shin.{s}"), (f"shin.{s}", f"foot.{s}")):
                bind = (J[child] - J[name]).normalized()
                swing = bind.rotation_difference(Vector((0, bind.y * 0.4, bind.z)).normalized())
                pose.place(name, m[name] @ Quaternion().slerp(swing, 0.6).to_matrix())
            pose.place(f"foot.{s}", m[f"foot.{s}"] @ turn(z=4 * SIDE[s]))
            pose.place(f"toe.{s}", m[f"toe.{s}"] @ turn(z=4 * SIDE[s]))
        poses.append(pose)

    # Sola mais baixa de cada quadro encosta no chão; na corrida, só a mais baixa de todas.
    def sole(pose):
        low = 9
        for s in "LR":
            for bone, points in (("foot", ((0, 1536, 106), (0, 1538, 300))), ("toe", ((0, 1540, 435),))):
                for _, y, f in points:
                    p = base.P(J[f"foot.{s}"].x * 1000, y, f)
                    low = min(low, (pose.at[f"{bone}.{s}"] + pose.R[f"{bone}.{s}"] @ (p - J[f"{bone}.{s}"])).z)
        return low
    floor = base.P(0, 1538, 0).z
    drops = [floor - sole(p) for p in poses]
    if running:
        drops = [max(drops)] * len(drops)
    else:
        drops = [sum(drops[(i + k) % len(drops)] for k in (-1, 0, 1)) / 3 for i in range(len(drops))]
    for pose, drop in zip(poses, drops):
        for name in pose.at:
            if name != "root":
                pose.at[name] = pose.at[name] + Vector((0, 0, drop))
    # Velocidade do pé apoiado, para o jogo casar o passo com o chão.
    speeds = []
    for i, pose in enumerate(poses):
        after = poses[(i + 1) % len(poses)]
        s = min("LR", key=lambda k: pose.at[f"toe.{k}"].z)
        speeds.append(after.at[f"toe.{s}"].y - pose.at[f"toe.{s}"].y)
    speeds.sort()
    print("PASSO", clip, "metros por segundo (escala 1):", round(speeds[len(speeds) // 2] * FPS, 3))
    return poses


def recoil(aim):
    """Coice seco e volta amortecida."""
    poses = []
    for i in range(13):
        t = i / FPS
        push = min(1, i / 1.0) * math.exp(-t * 11) if i else 0
        poses.append(aim(0, kick=0.05 * push, climb=3.4 * push * (1 if i < 2 else math.cos((t - 0.03) * 9))))
    return poses


def animate(rig, path, scale):
    mocap = Mocap(path)
    walk = moving(mocap, "Walk_Loop", 36, 4, 0.004, False)
    run = moving(mocap, "Jog_Fwd_Loop", 22, 12, 0.012, True)
    mocap.close()
    record(rig, "Idle", [idle(i / 90) for i in range(91)], scale)
    record(rig, "Walk", walk + walk[:1], scale)
    record(rig, "Run", run + run[:1], scale)
    record(rig, "Aim", [stand_aim(i / 60) for i in range(61)], scale)
    record(rig, "Kneel", [kneel_aim(i / 60) for i in range(61)], scale)
    record(rig, "Fire", recoil(stand_aim), scale)
    record(rig, "FireKneel", recoil(kneel_aim), scale)
    for name, pose in (("Aim", stand_aim()), ("Kneel", kneel_aim())):
        tip = (pose.at["rifle"] + pose.R["rifle"] @ Vector((0, -0.8, -0.01))) * scale
        print("BOCA", name, "no Godot, frente em -Z:", tuple(round(v, 3) for v in (-tip.x, tip.z, tip.y)))
