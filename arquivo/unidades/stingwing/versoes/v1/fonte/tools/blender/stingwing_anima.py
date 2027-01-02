"""Esqueleto e animações da Stingwing.

Frente em +Y, direita em +X. Todos os ossos têm descanso sem rotação: a pose de cada um é só o giro em
relação à matriz. O balanço de quem boia vem da captura de movimento do soldado.glb (CC0), somado a poses
feitas aqui. Asas, cauda e antenas não têm animação gravada: o jogo as move, para cada uma ter o seu tempo.
"""
import math

import bpy
from mathutils import Matrix, Quaternion, Vector

FPS = 30
SIDE = {"L": -1, "R": 1}
PARENTS = {"hips": "root", "spine": "hips", "chest": "spine", "neck": "chest", "head": "neck", "tail": "chest"}
J = {"root": Vector(), "hips": Vector((0, 0.03, 1.02)), "spine": Vector((0, 0.045, 1.13)), "chest": Vector((0, 0.05, 1.3)),
     "neck": Vector((0, 0.035, 1.57)), "head": Vector((0, 0.05, 1.65)), "tail": Vector((0, -0.04, 1.36))}
LIMBS = {"shoulder": ("chest", (0.07, 0.04, 1.53)), "upper_arm": ("shoulder", (0.175, 0.045, 1.53)), "forearm": ("upper_arm", (0.226, 0.045, 1.26)),
         "hand": ("forearm", (0.285, 0.115, 0.995)), "thigh": ("hips", (0.10, 0.03, 0.97)), "shin": ("thigh", (0.137, 0.045, 0.575)),
         "foot": ("shin", (0.187, -0.02, 0.155)), "toe": ("foot", (0.2, 0.085, 0.05)),
         "wing_up": ("chest", (0.08, -0.05, 1.55)), "wing_low": ("chest", (0.07, -0.035, 1.37)), "antenna": ("head", (0.065, 0.22, 1.82))}
for _name, (_parent, (_x, _y, _z)) in LIMBS.items():
    for _s, _sign in SIDE.items():
        PARENTS[f"{_name}_{_s}"] = _parent if _parent in ("chest", "hips", "head") else f"{_parent}_{_s}"
        J[f"{_name}_{_s}"] = Vector((_x * _sign, _y, _z))
PARENTS["missile"] = "forearm_R"
J["missile"] = J["hand_R"].copy()
FINGERS = {s: Vector((-0.015 * k, 0.02, -0.19)).normalized() for s, k in SIDE.items()}
GONE = 0.01  # escala do que está escondido; zero quebraria a matriz


def turn(x=0, y=0, z=0):
    """Graus: x positivo levanta a frente, y tomba para a direita, z vira para a esquerda."""
    return Matrix.Rotation(math.radians(z), 3, "Z") @ Matrix.Rotation(math.radians(y), 3, "Y") @ Matrix.Rotation(math.radians(x), 3, "X")


def smooth(a, b, x):
    t = min(1.0, max(0.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def basis(a, b):
    a = a.normalized()
    b = (b - a * b.dot(a)).normalized()
    return Matrix((a, b, a.cross(b))).transposed()


def mix(a, b, k):
    return a.to_quaternion().slerp(b.to_quaternion(), k).to_matrix()


def limb(start, goal, names, pole):
    """Dois ossos até o alvo; pole diz para que lado a junta dobra."""
    a, b, c = (J[n] for n in names)
    first, second = b - a, c - b
    reach = goal - start
    length = min(reach.length, (first.length + second.length) * 0.998)
    way = reach.normalized()
    cosine = max(-1, min(1, (first.length ** 2 + length ** 2 - second.length ** 2) / (2 * first.length * length)))
    out = (pole - way * pole.dot(way)).normalized()
    middle = start + (way * cosine + out * math.sqrt(1 - cosine * cosine)) * first.length
    end = start + way * length
    # Dobradiça da matriz: o eixo lateral do corpo, que é por onde cotovelo e joelho dobram.
    hinge = Vector((1, 0, 0))
    bent = (middle - start).cross(end - middle)
    if bent.dot(hinge) < 0 and abs(bent.normalized().x) > 0.5:
        bent = -bent
    if bent.length < 1e-6:
        bent = hinge
    return basis(middle - start, bent) @ basis(first, hinge).transposed(), basis(end - middle, bent) @ basis(second, hinge).transposed()


class Pose:
    def __init__(self):
        self.R, self.at, self.size = {"root": Matrix.Identity(3)}, {"root": Vector()}, {"missile": GONE}

    def place(self, name, rotation):
        parent = PARENTS[name]
        self.at[name] = self.at[parent] + self.R[parent] @ (J[name] - J[parent])
        self.R[name] = rotation

    def trunk(self, offset, hips, chest, head):
        """Giros no mundo; a coluna e o pescoço ficam no meio do caminho."""
        self.at["hips"], self.R["hips"] = J["hips"] + Vector(offset), hips
        self.place("spine", mix(hips, chest, 0.5))
        self.place("chest", chest)
        self.place("neck", mix(chest, head, 0.5))
        self.place("head", head)
        for s in "LR":
            self.place(f"shoulder_{s}", chest)
            self.place(f"wing_up_{s}", chest)
            self.place(f"wing_low_{s}", chest)
        self.place("tail", chest)

    def point(self, name, child, way, sway=None):
        """Aponta o osso para uma direção do mundo, com o balanço da captura por cima."""
        rest = (FINGERS[name[-1]] if name.startswith("hand") else J[child] - J[name]).normalized()
        rotation = rest.rotation_difference(way.normalized()).to_matrix()
        self.place(name, sway @ rotation if sway else rotation)

    def arm(self, s, wrist, pole, hand=None):
        start = self.at[f"shoulder_{s}"] + self.R[f"shoulder_{s}"] @ (J[f"upper_arm_{s}"] - J[f"shoulder_{s}"])
        names = [f"{n}_{s}" for n in ("upper_arm", "forearm", "hand")]
        upper, fore = limb(start, wrist, names, pole)
        self.place(names[0], upper)
        self.place(names[1], fore)
        self.place(names[2], hand or fore)

    def finish(self):
        # O míssil aponta para onde os dedos apontavam.
        self.place("missile", self.R["forearm_R"])
        return self


class Sway:
    """Quanto cada membro de quem boia se afasta da própria média, na captura de movimento."""

    PARTS = {"upper_arm": "forearm", "forearm": "hand", "thigh": "shin", "shin": "foot"}

    def __init__(self, path, clip, count):
        before, actions = set(bpy.data.objects), set(bpy.data.actions)
        bpy.ops.import_scene.gltf(filepath=path)
        new = [o for o in bpy.data.objects if o not in before]
        added = [a for a in bpy.data.actions if a not in actions]
        rig = next(o for o in new if o.type == "ARMATURE")
        for track in list(rig.animation_data.nla_tracks):
            rig.animation_data.nla_tracks.remove(track)
        action = next(a for a in added if a.name.lower().startswith(clip.lower()))
        rig.animation_data.action = action
        if action.slots:
            rig.animation_data.action_slot = action.slots[0]
        first, last = action.frame_range
        self.count = count
        back = Matrix.Rotation(math.pi, 3, "Z")  # o soldado olha para -Y
        names = {b.name.replace("DEF-", "").replace(".", "_"): b.name for b in rig.data.bones}
        ways = {f"{n}_{s}": [] for n in self.PARTS for s in "LR"}
        for i in range(count):
            at = first + (last - first) * i / count
            bpy.context.scene.frame_set(int(at), subframe=at % 1)
            for n, child in self.PARTS.items():
                for s in "LR":
                    a, b = (rig.matrix_world @ rig.pose.bones[names[f"{k}_{s}"]].head for k in (n, child))
                    ways[f"{n}_{s}"].append((back @ (b - a)).normalized())
        print("CAPTURA", clip, round((last - first) / bpy.context.scene.render.fps, 2), "s")
        self.turns = {}
        for n, list_ in ways.items():
            mean = sum(list_, Vector()).normalized()
            self.turns[n] = [mean.rotation_difference(w) for w in list_]
            print("  balanço", n, round(max(math.degrees(q.angle) for q in self.turns[n])), "graus")
        for o in new:
            bpy.data.objects.remove(o)
        for a in added:
            bpy.data.actions.remove(a)

    def __call__(self, name, i, amount, most=22):
        q = self.turns[name][i % self.count]
        angle = min(math.degrees(q.angle) * amount, most)
        return Matrix.Rotation(math.radians(angle), 3, q.axis) if angle > 0.01 else Matrix.Identity(3)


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
            if n == "root" or n.startswith(("wing", "antenna")) or n == "tail":
                continue
            parent = PARENTS[n]
            spin = (pose.R[parent].transposed() @ pose.R[n]).to_quaternion()
            if n in last and last[n].dot(spin) < 0:
                spin.negate()
            last[n] = spin.copy()
            bone.rotation_quaternion = spin
            bone.keyframe_insert("rotation_quaternion", frame=frame)
            if n == "hips":
                bone.location = pose.at[n] - J[n]
                bone.keyframe_insert("location", frame=frame)
            if n in ("hand_R", "missile"):
                bone.scale = Vector((1, 1, 1)) * pose.size.get(n, 1)
                bone.keyframe_insert("scale", frame=frame)
    print("ANIMACAO", name, len(poses))
    track = rig.animation_data.nla_tracks.new()
    track.name = name
    track.strips.new(name, 0, action).name = name
    track.mute = True
    rig.animation_data.action = None


# ---------- poses ----------

# Dois jeitos de parar no ar; o jogo mistura os dois em doses diferentes para cada uma.
STANCES = [
    {"legs": (("R", (0.05, -0.05, -1), (0.03, -0.32, -1), (0.0, 0.05, -1)), ("L", (-0.16, 0.62, -1), (0.02, -0.62, -1), (0.02, -0.18, -1))),
     "arm": (0.52, -0.12, -1), "fore": (0.34, 0.62, -0.8), "late": 0.0, "lean": 0, "turn": 0},
    {"legs": (("L", (0.02, -0.3, -1), (0.06, -0.75, -1), (0.0, -0.5, -1)), ("R", (0.2, 0.3, -1), (-0.12, -0.9, -1), (-0.02, -0.5, -1))),
     "arm": (0.85, -0.3, -0.75), "fore": (0.45, 0.35, -0.95), "late": 1.1, "lean": -8, "turn": 9},
]


def hover(sway, i, stance=0, bob=1.0):
    """Parada no ar: uma perna solta, a outra dobrada, tudo atrasado em relação ao sobe e desce do quadril."""
    way = STANCES[stance]
    t = i / sway.count * math.tau
    wave = lambda lag, turns=2: math.sin(t * turns - lag - way["late"] * (turns == 1))
    pose = Pose()
    # O quadril sobe; o peito e a cabeça respondem depois.
    pose.trunk((0.018 * wave(0.4, 1), 0.012 * wave(1.2), 0.05 * bob * wave(0)),
               turn(x=6 + way["lean"] + 3 * wave(0.9), y=2.5 * wave(0.3, 1), z=way["turn"] + 4 * wave(0, 1)),
               turn(x=-3 + way["lean"] * 0.6 + 3.5 * wave(1.7), y=-2.5 * wave(0.8, 1), z=-5 * wave(0.6, 1)),
               turn(x=-4 + 2.5 * wave(2.5), y=2 * wave(1.4, 1), z=6 * wave(1.5, 1)))
    # Pernas: pontos opostos do balanço, pés para baixo.
    drag = 5 * wave(1.6)  # quando o corpo sobe, as pernas ficam
    for s, thigh, shin, foot in way["legs"]:
        lag = turn(x=-drag)
        pose.point(f"thigh_{s}", f"shin_{s}", lag @ Vector(thigh), sway(f"thigh_{s}", i, 0.35, 9))
        pose.point(f"shin_{s}", f"foot_{s}", turn(x=-drag * 1.8) @ Vector(shin), sway(f"shin_{s}", i, 0.4, 13))
        pose.point(f"foot_{s}", f"toe_{s}", turn(x=-drag * 2.2) @ Vector(foot), sway(f"shin_{s}", i - 4, 0.3, 9))
        pose.place(f"toe_{s}", pose.R[f"foot_{s}"] @ turn(x=-8))
    # Braços abertos e leves, cotovelos dobrados, mãos por último.
    for s, k in SIDE.items():
        lift = 5 * wave(2.0 + 0.3 * k)
        pose.point(f"upper_arm_{s}", f"forearm_{s}", turn(y=-lift * k) @ Vector((way["arm"][0] * k, *way["arm"][1:])), sway(f"upper_arm_{s}", i, 0.3, 11))
        pose.point(f"forearm_{s}", f"hand_{s}", turn(y=-lift * 1.6 * k) @ Vector((way["fore"][0] * k, *way["fore"][1:])), sway(f"forearm_{s}", i, 0.35, 14))
        hand = mix(pose.R[f"forearm_{s}"], pose.R[f"forearm_{s}"] @ turn(x=14 + 10 * wave(3.0), y=-8 * k), 1)
        pose.place(f"hand_{s}", hand)
    return pose.finish()


def flight(sway, i, stance=0):
    """Avançando: corpo deitado para a frente, pernas para trás, cabeça erguida."""
    t = i / sway.count * math.tau
    bent, late = ("L", 0) if stance == 0 else ("R", 1.3)
    wave = lambda lag, turns=2: math.sin(t * turns - lag - late * (turns == 1))
    pose = Pose()
    pose.trunk((0.012 * wave(0.4, 1), 0, 0.03 * wave(0)), turn(x=-42 + 2.5 * wave(0.9), y=3 * wave(0.3, 1), z=3 * wave(0, 1)),
               turn(x=-30 + 3 * wave(1.7), y=-2.5 * wave(0.8, 1), z=-3 * wave(0.6, 1)), turn(x=-8 + 2 * wave(2.5), z=4 * wave(1.5, 1)))
    for s, k in SIDE.items():
        beat = 6 * wave(1.6 + (0.9 if s == bent else 0))
        bend = (0.35 if stance == 0 else 0.6) if s == bent else 0.0
        pose.point(f"thigh_{s}", f"shin_{s}", turn(x=beat) @ Vector((0.08 * k, -0.75 + bend, -1)), sway(f"thigh_{s}", i, 0.25, 7))
        pose.point(f"shin_{s}", f"foot_{s}", turn(x=beat * 1.7) @ Vector((0.03 * k, -1.5 - bend, -0.75)), sway(f"shin_{s}", i, 0.3, 10))
        pose.point(f"foot_{s}", f"toe_{s}", turn(x=beat * 2) @ Vector((0, -1, -0.62)))
        pose.place(f"toe_{s}", pose.R[f"foot_{s}"])
        pose.point(f"upper_arm_{s}", f"forearm_{s}", turn(y=-4 * k * wave(2)) @ (Vector((0.42 * k, -0.62, -0.75)) if stance == 0 else Vector((0.7 * k, -0.25, -0.9))), sway(f"upper_arm_{s}", i, 0.2, 8))
        pose.point(f"forearm_{s}", f"hand_{s}", turn(y=-6 * k * wave(2.5)) @ (Vector((0.22 * k, -0.45, -0.85)) if stance == 0 else Vector((0.3 * k, 0.1, -1))), sway(f"forearm_{s}", i, 0.25, 10))
        pose.place(f"hand_{s}", pose.R[f"forearm_{s}"] @ turn(x=-12 + 6 * wave(3)))
    return pose.finish()


CHARGE = 27  # quadros até o disparo; o mesmo número de passos de windupTicks


def shoot(sway, i):
    """Segura o punho direito, a mão vira míssil, dispara com tranco e a mão se refaz."""
    base = hover(sway, 0)
    up = smooth(0, 11, i) * (1 - smooth(48, 66, i))
    left = smooth(3, 13, i) * (1 - smooth(37, 54, i))
    since = i - CHARGE
    kick = math.exp(-since * 0.17) * math.cos(since * 0.3) if since >= 0 else 0
    # Antes do tiro o corpo recolhe e treme, segurando a força.
    strain = smooth(14, CHARGE, i) if since < 0 else 0
    shake = strain * math.sin(i * 2.6) * 0.8
    pose = Pose()
    chest = mix(base.R["chest"], turn(x=-7 - 3 * strain + 13 * kick + shake, y=-4 * kick, z=16 + 5 * strain - 15 * kick), up)
    head = mix(base.R["head"], turn(x=-6 + 7 * kick, y=5, z=2 + 3 * kick), up)
    pose.trunk((0, 0, base.at["hips"].z - J["hips"].z), base.R["hips"], chest, head)
    shoulder = pose.at["shoulder_R"] + pose.R["shoulder_R"] @ (J["upper_arm_R"] - J["shoulder_R"])
    aim = shoulder + Vector((-0.09, 0.51 - 0.03 * strain - 0.17 * kick, -0.02 + 0.09 * kick + 0.002 * shake))
    lifted = Pose()
    lifted.R, lifted.at = dict(pose.R), dict(pose.at)
    lifted.arm("R", aim, Vector((0.7, 0, -0.8)))
    grip = lifted.at["hand_R"] + lifted.R["forearm_R"] @ ((J["forearm_R"] - J["hand_R"]).normalized() * 0.09) + Vector((-0.045, -0.05, -0.05))
    lifted.arm("L", grip, Vector((-0.75, 0.1, -0.8)))
    # Mão esquerda por baixo, dedos cruzando o punho direito.
    lifted.place("hand_L", basis(Vector((0.8, 0.45, 0.35)), Vector((0, 0.5, -1))) @ basis(FINGERS["L"], Vector((0, 1, 0))).transposed())
    for s, k in (("R", up), ("L", left)):
        for n in ("upper_arm", "forearm", "hand"):
            pose.place(f"{n}_{s}", mix(base.R[f"{n}_{s}"], lifted.R[f"{n}_{s}"], k))
    for s in "LR":
        for n in ("thigh", "shin", "foot", "toe"):
            pose.place(f"{n}_{s}", base.R[f"{n}_{s}"])
    # A mão encolhe enquanto o míssil cresce no lugar; depois do tiro ela brota de novo.
    back = smooth(38, 48, i)
    pose.size["hand_R"] = max(GONE, 1 - smooth(12, 18, i) if i < 30 else back + 0.18 * math.sin(math.pi * smooth(43, 52, i)))
    pose.finish()
    grow = smooth(14, 21, i)
    pose.size["missile"] = max(GONE, grow + 0.2 * math.sin(math.pi * smooth(17, 24, i))) if since < 0 else GONE
    spin = Matrix.Rotation((1 - grow) * math.radians(300), 3, pose.R["forearm_R"] @ (J["hand_R"] - J["forearm_R"]).normalized())
    pose.R["missile"] = spin @ pose.R["forearm_R"]
    return pose


def animate(rig, path):
    # Duas ondas de sobe e desce por volta.
    sway = Sway(path, "Swim_Idle_Loop", 108)
    record(rig, "Hover", [hover(sway, i) for i in range(109)])
    record(rig, "HoverB", [hover(sway, i, 1) for i in range(109)])
    record(rig, "Fly", [flight(sway, i) for i in range(109)])
    record(rig, "FlyB", [flight(sway, i, 1) for i in range(109)])
    poses = [shoot(sway, i) for i in range(68)]
    record(rig, "Shoot", poses)
    ready = poses[CHARGE - 1]
    tip = ready.at["missile"]
    print("BOCA no Godot, frente em -Z:", tuple(round(v, 3) for v in (tip.x, tip.z, -tip.y)))


def preview(rig, body, rocket, folder):
    scene = bpy.context.scene
    camera = bpy.data.objects.new("c", bpy.data.cameras.new("c"))
    scene.collection.objects.link(camera)
    scene.camera = camera
    camera.data.type, camera.data.ortho_scale = "ORTHO", 2.7
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.color_type, scene.display.shading.light = "TEXTURE", "STUDIO"
    scene.render.resolution_x, scene.render.resolution_y = 420, 420
    world = bpy.data.worlds.new("w")
    world.color = (0.25, 0.27, 0.3)
    scene.world = world
    way = (J["hand_R"] - J["forearm_R"]).normalized()
    turned = Vector((0, 1, 0)).rotation_difference(way).to_matrix().to_4x4()
    for name, frames in (("Hover", (0, 27)), ("HoverB", (0, 27, 81)), ("Fly", (0, 27)), ("FlyB", (0, 27)), ("Shoot", (12, 25, 36))):
        for track in rig.animation_data.nla_tracks:
            track.mute = track.name != name
        for frame in frames:
            scene.frame_set(frame)
            rocket.matrix_world = rig.pose.bones["missile"].matrix @ Matrix.Translation(way * 0.1) @ turned
            for view, offset in (("a", (2.5, 4, 1.2)), ("b", (5, 0, 0.3))):
                middle = Vector((0, 0, 1))
                camera.location = middle + Vector(offset)
                camera.rotation_euler = (middle - camera.location).to_track_quat("-Z", "Y").to_euler()
                scene.render.filepath = f"{folder}/{name}_{frame:02d}{view}.png"
                bpy.ops.render.render(write_still=True)
