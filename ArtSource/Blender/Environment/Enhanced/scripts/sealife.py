"""Seabed plants and animals, the wreck, fish, and the merged seabed and dune fields.

Fields are laid out from the positions of the old objects (beach_layout.tsv, exported from the original scene) so the new
seabed has the same plan. Each field covers 40 m squares, one mesh per square.
"""
import bpy, math, random, os, csv
import numpy as np
from mathutils import Vector, Matrix, Quaternion
import ecokit, beach as B
from ecokit import Kit, Template
from nature import leafblade

TAU = 2 * math.pi
CELL = 40.0
LAYOUT = os.path.join(ecokit.ART, "layouts", "beach_layout.tsv")


def strip(k, pts, widths, side, col, shade, jitter=.3):
    """Flat ribbon seen from both sides."""
    v = []
    for p, w in zip(pts, widths): v += [Vector(p) - Vector(side) * w, Vector(p) + Vector(side) * w]
    B.two_sided(k, v, [[2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2] for i in range(len(pts) - 1)], col, shade, jitter, -.7)


def kelp(seed, dark):
    """Tall kelp, 1 unit high: a stem with broad waved leaves and float bulbs."""
    k = Kit(seed); rng = random.Random(seed); a0 = rng.uniform(0, TAU); path = [(.03 * math.sin(4 * t + a0), .03 * math.cos(3 * t + a0), t) for t in (0, .25, .5, .75, 1)]
    k.tube(path, [.016, .014, .012, .010, .004], "kelp", 3, sides=4, caps=(False, False))
    for i in range(9):
        t = .12 + .85 * i / 9; a = a0 + i * 2.4; o = Vector((math.cos(a), math.sin(a), 0)); s = Vector((-o.y, o.x, 0)); p = Vector((.03 * math.sin(4 * t + a0), .03 * math.cos(3 * t + a0), t)); L = rng.uniform(.20, .30) * (1.1 - .5 * t)
        strip(k, [p, p + o * L * .35 + Vector((0, 0, .06)), p + o * L * .75 + Vector((0, 0, .10)), p + o * L + Vector((0, 0, .075))], [.008, .034, .030, .002], s, "seaweed" if dark and i % 2 else "kelp" if i % 3 else "leaf_lime", 4 + .8 * t)
        if i % 3 == 0: k.blob(p + o * .02, (.018, .018, .024), "palm_dry", 4.4, subdiv=1, amp=0)
    return ecokit.swaying(k.finish("t_kelp"), lambda c: max(0, c.z) ** 1.3)


def seaweed(seed, col):
    """Ribbon weed, 1 unit high: three twisting ribbons."""
    k = Kit(seed); rng = random.Random(seed)
    for i in range(3):
        a = TAU * i / 3 + rng.uniform(-.3, .3); s = Vector((math.cos(a), math.sin(a), 0)); o = Vector((-s.y, s.x, 0)); h = rng.uniform(.65, 1.0); d = rng.uniform(.01, .035)
        strip(k, [o * d + o * .03 * math.sin(5 * t + i) + Vector((0, 0, h * t)) for t in (0, .33, .66, 1)], [.013, .020, .017, .001], s, col, 4 + .4 * (i - 1))
    return ecokit.swaying(k.finish("t_weed"), lambda c: max(0, c.z) ** 1.3)


def branch_coral(seed, col):
    k = Kit(seed); rng = random.Random(seed); k.tube([(0, 0, -.1), (0, 0, .35), (0, 0, .75)], [.13, .10, .085], col, 3.6, sides=6, caps=(False, False))
    for i in range(6):
        a = TAU * i / 6 + rng.uniform(-.2, .2); o = Vector((math.cos(a), math.sin(a), 0)); z = .30 + .10 * i % .6; h = rng.uniform(.55, .85); q = Vector((0, 0, z)) + o * .30 + Vector((0, 0, h * .45)); e = q + o * .08 + Vector((0, 0, h * .5))
        k.tube([(0, 0, z), q, e], [.075, .062, .045], col, 4.2, sides=5, caps=(False, False)); k.blob(e, (.065,) * 3, col, 5.2, subdiv=1, amp=0)
        f = q + Vector((-o.y, o.x, 0)) * .20 * (1 if i % 2 else -1) + Vector((0, 0, .28)); k.tube([q, f], [.050, .038], col, 4.4, sides=5, caps=(False, False)); k.blob(f, (.055,) * 3, col, 5.2, subdiv=1, amp=0)
    return k.finish("t_coral")


def tube_coral(seed, col):
    k = Kit(seed); rng = random.Random(seed)
    for i in range(7):
        a = TAU * i / 7; d = 0 if i == 0 else .20; h = rng.uniform(.45, 1.0); r = rng.uniform(.085, .13); x, y = math.cos(a) * d, math.sin(a) * d; t = Vector((x * 1.7, y * 1.7, h))
        k.tube([(x, y, -.1), (x * 1.3, y * 1.3, h * .6), t], [r * .7, r * .85, r * 1.15], col, 4.2, sides=7, caps=(False, False)); k.tube([t, t - Vector((0, 0, .12))], [r * 1.15, r * .6], col, 2.4, sides=7, caps=(False, True))
    return k.finish("t_tube")


def fan_coral(seed, col):
    k = Kit(seed); rng = random.Random(seed); k.tube([(0, 0, -.1), (0, 0, .25)], [.06, .05], col, 3.6, sides=6)
    n = 9; P = [(0, 0, .20)] + [(math.sin(-1.25 + 2.5 * i / (n - 1)) * .62 * (.92 + .12 * (i % 2)), .05 * math.sin(i * 1.4), .28 + math.cos(-1.25 + 2.5 * i / (n - 1)) * .74 * (.92 + .12 * (i % 2))) for i in range(n)]
    B.two_sided(k, P, [[0, i, i + 1] for i in range(1, n)], lambda f, i: (col, 4 + .8 * (i % 2)), 4, .1, 0)
    for i in range(1, n, 2): k.tube([P[0], P[i]], [.028, .012], col, 3.2, sides=4, caps=(False, False))
    return k.finish("t_fan")


def brain_coral(seed, col):
    k = Kit(seed); k.blob((0, 0, .18), (.48, .44, .40), col, 4.2, subdiv=2, amp=.16, freq=3.2, seed=seed, flat=.4, ratio=.7); k.blob((.42, .18, .08), (.22, .20, .20), col, 4.6, subdiv=1, amp=.12, seed=seed + 1); return k.finish("t_brain")


def anemone(col):
    k = Kit(3); k.tube([(0, 0, -.05), (0, 0, .14), (0, 0, .20)], [.13, .115, .14], "coral_orange", 4, sides=8, caps=(False, True))
    for r, n, h in ((.12, 9, .22), (.06, 6, .29)):
        for i in range(n): a = TAU * i / n + r * 9; o = Vector((math.cos(a), math.sin(a), 0)); k.tube([o * r + Vector((0, 0, .18)), o * (r + .05) + Vector((0, 0, .18 + h * .6)), o * (r + .03) + Vector((0, 0, .18 + h))], [.024, .021, .017], col, 4.6 + .5 * (i % 2), sides=4, caps=(False, True))
    return ecokit.swaying(k.finish("t_anem"), lambda c: max(0, (c.z - .18) / .3) * .35)


def urchin():
    k = Kit(4); k.blob((0, 0, .11), (.13, .13, .11), "urchin", 4, subdiv=1, amp=.05)
    for i in range(26):
        z = 1 - 1.25 * (i + .5) / 26; q = math.sqrt(1 - z * z); a = i * 2.4; n = Vector((math.cos(a) * q, math.sin(a) * q, z)); t = n.orthogonal().normalized() * .016; b = n.cross(t); c = Vector((0, 0, .11)); k.add([c + n * .11 + t, c + n * .11 - t * .5 + b * .8, c + n * .11 - t * .5 - b * .8, c + n * .27], [[0, 1, 3], [1, 2, 3], [2, 0, 3]], "urchin", 5.4)
    return k.finish("t_urchin")


def shell(kind):
    k = Kit(5); col = "shell" if kind else "shell_pink"
    if kind == 2:                                                            # spiral snail shell
        k.tube([(-.10, 0, .05), (-.02, .0, .07), (.07, 0, .05), (.14, 0, .03)], [.055, .060, .035, .006], col, 4.6, sides=7); return k.finish("t_shell")
    n = 9; P = [(0, -.09, .02)] + [(math.sin(-1.2 + 2.4 * i / (n - 1)) * .12, math.cos(-1.2 + 2.4 * i / (n - 1)) * .12 - .02, .015 + .030 * (i % 2)) for i in range(n)]; mid = [(p[0] * .6, -.09 + (p[1] + .09) * .6, .055 + .018 * (i % 2)) for i, p in enumerate(P[1:])]
    v = P + mid; k.add(v, [[0, n + 2 + i, n + 1 + i] for i in range(n - 1)] + [[1 + i, n + 1 + i, n + 2 + i, 2 + i] for i in range(n - 1)], lambda f, i: (col, 4.4 + .9 * (i % 2)), 5, .1); return k.finish("t_shell")


def starfish(col):
    k = Kit(6); P = [(0, 0, .085)]
    for i in range(10): a = TAU * i / 10; r = .34 if i % 2 == 0 else .13; P.append((math.cos(a) * r, math.sin(a) * r, .012 if i % 2 == 0 else .02))
    for i in range(5): a = TAU * i / 5; P.append((math.cos(a) * .17, math.sin(a) * .17, .060))
    f = []
    for i in range(5): t, l, r, m = 1 + 2 * i, 1 + (2 * i - 1) % 10, 1 + (2 * i + 1) % 10, 11 + i; f += [[0, m, r], [0, l, m], [m, t, r], [m, l, t]]
    k.add(P, f, lambda fc, i: (col, 4.4 + .7 * (i % 2)), 4.6, .2)
    for i in range(5): k.blob(P[11 + i], (.018, .018, .012), "white", 5, subdiv=1, amp=0) if False else None
    return k.finish("t_star")


def fish(name, body, fin, stripe=None, kind="round"):
    """Small reef fish, 0.7 long, nose to -Y. Wiggle comes from the school script."""
    k = Kit(90); h, w, L = {"round": (.20, .055, .30), "slim": (.10, .050, .36), "tall": (.27, .045, .26), "big": (.15, .10, .36)}[kind]; n = 8
    prof = [(-1.0, .06), (-.72, .55), (-.30, 1.0), (.15, .92), (.60, .45), (.88, .16)]
    rings = [[(math.sin(TAU * i / n) * w * r, y * L, math.cos(TAU * i / n) * h * r) for i in range(n)] for y, r in prof]
    k.loft(rings, lambda f, i: ((stripe if stripe and (i // n) in (1, 3) else body), 5.2 - (1.0 if (i % n) in (3, 4) else 0) - (0 if (i % n) in (3, 4) else .3)), 5, .15, (True, True))
    t = L * .86; B.two_sided(k, [(0, t, .02), (0, t + .20 * L / .3, h * .95), (0, t + .12 * L / .3, 0), (0, t + .20 * L / .3, -h * .95), (0, t, -.02)], [[0, 1, 2], [4, 2, 3], [0, 2, 4]], fin, 4.8, .1, 0)
    B.two_sided(k, [(0, -.35 * L, h * .92), (0, -.02 * L, h * 1.55), (0, .55 * L, h * .95), (0, .45 * L, h * .48)], [[0, 1, 2, 3]], fin, 5, .1, 0); B.two_sided(k, [(0, .0, -h * .92), (0, .35 * L, -h * 1.35), (0, .45 * L, -h * .6)], [[0, 1, 2]], fin, 4.6, .1, 0)
    for s in (-1, 1):
        B.two_sided(k, [(s * w * .95, -.28 * L, -.02), (s * (w + .09), .10 * L, -.05), (s * w * .9, .02 * L, -.06)], [[0, 1, 2]], fin, 5, .1, 0); k.blob((s * w * .62, -.74 * L, h * .22), (.018, .022, .022), "white", 5, subdiv=1, amp=0); k.blob((s * (w * .62 + .012), -.76 * L, h * .22), (.012, .013, .013), "black", 3, subdiv=1, amp=0)
    return k.finish(name)


def whale_shark(name):
    """Gentle big fish, 3 m, dark blue with pale dots."""
    k = Kit(91); n = 10; prof = [(-1.45, .10, .05), (-1.38, .34, .14), (-1.0, .42, .26), (-.35, .38, .32), (.35, .26, .25), (.95, .12, .13), (1.30, .05, .07)]; rng = random.Random(3)
    k.loft([[(math.sin(TAU * i / n) * a, y, math.cos(TAU * i / n) * b) for i in range(n)] for y, a, b in prof], lambda f, i: ("white" if (i % n) in (4, 5) else "navy", 5 if (i % n) in (4, 5) else 4.8), 5, .2, (True, True))
    for i in range(46):
        y = rng.uniform(-1.25, .7); a = rng.uniform(-1.7, 1.7); j = max(x for x in range(6) if prof[x][0] <= y); t = (y - prof[j][0]) / (prof[j + 1][0] - prof[j][0]); A = prof[j][1] + (prof[j + 1][1] - prof[j][1]) * t; Bz = prof[j][2] + (prof[j + 1][2] - prof[j][2]) * t
        c = Vector((math.sin(a) * A, y, math.cos(a) * Bz)); m = Vector((math.sin(a) / A, 0, math.cos(a) / Bz)).normalized(); u = Vector((0, 1, 0)); v = m.cross(u); r = rng.uniform(.018, .034); k.add([c * 1.0 + m * .004 + (u * math.cos(TAU * q / 5) + v * math.sin(TAU * q / 5)) * r for q in range(5)][::-1], [[0, 1, 2, 3, 4]], "foam", 5)
    B.two_sided(k, [(0, 1.18, .02), (0, 1.72, .62), (0, 1.48, .02), (0, 1.60, -.34)], [[0, 1, 2], [0, 2, 3]], "navy", 4.8, .1, 0); B.two_sided(k, [(0, .05, .26), (0, .42, .62), (0, .50, .22)], [[0, 1, 2]], "navy", 5, .1, 0)
    for s in (-1, 1): B.two_sided(k, [(s * .34, -.62, -.08), (s * .98, -.10, -.22), (s * .30, -.16, -.10)], [[0, 1, 2]], "navy", 5, .1, 0); k.blob((s * .36, -1.28, .02), (.030,) * 3, "black", 3, subdiv=1, amp=0)
    return k.finish(name)


def wreck(name):
    """Broken wooden ship in the frame of the old wreck: 10 m long along Y, bow at -Y. Origin at the old wreck's centre."""
    k = Kit(92); rng = random.Random(7); n = 11
    def half(t): return 1.75 * (.62 + .38 * math.sin(min(1, t / .4) * math.pi / 2) if t < .4 else math.cos(((t - .4) / .6) ** 2 * math.pi / 2) ** .8)
    Y = lambda t: 4.6 - 9.4 * t
    for s in (-1, 1):                                                       # planked sides with missing boards, both faces
        for r in range(7):
            z0, z1 = -1.15 + .36 * r, -1.15 + .36 * (r + 1) - .03
            for i in range(n - 1):
                if rng.random() < (.10 + .07 * r if s > 0 else .06 + .035 * r): continue
                a, b = i / (n - 1), (i + 1) / (n - 1); f = lambda t, z: s * half(t) * (.42 + .58 * min(1, (z + 1.25) / 1.3) ** .6)
                P = [(f(a, z0), Y(a), z0), (f(b, z0), Y(b), z0), (f(b, z1), Y(b), z1), (f(a, z1), Y(a), z1)]; B.two_sided(k, P, [[0, 1, 2, 3][::-s]], "timber_dark" if rng.random() < .6 else "timber", 3.6 + rng.uniform(-.6, .7), .1, -.9)
        for i in range(n):                                                  # ribs
            t = i / (n - 1); w = half(t); k.tube([(0, Y(t), -1.25), (s * w * .62, Y(t), -.85), (s * w * .93, Y(t), .05), (s * w * .98, Y(t), 1.1 + rng.uniform(-.2, .5))], [.085, .080, .070, .055], "timber_dark", 3.6, sides=5, jitter=.4)
    k.box((0, .1, -1.30), (.26, 9.5, .28), "timber_dark", 3.4, bevel=.03); k.tube([(0, -4.7, -1.3), (0, -5.05, .2), (0, -5.35, 1.55)], [.15, .13, .10], "timber_dark", 3.8, sides=6)
    for i in range(6): k.box((rng.uniform(-.2, .2), 3.6 - .62 * i, .62 + rng.uniform(-.1, .1)), (2.3 + rng.uniform(-.6, .3), .40, .07), "timber", 3.8 + rng.uniform(-.5, .5), rot=(rng.uniform(-8, 8), rng.uniform(-7, 7), rng.uniform(-4, 4)), bevel=.01)
    k.tube([(.05, .6, -1.0), (.35, .5, 1.2), (.62, .4, 2.9)], [.17, .15, .12], "timber", 3.6, sides=7, jitter=.4); k.tube([(1.2, 1.8, -.9), (3.1, 3.9, -1.5)], [.12, .09], "timber", 3.8, sides=6, jitter=.4)
    k.box((-.6, -1.6, -.72), (.80, .56, .44), "timber", 4.4, bevel=.02); k.box((-.6, -1.6, -.44), (.84, .60, .16), "timber", 4.8, rot=(-24, 0, 0), bevel=.03); [k.box((-.6 + x, -1.6, -.68), (.07, .60, .48), "brass", 4.4) for x in (-.26, .26)]
    for i in range(14): k.blob((-.6 + rng.uniform(-.3, .3), -1.86 + rng.uniform(-.2, .1), -.47 + rng.uniform(0, .08)), (.05, .05, .03), "brass", 5.4, subdiv=1, amp=0)
    for i in range(9): c = ["coral_pink", "coral_orange", "coral_violet", "seaweed"][i % 4]; t = rng.uniform(.1, .9); s = rng.choice((-1, 1)); k.blob((s * half(t) * .9, Y(t), rng.uniform(-.9, .3)), (rng.uniform(.12, .24),) * 2 + (.13,), c, 4.4, subdiv=1, amp=.2, seed=i)
    return k.finish(name)


# ------------------------------------------------------------------ fields

def load_layout():
    rows = {}
    with open(LAYOUT, encoding="utf-8-sig") as f:
        for r in csv.reader(f, delimiter="\t"):
            if len(r) < 7: continue
            v = lambda s: [float(x) for x in s.split(",")]
            rows.setdefault(r[0], []).append(dict(pos=v(r[1]), q=v(r[2]), scale=v(r[3]), center=v(r[4]), size=v(r[5]), mat=r[6]))
    return rows


def yaw_of(q):
    x, y, z, w = q; return math.degrees(math.atan2(2 * (w * y + x * z), 1 - 2 * (y * y + x * x)))


def fields(prefix, items, sway):
    """items: (x, z, Template, matrix) -> one mesh per 40 m square."""
    cells = {}
    for x, z, t, M in items: cells.setdefault((math.floor(x / CELL), math.floor(z / CELL)), []).append((t, M))
    out = {}
    for i, (c, it) in enumerate(sorted(cells.items())):
        name = "%s_%02d" % (prefix, i); ob = ecokit.scatter(name, it, sway); ecokit.export([ob], r"Level2_Beach\Models\Fields" + "\\" + name + ".fbx"); out[name] = ecokit.stats(ob)["tris"]
    return out


def seabed():
    L = load_layout(); rng = random.Random(1); U = ecokit.unity; plants, corals = [], []
    kelps = [Template(kelp(i, i % 2)) for i in range(4)]
    for i, r in enumerate(L["Kelp tree"]): p = r["pos"]; h = r["size"][1] * 1.08; plants.append((p[0], p[2], kelps[i % 4], U((p[0], p[1] - .1, p[2]), yaw_of(r["q"]), h)))
    weeds = {"Seaweed": [Template(seaweed(i, "seaweed")) for i in (1, 2)], "Kelp": [Template(seaweed(i, "kelp")) for i in (3, 4)]}
    for i, r in enumerate(L["Seaweed"]):
        p, h = r["center"], min(3.6, r["size"][1]); w = h if h < 2.4 else 2.4 + (h - 2.4) * .3; plants.append((p[0], p[2], weeds[r["mat"]][i % 2], U((p[0], p[1] - r["size"][1] / 2 - .05, p[2]), rng.uniform(0, 360), (w * 1.6, w * 1.6, h))))
    an = {c: Template(anemone(f)) for c, f in (("Anemone green", "mint"), ("Anemone pink", "coral_pink"), ("Anemone purple", "coral_violet"))}
    for r in L["Anemone"]: p = r["pos"]; plants.append((p[0], p[2], an[r["mat"].split("+")[0]], U(p, rng.uniform(0, 360), r["scale"][0] * 1.2)))
    fam = {"Coral pink": "coral_pink", "Coral orange": "coral_orange", "Coral violet": "coral_violet", "Coral cyan": "coral_cyan", "Coral red": "coral_red", "Coral yellow": "coral_yellow", "Seaweed": "seaweed", "Kelp": "kelp"}
    T = {f: [Template(fn(j + 1, f)) for j, fn in enumerate((branch_coral, tube_coral, fan_coral, brain_coral))] for f in set(fam.values())}
    for i, r in enumerate(L["Coral tree"]): p = r["pos"]; corals.append((p[0], p[2], T[fam[r["mat"].split("+")[0]]][0], U(p, yaw_of(r["q"]), r["scale"][0] * 1.35)))
    for i, r in enumerate(L["Coral"]):
        if i % 6 == 5: continue                                              # clusters of five read better than six crossing spikes
        p, s = r["center"], r["size"]; k = [1, 3, 2, 0, 3][i % 5]; h = max(.35, min(1.5, max(s) * .75)); corals.append((p[0], p[2], T[fam[r["mat"].split("+")[0]]][k], U((p[0], p[1] - s[1] / 2 + .02, p[2]), rng.uniform(0, 360), h)))
    ur = Template(urchin())
    for r in L["Sea urchin"]: corals.append((r["pos"][0], r["pos"][2], ur, U(r["pos"], rng.uniform(0, 360), rng.uniform(.9, 1.3))))
    sh = [Template(shell(i)) for i in (0, 1, 2)]
    for i, r in enumerate(L["Shell"]): p = r["pos"]; corals.append((p[0], p[2], sh[i % 3], U((p[0], p[1] - .03, p[2]), rng.uniform(0, 360), rng.uniform(1.0, 1.6))))
    st = {c: Template(starfish(f)) for c, f in (("Starfish purple", "coral_violet"), ("Starfish orange", "coral_orange"), ("Starfish red", "coral_red"))}
    for r in L["Starfish"]: p = r["pos"]; corals.append((p[0], p[2], st[r["mat"]], U((p[0], p[1] + .005, p[2]), rng.uniform(0, 360), r["scale"][0] * 1.0)))
    a = fields("L2_SeaPlants", plants, True); b = fields("L2_Reef", corals, False); return a, b


def dunes():
    L = load_layout(); rng = random.Random(2); U = ecokit.unity; t = [Template(B.dune_tuft("t%d" % i, i, b, h)) for i, b, h in ((1, 9, .85), (2, 7, 1.0), (3, 8, .70))]
    return fields("L2_DuneGrass", [(r["pos"][0], r["pos"][2], t[i % 3], U(r["pos"], yaw_of(r["q"]), max(.6, r["size"][1]) * rng.uniform(.95, 1.25))) for i, r in enumerate(L["Grass tuft"])], True)


def sea(name):
    """Sea sheet: fine near the beach so waves can move it, one frame of large faces to the horizon. Unity coordinates, shore at x 11."""
    xs = [4, 8, 9.5] + [11 + 1.25 * i for i in range(28)] + [47, 50, 54, 59, 66, 76, 90, 110, 140, 200, 330, 600, 1300]; zs = [-1000, -500, -260] + [-186 + 4 * i for i in range(94)] + [260, 500, 1000]
    pts = [(-x, -z, 0) for x in xs for z in zs]; m = len(zs); f = [[i * m + j, (i + 1) * m + j, (i + 1) * m + j + 1, i * m + j + 1][::-1] for i in range(len(xs) - 1) for j in range(m - 1)]
    import ground; return ground.raw(name, pts, f, ground.material("M_Env_Sea", (.1, .5, .7)), smooth=True)


def hinterland(name):
    """Land beyond the terrain: the coast runs on to the north and south, and low hills close the view behind the dunes."""
    k = Kit(9); rng = random.Random(9)
    xs = [-760, -560, -420, -320, -250, -199, -150, -110, -80, -60, -45, -30, -17, 0, 8, 14, 30]; prof = {-199: 7.5, -150: 6.4, -110: 5.4, -80: 3.3, -60: 2.6, -45: 1.4, -30: .6, -17: .32, 0: .22, 8: .16, 14: -.4, 30: -3}
    zs = [-800, -560, -400, -300, -240, -199] + [-199 + 398 * i / 12 for i in range(1, 12)] + [199, 240, 300, 400, 560, 800]
    def h(x, z):
        base = prof.get(x, 7.5); far = max(0, -199 - x); side = max(0, abs(z) - 199)
        hill = far * .06 + 13 * max(0, math.sin(x * .013 + z * .009)) * min(1, far / 90) + (6 * max(0, math.sin(z * .021 + x * .01)) * min(1, side / 80) if x < -40 else 0)
        return base + hill + (rng.uniform(-.5, .5) if x < -60 else 0) - (.12 if far == 0 and side == 0 else 0)
    H = {(x, z): h(x, z) for x in xs for z in zs}; pts, idx = [], {}
    for x in xs:
        for z in zs: idx[(x, z)] = len(pts); pts.append((-x, -z, H[(x, z)]))
    f = []
    for a, b in zip(xs, xs[1:]):
        for c, d in zip(zs, zs[1:]):
            if a >= -199 and c >= -199 and d <= 199: continue                    # the terrain itself
            f.append([idx[(a, c)], idx[(b, c)], idx[(b, d)], idx[(a, d)]][::-1])
    def tone(face, i): x = -face.calc_center_median().x; return ("leaf_lime" if x < -58 else "dune_grass" if x < -45 else "sand", 3.4 + .8 * rng.random() if x < -45 else 4.6)
    k.add(pts, f, tone, 4, .3)
    for i in range(70):
        x = rng.uniform(-420, -215); z = rng.uniform(-420, 420); s = rng.uniform(4, 8); near = lambda v, L: min(L, key=lambda q: abs(q - v)); k.blob((-x, -z, H[(near(x, xs), near(z, zs))] + s * .3), (s, s, s * .72), rng.choice(["leaf_deep", "leaf_oak", "leaf_blue"]), 3, subdiv=1, amp=.14, seed=i, flat=.6, light=1)
    return k.finish(name)


def run():
    ecokit.new_file("L2_Seabed.blend"); ecokit.write_palette(); out = {}; REL = r"Level2_Beach\Models"
    def put(ob): ecokit.export([ob], REL + "\\" + ob.name + ".fbx"); out[ob.name] = ecokit.stats(ob)["tris"]
    out["plants"], out["reef"] = seabed(); out["dunes"] = dunes(); put(sea("L2_Sea")); put(hinterland("L2_Hinterland")); put(wreck("L2_Wreck")); put(whale_shark("L2_Fish_Whale"))
    for n, a, b, c, kd in (("Striped", "canvas_yellow", "black", "black", "round"), ("Teal", "coral_cyan", "canvas_blue", None, "slim"), ("Orange", "coral_orange", "coral_orange", "white", "round"), ("Silver", "steel", "steel", None, "slim"), ("Yellow", "canvas_yellow", "canvas_orange", None, "tall"), ("Blue", "canvas_blue", "canvas_yellow", None, "tall")): put(fish("L2_Fish_" + n, a, b, c, kd))
    ecokit.save(); return out
