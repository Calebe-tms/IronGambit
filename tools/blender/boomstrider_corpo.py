"""Corpo do Boomstrider: volumes que se fundem (campo de distância) e viram uma malha só.

Frente em +Y, direita em +X, em metros. Só o lado direito é descrito; o esquerdo é o espelho.
"""
import bpy
import numpy as np
import openvdb

STEP = 0.005  # tamanho do grão da escultura
LOW, HIGH = np.array((0.0, -0.75, -0.03)), np.array((0.80, 0.75, 3.05))
ZONES = ("pele", "carne", "chifre", "osso", "olho", "garganta", "favo")

solids, holes, paints = [], [], []


class Tube:
    """Fio de esferas ao longo de uma curva. bones: um osso, ou um por ponto."""

    def __init__(self, points, radii, bones, zone="pele", k=0.03, squash=(1, 1, 1), rounds=4):
        p, r = np.array(points, float), np.array(radii, float)
        names = [bones] * len(p) if isinstance(bones, str) else list(bones)
        zones = [zone] * len(p) if isinstance(zone, str) else list(zone)
        if len(p) > 2 and rounds > 1:
            p, r, names, zones = self.curve(p, r, names, zones, rounds)
        self.p, self.r, self.names, self.zones, self.k = p, r, names, zones, k
        self.squash = np.array(squash, float)

    @staticmethod
    def curve(p, r, names, zones, n):
        """Catmull-Rom, para as curvas não terem quinas."""
        ends = np.vstack((2 * p[0] - p[1], p, 2 * p[-1] - p[-2]))
        out, radius, who, tone = [], [], [], []
        for i in range(len(p) - 1):
            a, b, c, d = ends[i:i + 4]
            for j in range(n):
                t = j / n
                out.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
                radius.append(r[i] + (r[i + 1] - r[i]) * t)
                near = i if t < 0.5 else i + 1
                who.append(names[near])
                tone.append(zones[near])
        return np.array(out + [p[-1]]), np.array(radius + [r[-1]]), who + [names[-1]], tone + [zones[-1]]

    def segments(self):
        if len(self.p) == 1:
            yield self.p[0], self.p[0], self.r[0], self.r[0], self.names[0], self.zones[0]
        for i in range(len(self.p) - 1):
            yield self.p[i], self.p[i + 1], self.r[i], self.r[i + 1], self.names[i], self.zones[i]

    def distance(self, x, y, z, a, b, ra, rb):
        sx, sy, sz = self.squash
        dx, dy, dz = (b - a) / self.squash
        px, py, pz = (x - a[0]) / sx, (y - a[1]) / sy, (z - a[2]) / sz
        length = dx * dx + dy * dy + dz * dz
        t = np.clip((px * dx + py * dy + pz * dz) / length, 0, 1) if length > 1e-12 else 0.0
        d = np.sqrt((px - dx * t) ** 2 + (py - dy * t) ** 2 + (pz - dz * t) ** 2) - (ra + (rb - ra) * t)
        return d * min(self.squash)


def add(*args, **kw):
    solids.append(Tube(*args, **kw))


def ball(at, r, bone, zone="pele", k=0.03, squash=(1, 1, 1)):
    solids.append(Tube([at], [r], bone, zone, k, squash))


def cut(points, radii, k=0.015, zone="garganta"):
    holes.append(Tube(points, radii, "", zone, k))


def ring(center, normal, radius, thick, bone, zone, k=0.012, count=18, wave=0.0):
    n = np.array(normal, float)
    n /= np.linalg.norm(n)
    u = np.cross(n, (0, 0, 1))
    u /= np.linalg.norm(u)
    v = np.cross(n, u)
    turn = np.linspace(0, 2 * np.pi, count + 1)
    points = [np.array(center) + (u * np.cos(a) + v * np.sin(a)) * radius * (1 + wave * np.sin(a * 5)) for a in turn]
    solids.append(Tube(points, [thick * (1 + 2 * wave * np.sin(a * 3)) for a in turn], bone, zone, k, rounds=1))


def describe():
    # ---------- tronco ----------
    add([(0, -0.02, 1.29), (0, -0.015, 1.38), (0, 0, 1.48), (0, 0.01, 1.62), (0, 0.02, 1.80), (0, 0.02, 1.95), (0, 0, 2.08)],
        [0.070, 0.092, 0.082, 0.080, 0.128, 0.148, 0.116], ["hips", "hips", "spine", "spine", "chest", "chest", "chest"], squash=(1.25, 1, 1), k=0.04)
    add([(0, 0.155, 2.05), (0, 0.172, 1.95), (0, 0.145, 1.78)], [0.020, 0.024, 0.016], "chest", k=0.03)
    for i in range(6):
        z, w = 2.015 - i * 0.062, (0.86, 0.97, 1.0, 0.95, 0.84, 0.70)[i]
        add([(0.018, 0.148 * w + 0.008, z), (0.100 * w, 0.118 * w + 0.010, z - 0.028), (0.170 * w, 0.02, z - 0.030), (0.138 * w, -0.082 * w, z + 0.015), (0.03, -0.118 * w, z + 0.05)],
            [0.010, 0.0135, 0.0135, 0.0125, 0.009], "chest" if i < 5 else "spine", k=0.020)
    for i in range(4):
        ball((0.034, 0.066 + 0.004 * abs(i - 1), 1.71 - i * 0.062), 0.034, "spine", k=0.012, squash=(1, 0.7, 0.85))
    add([(0.085, 0.045, 1.76), (0.090, 0.035, 1.60), (0.105, 0.03, 1.46)], [0.026, 0.024, 0.022], "spine", k=0.025)
    # Quadril com o osso à mostra.
    add([(0.085, 0.055, 1.44), (0.150, 0.025, 1.485), (0.172, -0.045, 1.455), (0.135, -0.10, 1.38)], [0.022, 0.034, 0.036, 0.028], "hips", "osso", k=0.022)
    add([(0, 0.055, 1.42), (0, 0.045, 1.30), (0, 0.0, 1.22)], [0.04, 0.042, 0.03], "hips", k=0.03)
    # Vértebras saltadas, do quadril ao pescoço.
    back = [(1.34, -0.125), (1.48, -0.092), (1.62, -0.072), (1.80, -0.108), (1.95, -0.130), (2.08, -0.112), (2.18, -0.045), (2.30, 0.022), (2.42, 0.055), (2.52, 0.068)]
    for z in np.arange(1.34, 2.52, 0.058):
        y = np.interp(z, [b[0] for b in back], [b[1] for b in back])
        bone = "hips" if z < 1.46 else "spine" if z < 1.72 else "chest" if z < 2.14 else "neck" if z < 2.34 else "neck_up"
        size = 0.024 if z < 2.14 else 0.017
        add([(0, y + 0.01, z), (0, y - size * 1.1, z - 0.018)], [size, size * 0.45], bone, "osso", k=0.012)
    # ---------- pescoço ----------
    add([(0, 0.02, 2.08), (0, 0.06, 2.22), (0, 0.105, 2.38), (0, 0.13, 2.55)], [0.092, 0.056, 0.046, 0.052], ["chest", "neck", "neck_up", "head"], k=0.035)
    add([(0.075, 0.09, 2.10), (0.034, 0.105, 2.26), (0.028, 0.142, 2.42), (0.040, 0.16, 2.52)], [0.013, 0.014, 0.013, 0.012], ["chest", "neck", "neck_up", "head"], k=0.012)
    add([(0.10, 0.02, 2.12), (0.046, 0.05, 2.28), (0.042, 0.09, 2.46)], [0.022, 0.014, 0.014], ["chest", "neck", "neck_up"], k=0.014)
    # ---------- cabeça ----------
    add([(0, 0.05, 2.635), (0, 0.17, 2.610), (0, 0.28, 2.572), (0, 0.42, 2.515), (0, 0.55, 2.452), (0, 0.67, 2.385)], [0.078, 0.082, 0.057, 0.036, 0.022, 0.006],
        "head", ["pele", "pele", "pele", "pele", "chifre", "chifre"], k=0.02)
    add([(0, 0.12, 2.665), (0, -0.04, 2.745), (0, -0.20, 2.845), (0, -0.37, 2.975)], [0.060, 0.050, 0.033, 0.006], "head", ["pele", "pele", "pele", "osso"], k=0.03, squash=(0.72, 1, 1))
    add([(0, 0.11, 2.545), (0, 0.27, 2.503), (0, 0.42, 2.452), (0, 0.55, 2.402), (0, 0.63, 2.366)], [0.046, 0.033, 0.021, 0.013, 0.005],
        ["head", "jaw", "jaw", "jaw", "jaw"], ["pele", "pele", "pele", "chifre", "chifre"], k=0.004)
    add([(0.030, 0.31, 2.603), (0.068, 0.235, 2.642), (0.082, 0.16, 2.665), (0.066, 0.06, 2.672)], [0.010, 0.016, 0.018, 0.014], "head", k=0.014)
    add([(0.050, 0.27, 2.560), (0.076, 0.19, 2.553), (0.066, 0.09, 2.548)], [0.010, 0.016, 0.018], "head", k=0.016)
    cut([(0.074, 0.180, 2.612)], [0.031], k=0.008, zone="pele")
    solids.append(Tube([(0.0665, 0.180, 2.612)], [0.0285], "head", "olho", 0.0005))
    ring((0.080, 0.180, 2.612), (1, 0.25, 0.05), 0.033, 0.0075, "head", "pele", k=0.006)
    ball((0.046, 0.055, 2.607), 0.036, "head", k=0.02)
    cut([(0.100, 0.055, 2.607)], [0.034], k=0.006, zone="favo")
    ring((0.075, 0.055, 2.607), (1, -0.15, 0.05), 0.033, 0.009, "head", "pele", k=0.012)
    cut([(0.036, 0.375, 2.552), (0.034, 0.345, 2.562)], [0.006, 0.009], k=0.005)
    # ---------- braço ----------
    add([(0.13, 0.0, 2.075), (0.225, 0.0, 2.085), (0.285, 0.0, 2.045)], [0.06, 0.066, 0.058], ["chest", "chest", "upper_arm"], k=0.035)
    add([(0.015, 0.148, 2.075), (0.12, 0.135, 2.115), (0.235, 0.05, 2.120)], [0.013, 0.015, 0.018], "chest", k=0.028)
    add([(0.05, 0.125, 2.01), (0.15, 0.115, 2.03), (0.255, 0.035, 2.035)], [0.056, 0.060, 0.040], "chest", k=0.04)
    add([(0.285, 0.0, 2.045), (0.375, -0.025, 1.86), (0.475, -0.055, 1.655)], [0.055, 0.040, 0.030], "upper_arm", k=0.025)
    add([(0.290, 0.040, 2.00), (0.375, 0.022, 1.86), (0.452, -0.025, 1.71)], [0.024, 0.034, 0.014], "upper_arm", k=0.012)
    add([(0.315, -0.045, 1.99), (0.400, -0.066, 1.84), (0.475, -0.085, 1.68)], [0.024, 0.030, 0.016], "upper_arm", k=0.012)
    ball((0.482, -0.078, 1.648), 0.033, "forearm", "osso", k=0.02)
    add([(0.475, -0.055, 1.655), (0.520, -0.010, 1.54), (0.575, 0.060, 1.38), (0.620, 0.120, 1.24)], [0.032, 0.040, 0.028, 0.024], "forearm", k=0.02)
    add([(0.500, 0.0, 1.60), (0.540, 0.045, 1.49), (0.600, 0.115, 1.29)], [0.018, 0.024, 0.011], "forearm", k=0.010)
    ball((0.622, 0.112, 1.245), 0.029, "hand", "osso", k=0.015)
    add([(0.620, 0.120, 1.24), (0.638, 0.150, 1.17), (0.648, 0.170, 1.12)], [0.024, 0.031, 0.030], "hand", k=0.02, squash=(0.8, 1.2, 1))
    for knuckle, middle, tip, hook, point in (
            ((0.635, 0.205, 1.115), (0.628, 0.255, 1.020), (0.612, 0.262, 0.935), (0.596, 0.240, 0.855), (0.572, 0.190, 0.790)),
            ((0.658, 0.172, 1.105), (0.676, 0.205, 1.000), (0.674, 0.206, 0.905), (0.662, 0.180, 0.820), (0.636, 0.128, 0.755)),
            ((0.660, 0.128, 1.115), (0.702, 0.120, 1.025), (0.710, 0.112, 0.940), (0.698, 0.088, 0.860), (0.672, 0.042, 0.800))):
        add([(0.640, 0.155, 1.16), knuckle, middle, tip], [0.015, 0.0175, 0.0145, 0.0140], ["hand", "claw", "claw", "claw"], k=0.012, rounds=3)
        ball(knuckle, 0.0195, "claw", "osso", k=0.008)
        ball(middle, 0.0165, "claw", "osso", k=0.008)
        add([tip, hook, point], [0.0155, 0.0115, 0.0035], "claw", "chifre", k=0.005)
    # ---------- perna ----------
    add([(0.115, -0.01, 1.36), (0.150, 0.03, 1.20), (0.175, 0.10, 1.02), (0.190, 0.145, 0.89)], [0.088, 0.086, 0.060, 0.042], "thigh", k=0.035)
    add([(0.165, 0.055, 1.38), (0.200, 0.115, 1.20), (0.200, 0.160, 1.04), (0.192, 0.178, 0.92)], [0.040, 0.050, 0.040, 0.020], "thigh", k=0.014)
    add([(0.205, -0.02, 1.36), (0.225, 0.045, 1.19), (0.212, 0.115, 1.00)], [0.036, 0.042, 0.022], "thigh", k=0.014)
    add([(0.115, -0.085, 1.34), (0.150, -0.050, 1.16), (0.178, 0.055, 0.96), (0.186, 0.10, 0.86)], [0.050, 0.050, 0.028, 0.016], "thigh", k=0.016)
    add([(0.070, 0.02, 1.30), (0.105, 0.055, 1.12), (0.155, 0.125, 0.94)], [0.036, 0.036, 0.018], "thigh", k=0.016)
    ball((0.191, 0.180, 0.885), 0.038, "shin", "osso", k=0.02, squash=(1, 0.8, 1.2))
    add([(0.190, 0.145, 0.880), (0.193, 0.075, 0.73), (0.197, -0.030, 0.53), (0.200, -0.120, 0.345)], [0.042, 0.038, 0.029, 0.027], "shin", k=0.02)
    add([(0.190, 0.090, 0.850), (0.195, 0.000, 0.71), (0.199, -0.080, 0.55), (0.200, -0.140, 0.39)], [0.024, 0.042, 0.022, 0.012], "shin", k=0.012)
    add([(0.205, 0.140, 0.82), (0.216, 0.070, 0.68), (0.210, -0.030, 0.50)], [0.018, 0.022, 0.010], "shin", k=0.010)
    ball((0.200, -0.122, 0.340), 0.036, "foot", "osso", k=0.016)
    add([(0.200, -0.125, 0.345), (0.200, -0.185, 0.355), (0.200, -0.225, 0.390)], [0.026, 0.017, 0.006], "foot", ["osso", "chifre", "chifre"], k=0.012)
    # Lâmina: desce do tornozelo, apoia e se curva para cima, como a prótese de um corredor.
    add([(0.200, -0.120, 0.335), (0.200, -0.095, 0.205), (0.200, -0.035, 0.085), (0.200, 0.100, 0.036), (0.200, 0.270, 0.052), (0.200, 0.410, 0.140), (0.200, 0.475, 0.265)],
        [0.030, 0.032, 0.046, 0.035, 0.029, 0.018, 0.0045], "foot", ["osso", "chifre", "chifre", "chifre", "chifre", "chifre", "chifre"], k=0.012, squash=(0.85, 1, 1))
    add([(0.200, -0.050, 0.110), (0.200, -0.110, 0.052), (0.200, -0.165, 0.030)], [0.036, 0.026, 0.010], "foot", "chifre", k=0.012)
    for x in (0.180, 0.220):
        add([(x, -0.112, 0.31), (x, -0.075, 0.19), (x, 0.01, 0.085)], [0.010, 0.011, 0.007], "foot", ["osso", "chifre", "chifre"], k=0.008)
    # ---------- jatos de carne ----------
    way = [(0.330, 0.085, 2.255), (0.340, -0.050, 2.275), (0.360, -0.220, 2.235), (0.385, -0.335, 2.040), (0.405, -0.395, 1.800), (0.425, -0.435, 1.560), (0.440, -0.465, 1.350)]
    size = [0.118, 0.166, 0.186, 0.146, 0.092, 0.060, 0.041]
    who = ["pod", "pod", "pod", "pod", "pod_tail", "pod_tail", "pod_tail"]
    add(way, size, who, ["pele", "pele", "pele", "pele", "carne", "carne", "chifre"], k=0.03, squash=(0.95, 1, 1))
    # Gomos ao longo do jato.
    for angle in np.radians((-20, 25, 70, 115, 160, 205, 250)):
        points = []
        for (x, y, z), r, tilt in zip(way[:6], size, (0.05, 0.0, -0.35, -0.9, -1.1, -1.25)):
            up = np.array((0, np.sin(-tilt), np.cos(tilt)))
            points.append(np.array((x, y, z)) + (np.array((1, 0, 0)) * np.cos(angle) * 0.95 + up * np.sin(angle)) * r * 0.90)
        low = np.sin(angle) < 0.2
        add(points, [0.026, 0.038, 0.044, 0.036, 0.024, 0.014], who[:6], "carne" if low else ["pele", "pele", "pele", "pele", "carne", "carne"], k=0.007)
    ring((0.330, 0.105, 2.255), (0.05, 1, 0.08), 0.108, 0.027, "pod", "carne", k=0.014, count=30, wave=0.07)
    cut([(0.328, 0.20, 2.262), (0.334, 0.06, 2.262), (0.345, -0.08, 2.265), (0.355, -0.20, 2.240)], [0.092, 0.086, 0.066, 0.030], k=0.018)
    cut([(0.444, -0.485, 1.285), (0.436, -0.458, 1.400), (0.428, -0.440, 1.500)], [0.034, 0.027, 0.010], k=0.010)
    # Tendões que prendem os jatos ao peito e às costas.
    for points, radii in (
            ([(0.285, 0.10, 2.155), (0.205, 0.125, 2.115), (0.105, 0.150, 2.050)], [0.022, 0.013, 0.010]),
            ([(0.255, 0.09, 2.200), (0.165, 0.105, 2.150), (0.060, 0.120, 2.110)], [0.022, 0.014, 0.010]),
            ([(0.350, 0.09, 2.145), (0.330, 0.070, 2.070), (0.300, 0.045, 1.990)], [0.020, 0.012, 0.009]),
            ([(0.300, 0.10, 2.145), (0.265, 0.095, 2.060), (0.195, 0.100, 1.960)], [0.018, 0.011, 0.008]),
            ([(0.400, 0.05, 2.150), (0.375, 0.020, 2.040), (0.350, -0.010, 1.930)], [0.018, 0.011, 0.007]),
            ([(0.260, -0.14, 2.200), (0.150, -0.110, 2.120), (0.030, -0.090, 2.060)], [0.070, 0.052, 0.040]),
            ([(0.300, -0.26, 2.080), (0.190, -0.170, 1.980), (0.060, -0.115, 1.880)], [0.042, 0.026, 0.018]),
            ([(0.330, -0.34, 1.960), (0.220, -0.190, 1.850), (0.090, -0.100, 1.760)], [0.026, 0.015, 0.011])):
        add(points, radii, ["pod", "chest", "chest"], "carne", k=0.018)
    # Só pintura: raiz escura da garganta e rosado em volta dos jatos.
    paints.append(Tube([(0.330, 0.105, 2.262), (0.334, 0.06, 2.262), (0.345, -0.08, 2.265), (0.355, -0.20, 2.240)], [0.092, 0.092, 0.074, 0.040], "", "garganta"))
    paints.append(Tube([(0.442, -0.478, 1.320), (0.428, -0.440, 1.500)], [0.030, 0.014], "", "garganta"))
    paints.append(Tube([(0.094, 0.055, 2.607)], [0.035], "", "favo"))


def field():
    count = np.round((HIGH - LOW) / STEP).astype(int) + 1
    values = np.full(count, 0.05, np.float32)
    axes = [LOW[i] + np.arange(count[i]) * STEP for i in range(3)]

    def apply(tube, carve):
        # Primeiro o tubo inteiro, depois a fusão com o corpo: assim as emendas do tubo não engordam.
        margin = max(tube.r) * max(tube.squash) + 0.05 + tube.k
        lo = np.maximum(((tube.p.min(0) - margin - LOW) / STEP).astype(int), 0)
        hi = np.minimum(((tube.p.max(0) + margin - LOW) / STEP).astype(int) + 1, count)
        box = tuple(slice(a, b) for a, b in zip(lo, hi))
        x, y, z = np.meshgrid(*(axes[i][box[i]].astype(np.float32) for i in range(3)), indexing="ij", sparse=True)
        d = None
        for a, b, ra, rb, _, _ in tube.segments():
            part = tube.distance(x, y, z, a, b, ra, rb)
            d = part if d is None else np.minimum(d, part)
        old = values[box]
        if carve:
            d, k = -d, tube.k
            h = np.clip(0.5 - 0.5 * (old - d) / k, 0, 1)
            values[box] = old + (d - old) * h + k * h * (1 - h)
        else:
            k = tube.k
            h = np.clip(0.5 + 0.5 * (old - d) / k, 0, 1)
            values[box] = old + (d - old) * h - k * h * (1 - h)

    # O olho entra depois do buraco dele.
    late = [s for s in solids if "olho" in s.zones]
    for s in solids:
        if s not in late:
            apply(s, False)
    for h in holes:
        apply(h, True)
    for s in late:
        apply(s, False)
    return values


def sculpt(name):
    values = field()
    whole = np.concatenate((values[:0:-1], values), axis=0)
    grid = openvdb.FloatGrid(0.05)
    grid.copyFromArray(np.clip(whole, -0.05, 0.05).astype(np.float32))
    points, quads = grid.convertToQuads(0.0)
    points = np.asarray(points, float) * STEP + np.array((-(values.shape[0] - 1) * STEP, LOW[1], LOW[2]))
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(points.tolist(), [], np.asarray(quads)[:, ::-1].tolist())
    mesh.update()
    thing = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(thing)
    if signed_volume(mesh) < 0:
        mesh.flip_normals()
    for polygon in mesh.polygons:
        polygon.use_smooth = True
    return thing


def signed_volume(mesh):
    p = np.empty(len(mesh.vertices) * 3)
    mesh.vertices.foreach_get("co", p)
    p = p.reshape(-1, 3)
    mesh.calc_loop_triangles()
    t = np.empty(len(mesh.loop_triangles) * 3, int)
    mesh.loop_triangles.foreach_get("vertices", t)
    a, b, c = (p[t.reshape(-1, 3)[:, i]] for i in range(3))
    return float(np.einsum("ij,ij->i", a, np.cross(b, c)).sum() / 6)


def nearest(points, tubes, key):
    """Distância de cada ponto ao volume mais próximo de cada nome."""
    x, y, z = np.abs(points[:, 0]), points[:, 1], points[:, 2]
    found = {}
    for tube in tubes:
        for a, b, ra, rb, bone, zone in tube.segments():
            name = bone if key == "bone" else zone
            d = tube.distance(x, y, z, a, b, ra, rb)
            found[name] = np.minimum(found[name], d) if name in found else d
    return found


def coords(mesh):
    p = np.empty(len(mesh.vertices) * 3)
    mesh.vertices.foreach_get("co", p)
    return p.reshape(-1, 3)


def zone_colors(thing):
    """Quanto cada ponto é de cada matéria, em atributos que a pintura lê."""
    points = coords(thing.data)
    found = nearest(points, solids, "zone")
    shares = np.stack([np.exp(-np.maximum(found.get(z, np.full(len(points), 9.0)), -0.02) / 0.006) for z in ZONES])
    shares /= shares.sum(0)
    # A pintura cobre o que houver embaixo.
    for name, d in nearest(points, paints, "zone").items():
        cover = np.clip(1 - d / 0.010, 0, 1)
        shares *= 1 - cover
        shares[ZONES.index(name)] += cover
    for name, share in zip(ZONES, shares):
        layer = thing.data.attributes.new("z_" + name, "FLOAT", "POINT")
        layer.data.foreach_set("value", share.astype(np.float32))


def bone_weights(thing, sided):
    points = coords(thing.data)
    found = nearest(points, solids, "bone")
    names = list(found)
    d = np.stack([found[n] for n in names])
    w = np.exp(-(d - d.min(0)) / 0.017)
    order = np.argsort(-w, axis=0)[:4]
    groups = {}
    for i in range(len(points)):
        side = "R" if points[i, 0] > 0 else "L"
        best = [(names[j], w[j, i]) for j in order[:, i] if w[j, i] > 0.02]
        total = sum(v for _, v in best)
        for n, v in best:
            bone = f"{n}_{side}" if n in sided else n
            group = groups.get(bone) or groups.setdefault(bone, thing.vertex_groups.new(name=bone))
            group.add([i], v / total, "REPLACE")
