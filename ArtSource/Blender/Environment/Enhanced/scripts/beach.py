"""Beach plants, furniture, shops, boats and signs. Origin on the ground, front to -Y (Unity +Z)."""
import math, random
from mathutils import Vector, Matrix
import ecokit
from ecokit import Kit
from nature import leafblade, crown, petal
from furniture2 import post

TAU = 2 * math.pi


def ring(r, z, n, a0=0.0, ry=None, c=(0, 0)): return [(c[0] + math.cos(a0 + TAU * i / n) * r, c[1] + math.sin(a0 + TAU * i / n) * (ry or r), z) for i in range(n)]
def lathe(k, prof, col, shade, sides=12, jitter=.2, caps=(False, False), c=(0, 0), a0=0.0): k.loft([ring(r, z, sides, a0, None, c) for r, z in prof], col, shade, jitter, caps)


def two_sided(k, pts, faces, col, shade, jitter=.2, under=-1.0):
    k.add(pts, faces, col, shade, jitter); k.add(pts, [f[::-1] for f in faces], col, shade + under, jitter)


# ------------------------------------------------------------------ plants

def frond(k, base, a, length, rise, droop, width, col, shade, segs=6, twist=0.0):
    """Palm leaf: a bent rib with two folded, notched sides."""
    o = Vector((math.cos(a), math.sin(a), 0)); s = Vector((-o.y, o.x, 0)); base = Vector(base)
    def rib(t): return base + o * length * (t - .10 * droop * t * t) + Vector((0, 0, rise * t - droop * t * t * length * .55))
    prof = [.28, .72, 1.0, .98, .80, .50, .06]
    pts, tips = [], []
    for i in range(segs + 1):
        t = i / segs; p = rib(t); w = width * prof[min(6, round(t * 6))]
        d = (rib(min(1, t + .05)) - rib(max(0, t - .05))).normalized(); u = s.cross(d).normalized() * -1
        if u.z < 0: u = -u
        for q in (-1, 1): pts.append(p + s * q * w * .30 - u * w * .05)
        pts.append(p + u * .035)
        for q in (-1, 1): tips.append(rib(min(1.06, t + .13)) + s * q * w - u * w * .42)
    for side in (0, 1):
        q = -1 if side == 0 else 1; v, f = [], []
        for i in range(segs):
            m0, m1 = pts[3 * i + 2], pts[3 * i + 5]; e0, e1 = pts[3 * i + side], pts[3 * i + 3 + side]; tip = tips[2 * i + side]
            b = len(v); v += [m0, m1, e1, e0, tip]
            f += [[b, b + 1, b + 2, b + 3], [b + 3, b + 2, b + 4]] if q > 0 else [[b, b + 3, b + 2, b + 1], [b + 3, b + 4, b + 2]]
        two_sided(k, v, f, col, shade + .35 * q, .35, -1.1)


def palm(name, seed, h, lean, bow, fronds=11, length=2.7, fruit="coconut", thick=1.0):
    """Coconut palm with a ringed trunk. The crown sits lean metres towards +X (Unity -X)."""
    k = Kit(seed); rng = random.Random(seed); n = 9
    def at(t): return Vector((lean * (t ** 1.6) + bow * math.sin(math.pi * t), 0, h * t))
    path, rad = [Vector((0, 0, -.35))], [.36 * thick]
    for i in range(n):                                   # each trunk segment flares into the next: old leaf scars
        t0, t1 = i / n, (i + .86) / n; r = (.30 - .135 * i / n) * thick * (1.25 if i == 0 else 1)
        path += [at(t0), at(t1)]; rad += [r * .92, r * 1.10]
    path.append(at(1.0)); rad.append(.13 * thick)
    k.tube(path, rad, lambda f, i: ("timber_light" if (i // 8) % 2 else "bark_red", (3.7 if (i // 8) % 4 < 2 else 4.3) + .3 * math.sin(i * 1.7)), sides=8, jitter=.35, caps=(False, False))
    top = at(1.0)
    k.blob(top + Vector((0, 0, .02)), (.24, .24, .26), "palm_dry", 3.8, subdiv=1, amp=.1, seed=seed)
    for i in range(fronds):
        a = TAU * i / fronds + rng.uniform(-.14, .14); low = i % 2
        frond(k, top + Vector((math.cos(a) * .10, math.sin(a) * .10, .10)), a, length * rng.uniform(.92, 1.08) * (1 if low else .94), .45 if low else 1.25, rng.uniform(.95, 1.15) if low else rng.uniform(.80, .95),
              .60, "palm" if i % 3 else "leaf_lime", 3.7 if low else 4.5)
    for i in range(2): frond(k, top + Vector((0, 0, .12)), 1.1 + i * 2.7, length * .62, 1.5, .5, .34, "leaf_lime", 5)
    for i in range(2): frond(k, top, .4 + i * 3.3, length * .62, -.30, 1.1, .36, "palm_dry", 4, segs=4)
    if fruit:
        for i in range(6): a = TAU * i / 6 + .3; k.blob(top + Vector((math.cos(a) * .25, math.sin(a) * .25, -.16 - .10 * (i % 2))), (.135, .135, .165), fruit, 4.2, subdiv=1, amp=.04, seed=i, light=.9)
    ob = k.finish(name); ob["top"] = list(top)
    return ob


def palm_sway(ob, top):
    t = Vector(top)
    def w(c): d = math.hypot(c.x - t.x, c.y - t.y); return 0 if c.z < t.z - 2.6 else min(1, max(0, (d - .3) / 2.4)) if abs(c.z - t.z) < 2.6 else 0
    return ecokit.swaying(ob, w)


def dune_tuft(name, seed, blades=11, h=.85, col="dune_grass", dry=.35):
    k = Kit(seed); rng = random.Random(seed)
    for i in range(blades):
        a = TAU * i / blades + rng.uniform(-.4, .4); d = rng.uniform(.02, .12)
        leafblade(k, (math.cos(a) * d, math.sin(a) * d, -.04), a, h * rng.uniform(.6, 1.1), .045, rng.uniform(.10, .34), "palm_dry" if rng.random() < dry else col, 4.6, segs=2)
    return ecokit.swaying(k.finish(name), lambda c: max(0, c.z / h) ** 1.5 * .6)


def boulder(name, seed, size, col):
    """Large weathered rock, 1 unit wide, with a second stone leaning on it."""
    k = Kit(seed); k.blob((0, 0, size[2] * .36), (size[0] / 2, size[1] / 2, size[2] * .62), col, 3.7, subdiv=3, amp=.24, freq=1.25, seed=seed, flat=.55, ratio=.34, jitter=.4, light=1.1)
    k.blob((size[0] * .34, -size[1] * .26, size[2] * .16), (.20, .18, size[2] * .30), col, 3.4, subdiv=2, amp=.2, seed=seed + 3, flat=.5, ratio=.6, jitter=.4)
    return k.finish(name)


def beach_shrub(name, seed, flower=None):
    """Sea lettuce shrub: low domes of broad rosettes."""
    k = Kit(seed); rng = random.Random(seed)
    clumps = [((0, 0, .30), (.46, .42, .36), 0)] + [((math.cos(TAU * i / 5 + .4) * .40, math.sin(TAU * i / 5 + .4) * .36, .20), (rng.uniform(.27, .34),) * 2 + (.24,), 1 if i % 2 else 0) for i in range(5)]
    crown(k, clumps, [], ("leaf_oak", "leaf_lime") if seed % 2 else ("leaf_deep", "leaf_oak"), seed + 300, .1, .66, subdiv=1)
    for i in range(16):
        c, r, _ = clumps[i % 6]; a = rng.uniform(0, TAU); v = rng.uniform(.2, .95); q = math.sqrt(1 - v * v)
        p = Vector(c) + Vector((math.cos(a) * q * r[0], math.sin(a) * q * r[1], v * r[2]))
        for j in range(4): leafblade(k, p - Vector((0, 0, .02)), a + TAU * j / 4, .11, .085, .13, "leaf_lime" if i % 3 else "leaf_oak", 4.4, segs=1)
        if flower and i % 2: petal(k, p + Vector((0, 0, .09)), Vector((math.cos(a) * .4, math.sin(a) * .4, 1)).normalized(), .06, flower, rng)
    return k.finish(name)


def beach_vine(name, seed):
    """Creeping goat's-foot vine with purple flowers, flat on the sand."""
    k = Kit(seed); rng = random.Random(seed)
    for r in range(6):
        a = TAU * r / 6 + rng.uniform(-.3, .3); p = Vector((0, 0, .03)); step = rng.uniform(.20, .26)
        for i in range(8):
            a += rng.uniform(-.35, .35); q = p + Vector((math.cos(a) * step, math.sin(a) * step, 0)); q.z = .03 + .015 * (i % 2)
            k.tube([p, q], [.012, .011], "leaf_deep", 3.6, sides=3, caps=(False, False))
            s = Vector((-math.sin(a), math.cos(a), 0)); d = Vector((math.cos(a), math.sin(a), 0))
            for sd in (-1, 1):
                b = q + s * sd * .03; L = rng.uniform(.10, .145)
                k.add([b, b + s * sd * L * .6 + d * L * .5 + Vector((0, 0, .055)), b + s * sd * L * 1.25 + d * L * .1 + Vector((0, 0, .03)), b + s * sd * L * .6 - d * L * .5 + Vector((0, 0, .05))], [[0, 2, 1], [0, 3, 2]] if sd < 0 else [[0, 1, 2], [0, 2, 3]], "leaf_oak" if (i + r) % 3 else "leaf_lime", 4.3, .5)
            if (i * 3 + r) % 5 == 0:
                c = q + Vector((0, 0, .09)); k.loft([[c + Vector((math.cos(TAU * j / 7) * rr, math.sin(TAU * j / 7) * rr, zz)) for j in range(7)] for rr, zz in ((.014, -.05), (.04, 0), (.10, .03))], "coral_violet", 5, .3, (False, False))
                k.blob(c, (.018,) * 3, "white", 5, subdiv=1, amp=0)
            p = q
    return k.finish(name)


# ------------------------------------------------------------------ furniture

def umbrella(name, a, b, seed=1):
    """Beach umbrella 2.95 high, 3.6 wide, striped canopy with a scalloped valance."""
    k = Kit(seed); n = 16; R, z0 = 1.80, 2.32
    k.tube([(0, 0, -.25), (0, 0, 2.88)], [.040, .036], "white", 5, sides=8, jitter=0)
    k.tube([(0, 0, 2.02), (0, 0, 2.06), (0, 0, 2.14)], [.075, .075, .05], "steel", 5, sides=8)
    lv = [(0.02, 2.90), (.62, 2.80), (1.25, 2.60), (R, z0)]
    for i in range(n):
        a0, a1 = TAU * i / n, TAU * (i + 1) / n; col = a if i % 2 == 0 else b; am = (a0 + a1) / 2
        g = [(math.cos(t) * r, math.sin(t) * r, z) for r, z in lv for t in (a0, a1)]
        f = [[2 * j, 2 * j + 2, 2 * j + 3, 2 * j + 1] for j in range(3)]
        two_sided(k, g, f, col, 5, .15, -1.4)
        v = [g[6], g[7], (math.cos(a1) * R * 1.01, math.sin(a1) * R * 1.01, z0 - .10), (math.cos(am) * R * 1.01, math.sin(am) * R * 1.01, z0 - .21), (math.cos(a0) * R * 1.01, math.sin(a0) * R * 1.01, z0 - .10)]
        two_sided(k, v, [[0, 4, 3, 2, 1]], b if col == a else a, 4.4, .1, -.8)
    for i in range(8): t = TAU * (i + .5) / 8 - TAU / 16; k.tube([(math.cos(t) * .06, math.sin(t) * .06, 2.08), (math.cos(t) * 1.0, math.sin(t) * 1.0, 2.62)], [.012, .012], "steel", 5, sides=4, caps=(False, False))
    k.blob((0, 0, 2.94), (.055, .055, .075), a, 5, subdiv=1, amp=0); k.blob((0, 0, .0), (.34, .32, .13), "sand", 4.4, subdiv=1, amp=.15, seed=seed)
    return k.finish(name)


def lounger(name, col, trim="white"):
    """Sun lounger 2.0 long. Head end towards +Y with a raised back. Mattress top at 0.44."""
    k = Kit(4)
    for s in (-1, 1):
        k.box((s * .34, -.18, .33), (.055, 1.66, .075), "timber_light", 5, bevel=.012)
        k.tube([(s * .34, .40, .34), (s * .34, .98, .72)], [.030, .028], "timber_light", 5, sides=6)
        for y in (-.90, .40): k.box((s * .34, y, .16), (.06, .06, .36), "timber", 4.6, bevel=.010)
        k.tube([(s * .30, .84, .62), (s * .30, .66, .06)], [.020, .020], "timber", 4.4, sides=5)
    for y in (-.98, .42): k.box((0, y, .33), (.66, .06, .07), "timber_light", 4.6, bevel=.010)
    for i in range(7): k.box((0, -.88 + .20 * i, .372), (.66, .13, .022), "timber_light", 5.4, jitter=.2)
    k.box((0, -.27, .425), (.62, 1.40, .085), col, 4.6, bevel=.030)
    for y in (-.72, -.27, .18): k.box((0, y, .470), (.60, .035, .010), col, 3.5, jitter=0)
    M = Matrix.Translation((0, .43, .42)) @ Matrix.Rotation(math.radians(33), 4, "X"); old, k.M = k.M, k.M @ M
    k.box((0, .33, .0), (.62, .66, .085), col, 4.9, bevel=.030); k.box((0, .33, -.055), (.66, .68, .022), "timber_light", 5)
    k.box((0, .50, .080), (.44, .23, .10), trim, 5.2, bevel=.035)
    k.M = old
    return k.finish(name)


def deck_chair(name, a, b="white"):
    """Folding sling chair, back towards +Y. 0.62 wide, 1.0 high."""
    k = Kit(5)
    for s in (-1, 1):
        x = s * .31
        k.box((x, -.02, .46), (.045, 1.22, .055), "timber", 5, rot=(41, 0, 0), bevel=.010); k.box((x * .90, .06, .27), (.045, .92, .055), "timber", 4.4, rot=(-31, 0, 0), bevel=.010)
        k.box((x * 1.06, -.08, .55), (.075, .56, .035), "timber_light", 5.4, bevel=.012); k.box((x, -.30, .34), (.04, .04, .42), "timber", 4.6, bevel=.008); k.box((x, .22, .72), (.04, .30, .05), "timber", 4.6, rot=(-52, 0, 0), bevel=.008)
    for y, z in ((-.47, .10), (.45, .85), (-.33, .44)): k.tube([(-.32, y, z), (.32, y, z)], [.024, .024], "timber_light", 5, sides=6)
    prof = [(-.33, .455), (-.20, .335), (.0, .30), (.18, .42), (.33, .64), (.45, .87)]
    for j in range(5):
        x0, x1 = -.27 + .108 * j, -.27 + .108 * (j + 1); pts = [(x, y, z) for y, z in prof for x in (x0, x1)]
        two_sided(k, pts, [[2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2] for i in range(5)], a if j % 2 == 0 else b, 5, .1, -1)
    return k.finish(name)


def towel(name, a, b, seed=1):
    """Beach towel 2.0 x 1.0 with fringe and one turned corner."""
    k = Kit(seed); rng = random.Random(seed); nx, ny = 4, 10
    def p(i, j):
        x, y = -.5 + i / nx, -1 + 2 * j / ny; z = .018 + .012 * math.sin(i * 1.9 + j * 1.3 + seed) + .006
        if i == nx and j == ny: x -= .20; y -= .24; z += .055
        return (x, y, z)
    g = [p(i, j) for j in range(ny + 1) for i in range(nx + 1)]; m = nx + 1
    k.add(g, [[j * m + i, j * m + i + 1, (j + 1) * m + i + 1, (j + 1) * m + i] for j in range(ny) for i in range(nx)], lambda f, n: (a if (n // nx) % 3 else b, 5), 5, .15)
    for e in (0, ny):
        for i in range(12):
            x = -.46 + .92 * i / 11
            if e == ny and x > .2: continue
            d = -1 if e == 0 else 1; k.add([(x - .018, d * .99, .02), (x + .018, d * .99, .02), (x, d * 1.07, .012)], [[0, 1, 2][::-d]], b, 5, 0)
    return k.finish(name)


def cooler(name, col):
    k = Kit(7); k.box((0, 0, .19), (.62, .40, .36), col, 4.4, bevel=.035, taper=(1.04, 1.04)); k.box((0, 0, .375), (.66, .44, .035), "white", 5, bevel=.010); k.box((0, 0, .42), (.66, .44, .075), "white", 5.4, bevel=.030, taper=(.94, .92))
    k.box((0, 0, .462), (.42, .20, .012), "foam", 4.6, bevel=.005)
    for s in (-1, 1): k.box((s * .335, 0, .30), (.035, .16, .10), "white", 4.6, bevel=.012); k.tube([(s * .345, -.13, .34), (s * .36, -.13, .50), (s * .36, .13, .50), (s * .345, .13, .34)], [.014] * 4, "white", 4.6, sides=5) if s > 0 else None
    k.box((0, -.215, .37), (.09, .02, .09), "steel", 5, bevel=.006); k.box((0, -.206, .18), (.34, .012, .13), "white", 5, jitter=0); k.text("COOL", (0, -.2135, .18), .075, col, 3.4)
    return k.finish(name)


def beach_bag(name, col, b="white", seed=8):
    k = Kit(seed); lv = [(.17, .10, 0), (.21, .13, .03), (.23, .14, .20), (.25, .13, .36)]
    k.loft([[(math.cos(TAU * i / 10) * w, math.sin(TAU * i / 10) * d, z + (.02 * math.cos(TAU * i / 5) if z > .3 else 0)) for i in range(10)] for w, d, z in lv], lambda f, i: (b if 10 <= i < 20 else col, 4.6), 4.6, .2, (True, False))
    k.add([(math.cos(TAU * i / 10) * .24, math.sin(TAU * i / 10) * .12, .335) for i in range(10)], [list(range(10))], "navy", 3)
    for s in (-1, 1): k.tube([(-.13, s * .125, .30), (-.10, s * .13, .50), (.10, s * .13, .50), (.13, s * .125, .30)], [.014] * 4, "timber_light", 5, sides=5)
    k.tube([(-.10, .02, .30), (-.04, .02, .45)], [.055, .05], "sky", 5, sides=7); k.box((.09, 0, .36), (.16, .05, .12), "canvas_yellow", 5, rot=(0, 12, 8), bevel=.01)
    return k.finish(name)


def beach_ball(name, R=.20):
    import bmesh
    k = Kit(9); t = bmesh.new(); bmesh.ops.create_uvsphere(t, u_segments=12, v_segments=8, radius=R)
    for v in t.verts: v.co.z += R
    cols = ["canvas_red", "white", "canvas_yellow", "white", "canvas_blue", "white"]
    k.add_bm(t, lambda f, i: (cols[int((math.atan2(f.calc_center_median().y, f.calc_center_median().x) + math.pi) / TAU * 5.999)], 5))
    return k.finish(name)


def volleyball(name, R=.13):
    import bmesh
    k = Kit(9); t = bmesh.new(); bmesh.ops.create_icosphere(t, subdivisions=2, radius=R)
    def c(f, i):
        n = f.calc_center_median(); a = max(range(3), key=lambda j: abs(n[j])); b = (a + 1) % 3
        return (("canvas_yellow", "canvas_blue", "white")[int((n[b] / R + 1) * 1.49)], 5)
    k.add_bm(t, c); return k.finish(name)


def sandcastle(name, seed=1):
    k = Kit(seed); rng = random.Random(seed)
    k.blob((0, 0, .02), (.78, .74, .16), "sand", 4.2, subdiv=2, amp=.12, seed=seed, flat=.3)
    def tower(x, y, r, h, z=.12):
        lathe(k, [(r * 1.12, z), (r, z + h), ], "sand_pale", 4.6, 10, .3, c=(x, y)); lathe(k, [(r * 1.14, z + h), (r * 1.14, z + h + .035)], "sand_pale", 5, 10, .2, (True, True), c=(x, y))
        for i in range(5): a = TAU * i / 5; k.box((x + math.cos(a) * r * .95, y + math.sin(a) * r * .95, z + h + .06), (r * .42, r * .42, .06), "sand_pale", 5, rot=(0, 0, math.degrees(a)))
    for x, y in ((-.38, -.36), (.38, -.36), (-.36, .36), (.38, .38)): tower(x, y, .115, .28)
    tower(0, .04, .20, .46)
    for a, b in (((-.38, -.36), (.38, -.36)), ((-.36, .36), (.38, .38)), ((-.38, -.36), (-.36, .36)), ((.38, -.36), (.38, .38))):
        L = math.hypot(b[0] - a[0], b[1] - a[1]); an = math.degrees(math.atan2(b[1] - a[1], b[0] - a[0])); k.box(((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, .20), (L - .18, .10, .20), "sand", 4.8, rot=(0, 0, an), bevel=.012)
    k.box((0, -.415, .185), (.15, .012, .15), "sand_wet", 3, jitter=0)
    k.tube([(0, .04, .55), (0, .04, .96)], [.010, .008], "timber_light", 5, sides=5); two_sided(k, [(0, .04, .95), (.18, .04, .895), (0, .04, .84)], [[0, 1, 2]], "canvas_red", 5, 0, -.5)
    for i in range(5): a = rng.uniform(0, TAU); k.blob((math.cos(a) * .62, math.sin(a) * .58, .10), (.045, .04, .02), "shell" if i % 2 else "shell_pink", 5, subdiv=1, amp=.1)
    lathe(k, [(.055, .10), (.075, .23)], "canvas_blue", 5, 9, .1, (True, False), c=(.80, -.52)); k.tube([(.728, -.52, .23), (.80, -.52, .33), (.872, -.52, .23)], [.006] * 3, "white", 5, sides=4)      # bucket
    return k.finish(name)


def surfboard(name, a, b, style=0):
    """Board standing in the sand, 2.15 m, nose up, deck to -Y."""
    k = Kit(12); n = 12; rows = []
    for i in range(n + 1):
        t = i / n; w = .285 * math.sin(math.pi * min(1, .10 + .90 * (1 - t) ** .62 if t > .45 else .16 + t * 1.02)) ** .75 if 0 < t < 1 else .02
        z = -.10 + 2.25 * t; y = .10 * max(0, t - .72) ** 2 * 4 * -1; e = .032 * (1 - abs(2 * t - 1) ** 3) + .006
        rows.append([(-w, y, z), (-w * .55, y - e, z), (w * .55, y - e, z), (w, y, z), (w * .55, y + e, z), (-w * .55, y + e, z)])
    def paint(f, i):
        r, q = i // 6, i % 6
        if style == 0: return (b if q in (1, 4) and 2 < r < 10 else a, 5)
        if style == 1: return (b if r in (3, 4, 8) else a, 5)
        return (b if (r + (q in (0, 5))) % 4 == 0 else a, 5)
    k.loft([r[::-1] for r in rows], paint, 5, .1); k.box((0, .0, 1.05), (.022, .075, 2.0), "white", 5, jitter=0)
    for x in (-.13, 0, .13): k.add([(x - .008, .03, .12), (x - .008, .03, .30), (x - .008, .17, .10), (x + .008, .03, .12), (x + .008, .03, .30), (x + .008, .17, .10)], [[0, 1, 2], [3, 5, 4], [1, 4, 5, 2], [0, 2, 5, 3]], "black", 4, 0)
    k.blob((0, 0, .0), (.30, .20, .10), "sand", 4.4, subdiv=1, amp=.15)
    return k.finish(name)


def volleyball_net(name, W=9.0):
    """Court net along X. Top at 1.80, right for the short players, with padded posts, open mesh and a white tape."""
    k = Kit(14)
    for s in (-1, 1):
        x = s * W / 2; k.tube([(x, 0, -.1), (x, 0, 1.95)], [.055, .05], "steel", 5, sides=8); k.tube([(x, 0, .25), (x, 0, 1.35)], [.11, .11], "canvas_blue" if s < 0 else "canvas_red", 4.6, sides=8); k.blob((x, 0, 1.97), (.07,) * 3, "white", 5, subdiv=1, amp=0)
        for q in (-1, 1): k.tube([(x, 0, 1.82), (x + s * 1.0, q * .7, .02)], [.008, .008], "timber_grey", 5, sides=3); k.box((x + s * 1.0, q * .7, .04), (.05, .05, .16), "timber", 4.4)
    z0, z1 = 1.02, 1.80; w = W - .12; t = .013
    def strip(p, q): two_sided(k, [p, q[:3] if False else q, (q[0], q[1], q[2] + t) if p[2] == q[2] else (q[0] + t, q[1], q[2]), (p[0], p[1], p[2] + t) if p[2] == q[2] else (p[0] + t, p[1], p[2])], [[0, 1, 2, 3]], "white", 4.4, 0, -.3)
    for i in range(1, 60): x = -w / 2 + w * i / 60; strip((x, 0, z0), (x, 0, z1))
    for j in range(1, 6): strip((-w / 2, 0, z0 + (z1 - z0) * j / 6), (w / 2, 0, z0 + (z1 - z0) * j / 6))
    k.box((0, 0, z1), (w, .035, .085), "white", 5.4, jitter=0); k.box((0, 0, z0), (w, .025, .05), "white", 5, jitter=0)
    for s in (-1, 1): k.box((s * w * .445, 0, (z0 + z1) / 2), (.05, .03, z1 - z0), "canvas_red", 5, jitter=0); k.tube([(s * w * .445, 0, z1), (s * w * .445, 0, z1 + .55)], [.012, .012], "canvas_red", 5, sides=5)
    return k.finish(name)


def court_lines(name, W=9.0, L=8.0):
    """Blue tape on the sand around the volleyball court."""
    k = Kit(15)
    for s in (-1, 1): k.box((s * W / 2, 0, .012), (.07, L, .012), "canvas_blue", 5, jitter=0); k.box((0, s * L / 2, .012), (W, .07, .012), "canvas_blue", 5, jitter=0)
    return k.finish(name)


def lifeguard(name):
    """Lookout tower facing -Y: open cabin with windows, deck with rails, ladder at the front, flag and rescue gear."""
    k = Kit(16)
    for x in (-1, 1):
        for y in (-1, 1): k.box((x * .98, y * .98, 1.22), (.17, .17, 2.55), "white", 4.6, rot=(-y * 3, x * 3, 0), bevel=.02)
        k.box((x * .99, 0, 1.25), (.07, 2.5, .10), "white", 4.2, rot=(38, 0, 0), bevel=.01)
    k.box((0, .99, 1.25), (2.5, .07, .10), "white", 4.2, rot=(0, 38, 0), bevel=.01)
    for i in range(9): k.box((0, -1.13 + .283 * i, 2.61), (2.44, .265, .07), "timber_light", 5 + .4 * (i % 3 - 1), bevel=.010)
    k.box((0, 0, 2.51), (2.3, 2.3, .12), "white", 4.4, bevel=.02)
    for x in (-1, 1):                                                   # deck rail
        for y in (-1.10, -.42): k.box((x * 1.14, y, 3.08), (.07, .07, .90), "white", 5, bevel=.01)
        for z in (3.12, 3.50): k.box((x * 1.14, -.60, z), (.06, 1.10, .07), "canvas_red" if z > 3.3 else "white", 5, bevel=.01)
        k.box((x * .78, -1.10, 3.50), (.76, .06, .07), "canvas_red", 5, bevel=.01); k.box((x * .78, -1.10, 3.12), (.76, .05, .06), "white", 5, bevel=.01); k.box((x * .42, -1.10, 3.08), (.07, .07, .90), "white", 5, bevel=.01)
    c = "canvas_red"                                                    # cabin 2.0 x 1.35, open window to the sea
    y0, y1 = -.28, 1.08
    k.box((0, y1, 3.42), (2.02, .08, 1.55), c, 4.4, bevel=.01)
    for x in (-1, 1):
        k.box((x * .97, .40, 3.02), (.08, 1.36, .75), c, 4.4, bevel=.01); k.box((x * .97, .40, 4.10), (.08, 1.36, .20), c, 4.6, bevel=.01)
        for y in (y0 + .05, y1 - .05): k.box((x * .97, y, 3.70), (.09, .16, .70), c, 4.6, bevel=.01)
        k.box((x * .97, .40, 3.70), (.04, 1.1, .035), "white", 5)
    k.box((-.52, y0, 3.02), (.98, .08, .75), c, 4.8, bevel=.01); k.box((0, y0, 4.10), (2.02, .08, .20), c, 5, bevel=.01); k.box((-.02, y0, 3.55), (.10, .09, 1.3), "white", 5, bevel=.01); k.box((-.50, y0 - .06, 3.42), (1.0, .22, .05), "white", 5.2, bevel=.01)
    k.text("LIFEGUARD", (-.52, y0 - .045, 3.03), .17, "white", 5.4, width=.88)
    k.box((0, .40, 2.68), (1.9, 1.3, .03), "timber", 4, jitter=.1); k.box((-.45, .55, 3.00), (.44, .42, .06), "timber_light", 5, bevel=.01); k.box((-.45, .55, 2.83), (.08, .08, .34), "timber", 4); k.box((-.45, .76, 3.28), (.44, .05, .50), "timber_light", 5, bevel=.01)
    for i in range(6): t = i / 5; k.box((0, -.62 + t * 1.98 + .0, 4.62 - .34 * t + (.0)), (2.62, .43, .075), "white" if i % 2 else c, 5, rot=(-10, 0, 0), bevel=.012)
    for x in (-1, 1): k.box((x * 1.0, .32, 4.36), (.09, 1.9, .10), "white", 4.6, rot=(-10, 0, 0))
    M = Matrix.Translation((0, -1.62, 0)); old, k.M = k.M, k.M @ M                                 # ladder
    for s in (-1, 1): k.box((s * .30, .0, 1.62), (.07, .10, 3.45), "timber", 4.8, rot=(-16, 0, 0), bevel=.012)
    for i in range(7): t = (i + .5) / 7; k.box((0, -.42 + .84 * t * .93, .20 + 2.45 * t), (.58, .11, .05), "timber_light", 5.2, bevel=.010)
    k.M = old
    k.tube([(.95, .95, 4.3), (.95, .95, 6.05)], [.030, .022], "steel", 5, sides=6)
    pts = [(.95 + .16 * i, .95 + .05 * math.sin(i * 1.6), z) for i in range(5) for z in (5.45, 5.98)]
    two_sided(k, pts, [[2 * i, 2 * i + 2, 2 * i + 3, 2 * i + 1] for i in range(4)], "canvas_yellow", 5, .1, -.6); k.blob((.95, .95, 6.07), (.05,) * 3, "brass", 5, subdiv=1, amp=0)
    tor = [[(1.10 + .0, -.10, 0)]]                                                                # life ring on the rail
    n, m = 14, 6; P = [(-1.20 + .045 * math.cos(TAU * j / m) * -1, .40 + (.24 + .055 * math.cos(TAU * j / m) * 0 + .055 * math.sin(TAU * j / m)) * math.cos(TAU * i / n) - .0, 3.05 + (.24 + .055 * math.sin(TAU * j / m)) * math.sin(TAU * i / n)) for i in range(n) for j in range(m)]
    f = [[i * m + j, ((i + 1) % n) * m + j, ((i + 1) % n) * m + (j + 1) % m, i * m + (j + 1) % m] for i in range(n) for j in range(m)]
    k.add(P, [q[::-1] for q in f], lambda fc, i: ("canvas_red" if (i // m) % 7 < 2 else "white", 5), 5, 0)
    k.box((.88, -1.17, 2.95), (.16, .09, .62), "canvas_red", 5, bevel=.04)                          # rescue float
    return k.finish(name)


def bench(name):
    """Beach bench 1.9 wide in weathered boards with blue ends, seat at 0.46."""
    k = Kit(18)
    for s in (-1, 1):
        x = s * .82; k.box((x, -.17, .22), (.10, .10, .46), "canvas_blue", 4.4, bevel=.014); k.box((x, .22, .52), (.10, .10, 1.06), "canvas_blue", 4.4, rot=(-9, 0, 0), bevel=.014); k.box((x, .0, .40), (.08, .50, .08), "canvas_blue", 4, bevel=.012)
        k.box((x, -.06, .665), (.12, .50, .045), "timber_grey", 5.4, bevel=.012); k.box((x, -.24, .55), (.08, .08, .22), "canvas_blue", 4.4, bevel=.012)
    for i, y in enumerate((-.21, -.07, .07)): k.box((0, y, .452), (1.90, .125, .045), "timber_grey", 5 + .3 * (i - 1), bevel=.012, jitter=.3)
    for i, z in enumerate((.66, .81, .96)): k.box((0, .205 + .075 * i * .32, z), (1.90, .042, .115), "timber_grey", 5 + .3 * (1 - i), rot=(-9, 0, 0), bevel=.012, jitter=.3)
    return k.finish(name)


def cafe_table(name, col="canvas_yellow"):
    """Round table with two stools for the beach shops. Table top 0.72, stools 0.46."""
    k = Kit(19); lathe(k, [(.24, 0), (.24, .04), (.06, .08), (.05, .66), (.16, .69)], "white", 4.6, 10, .1); lathe(k, [(.46, .69), (.48, .705), (.48, .725), (.46, .74)], col, 5, 14, .1, (True, True))
    return k.finish(name)


def stool(name, col="canvas_blue"):
    k = Kit(20)
    for i in range(4): a = TAU * i / 4 + TAU / 8; k.tube([(math.cos(a) * .20, math.sin(a) * .20, 0), (math.cos(a) * .13, math.sin(a) * .13, .43)], [.022, .020], "timber_light", 5, sides=5)
    for i in range(4): a, b = TAU * i / 4 + TAU / 8, TAU * (i + 1) / 4 + TAU / 8; k.tube([(math.cos(a) * .175, math.sin(a) * .175, .16), (math.cos(b) * .175, math.sin(b) * .175, .16)], [.013, .013], "timber_light", 4.6, sides=4)
    lathe(k, [(.185, .425), (.20, .44), (.20, .465), (.175, .485)], col, 5, 12, .1, (True, True)); return k.finish(name)


# ------------------------------------------------------------------ boardwalk and pier

def boardwalk(name, seed, L=11.924, W=2.62):
    """Boardwalk section 11.92 long along Y. Top at z 0."""
    k = Kit(seed); rng = random.Random(seed); n = 34; w = L / n
    for i in range(n): k.box((rng.uniform(-.02, .02), -L / 2 + w * (i + .5), -.030), (W + rng.uniform(-.06, .04), w - .022, .06), "timber_light" if rng.random() < .75 else "timber", 4.7 + rng.uniform(-.6, .6), bevel=.008, jitter=0)
    for s in (-1, 1): k.box((s * 1.36, 0, -.035), (.12, L, .15), "timber", 4.2, bevel=.012); k.box((s * .7, 0, -.12), (.14, L, .14), "timber_dark", 3.8)
    return k.finish(name)


def rail_run(k, x0, x1, y, posts, h=1.02, z=0.0, rope=True):
    for i in range(posts):
        x = x0 + (x1 - x0) * i / (posts - 1); k.tube([(x, y, z - .3), (x, y, z + h)], [.085, .078], "timber", 4.2, sides=7); k.tube([(x, y, z + h), (x, y, z + h + .07)], [.095, .05], "white", 5, sides=7)
        if i < posts - 1:
            d = (x1 - x0) / (posts - 1)
            for zz, sag in ((h - .12, .10), (h * .52, .10)): k.tube([(x + d * t, y, z + zz - sag * 4 * t * (1 - t)) for t in (0, .25, .5, .75, 1)], [.022] * 5, "timber_grey", 5, sides=5, caps=(False, False))


def entrance_deck(name):
    """Lookout deck 4.0 x 8.5 at z 0 with benches of rope rails along both long sides."""
    k = Kit(30); rng = random.Random(3); n = 28; w = 8.5 / n
    for i in range(n): k.box((0, -4.25 + w * (i + .5), -.03), (4.0 + rng.uniform(-.05, .03), w - .02, .06), "timber_light" if rng.random() < .75 else "timber", 4.7 + rng.uniform(-.6, .6), bevel=.008, jitter=0)
    for s in (-1, 1): k.box((s * 1.95, 0, -.22), (.12, 8.5, .34), "timber", 4, bevel=.015); M = Matrix.Rotation(math.pi / 2, 4, "Z"); old, k.M = k.M, k.M @ M; rail_run(k, -4.1, 4.1, s * 1.88, 5, .98); k.M = old
    return k.finish(name)


def pier_section(name, seed, L=8.4, last=False):
    """Pier section along X, 3.2 wide, top at z 0, piles down to the sea bed."""
    k = Kit(seed); rng = random.Random(seed); n = 28; w = L / n
    for i in range(n): k.box((-L / 2 + w * (i + .5), rng.uniform(-.03, .03), -.035), (w - .02, 3.2 + rng.uniform(-.08, .06), .07), "timber_light" if rng.random() < .7 else "timber", 4.6 + rng.uniform(-.7, .7), bevel=.008, jitter=0)
    for s in (-1, 1):
        k.box((0, s * 1.2, -.17), (L, .16, .20), "timber_dark", 4, bevel=.012)
        for x in (-L / 4, L / 4): k.tube([(x, s * 1.42, -5.2), (x, s * 1.42, -.05)], [.15, .13], "timber_dark", 3.8, sides=8, jitter=.4); lathe(k, [(.165, -.95), (.165, -.55)], "seaweed", 3.4, 8, .3, c=(x, s * 1.42))
        rail_run(k, -L / 2 + .01, L / 2 - .01, s * 1.45, 5, .98)
    for x in (-L / 4, L / 4): k.box((x, 0, -.36), (.16, 3.1, .20), "timber_dark", 4.2, bevel=.012); k.box((x, 0, -.95), (.09, 3.1, .12), "timber_dark", 3.6, rot=(18, 0, 0))
    return k.finish(name)


def pier_end(name):
    """End of the pier: closed rail, lantern post and a life ring."""
    k = Kit(33); M = Matrix.Rotation(math.pi / 2, 4, "Z"); old, k.M = k.M, k.M @ M; rail_run(k, -1.45, 1.45, 0, 3, .98); k.M = old
    k.tube([(0, 0, .9), (0, 0, 2.5)], [.05, .045], "timber", 4.4, sides=7); k.box((0, 0, 2.52), (.30, .30, .05), "iron", 4.4, bevel=.01); k.box((0, 0, 2.70), (.20, .20, .30), "window_lit", 5, bevel=.02); k.box((0, 0, 2.90), (.32, .32, .10), "iron", 4.4, bevel=.02, taper=(.4, .4))
    return k.finish(name)


def pier_ramp(name, L=5.0, rise=.80):
    """Ramp from the sand (x = +L/2) up to the pier (x = -L/2)."""
    k = Kit(34); rng = random.Random(9); n = 17; a = math.degrees(math.atan2(rise, L)); w = L / n
    for i in range(n): t = (i + .5) / n; k.box((-L / 2 + L * t, 0, -.035 - rise * t), (w - .018, 3.15 + rng.uniform(-.05, .05), .07), "timber_light" if rng.random() < .7 else "timber", 4.6 + rng.uniform(-.6, .6), rot=(0, a, 0), bevel=.008, jitter=0)
    for s in (-1, 1): k.box((0, s * 1.5, -.14 - rise / 2), (math.hypot(L, rise), .12, .22), "timber_dark", 4, rot=(0, a, 0), bevel=.012)
    return k.finish(name)


# ------------------------------------------------------------------ shops

def shop(name, title, menu, wall, trim, a, b, kind):
    """Beach shop, open towards -Y. Fits the old kiosk: 3.2 wide, 2.6 deep, 2.6 to the eaves, plus sign and awning.
    Interior with shelves, stove or freezer and food on the counter. The shopkeeper stands at y = 0.15."""
    k = Kit(sum(map(ord, title))); W, D = 1.52, 1.22
    k.box((0, 0, .05), (3.2, 2.6, .10), "timber_grey", 4.6, bevel=.02); k.box((0, .05, .11), (2.94, 2.36, .03), "tile_warm", 5, jitter=0)
    n = 12                                                                 # boarded walls, inside and out
    for i in range(n): x = -W + 2 * W * (i + .5) / n; k.box((x, D, 1.32), (2 * W / n - .004, .07, 2.46), wall, 4.5 + .35 * (i % 2), bevel=.008, jitter=0)
    for s in (-1, 1):
        for i in range(9): y = -D + 2 * D * (i + .5) / 9; low = i < 4; k.box((s * W, y, .45 if low else 1.32), (.07, 2 * D / 9 - .012, .70 if low else 2.46), wall, 4.5 + .35 * (i % 2), bevel=.008, jitter=0)
        k.box((s * W, -.70, 2.44), (.08, 1.12, .24), wall, 4.6, bevel=.01); k.box((s * W, -.70, .82), (.16, 1.12, .05), trim, 5, bevel=.01)
        for y in (-D, D): k.box((s * W, y, 1.35), (.13, .13, 2.55), trim, 5, bevel=.015)
        k.box((s * W, -.15, 1.75), (.10, .10, 1.4), trim, 5, bevel=.012)
    for i in range(n): x = -W + 2 * W * (i + .5) / n; k.box((x, -D, .415), (2 * W / n - .004, .07, .65), wall, 4.6 + .35 * (i % 2), bevel=.008, jitter=0)
    k.box((0, -D - .05, .765), (3.16, .46, .07), "timber_light", 5.4, bevel=.02); k.box((0, -D, 2.46), (3.06, .11, .24), trim, 5, bevel=.012)
    for s in (-1, 0, 1): k.box((s * 1.15, -D - .13, .63), (.06, .22, .20), trim, 4.6, bevel=.012, taper=(1, 1))
    # roof and sign
    for i in range(7): y = -1.42 + 2.84 * (i + .5) / 7; k.box((0, y, 2.66 + .06 * (3 - abs(i - 3)) * 0 + .05 * i * .55), (3.42, .43, .055), a if i % 2 else "white", 4.8, rot=(4, 0, 0), bevel=.010, jitter=.1)
    k.box((0, -1.26, 3.06), (3.02, .12, .62), trim, 4.4, bevel=.025); k.box((0, -1.325, 3.06), (2.86, .03, .48), "cream", 5.4, bevel=.012, jitter=0); k.text(title, (0, -1.3425, 3.06), .30, trim, 3.0, width=2.62)
    for s in (-1, 1): k.box((s * 1.2, -1.20, 2.76), (.07, .07, .30), trim, 4.2)
    # awning with scalloped edge
    m = 13; w = 3.24 / m; y0, z0, y1, z1 = -1.24, 2.50, -1.98, 2.26
    for i in range(m):
        x0, x1 = -1.62 + w * i, -1.62 + w * (i + 1); c = a if i % 2 == 0 else b
        two_sided(k, [(x0, y0, z0), (x1, y0, z0), (x1, y1, z1), (x0, y1, z1)], [[0, 3, 2, 1]], c, 5, .1, -1.2)
        two_sided(k, [(x0, y1, z1), (x1, y1, z1), (x1, y1, z1 - .12), ((x0 + x1) / 2, y1, z1 - .20), (x0, y1, z1 - .12)], [[0, 4, 3, 2, 1]], c, 4.7, .1, -.8)
    for s in (-1, 1): k.tube([(s * 1.55, -1.24, 2.02), (s * 1.55, -1.94, 2.25)], [.018, .018], "iron", 4.6, sides=5)
    # inside: shelves with goods
    for z in (1.42, 1.90):
        k.box((0, D - .20, z), (2.7, .28, .04), "timber_light", 5, bevel=.008)
        for i in range(13):
            x = -1.22 + 2.44 * i / 12; c = ["canvas_red", "canvas_yellow", "canvas_green", "canvas_orange", "sky", "white"][(i * 5 + int(z * 10)) % 6]
            if (i + int(z * 10)) % 3: k.tube([(x, D - .20, z + .02), (x, D - .20, z + .17), (x, D - .20, z + .21), (x, D - .20, z + .26)], [.048, .048, .020, .020], c, 4.8, sides=7, jitter=.1)
            else: k.box((x, D - .20, z + .10), (.13, .14, .16), c, 4.6, bevel=.010)
    k.box((0, D - .30, .41), (2.7, .50, .62), "white", 4.8, bevel=.015); k.box((0, D - .32, .745), (2.76, .56, .05), "steel", 5, bevel=.010)
    k.box((0, 0, 2.42), (.50, .50, .04), "white", 5); lathe(k, [(.02, 2.40), (.02, 2.18), (.13, 2.06), (.12, 2.05)], trim, 5, 9, .1); k.blob((0, 0, 2.05), (.07,) * 3, "window_lit", 6, subdiv=1, amp=0)
    # menu board on the pillar, legible from the boardwalk
    k.box((-1.02, -D - .03, 1.60), (.78, .05, 1.00), "timber_dark", 4.4, bevel=.012); k.box((-1.02, -D - .062, 1.60), (.68, .02, .90), "iron", 2.4, jitter=0); k.text("MENU", (-1.02, -D - .074, 1.93), .085, "canvas_yellow", 5)
    for i, (dish, price) in enumerate(menu): z = 1.78 - .125 * i; k.text(dish, (-1.02, -D - .074, z), .062, "white", 5, width=.60, detail=1)
    top = .80
    if kind == "kottu":                                                    # griddle with kottu, spatulas, plates and king coconuts
        k.box((.62, -1.14, top + .05), (.92, .44, .09), "iron", 4, bevel=.012); k.box((.62, -1.14, top + .10), (.86, .38, .02), "steel", 3.4)
        rng = random.Random(2)
        for i in range(26): x, y = .62 + rng.gauss(0, .15), -1.14 + rng.gauss(0, .07); k.box((x, y, top + .125 + rng.uniform(0, .05)), (.055, .035, .022), ["canvas_yellow", "timber_light", "canvas_orange", "canvas_green", "cream", "canvas_red"][i % 6], 5, rot=(rng.uniform(-20, 20), rng.uniform(-20, 20), rng.uniform(0, 180)))
        for i in range(3): coconut(k, (.02 - .17 * (i % 2) - .0, -1.22 + .10 * (i // 1) * .9, top + .10 + (.0 if i < 2 else .13)), .105)
        k.tube([(1.28, -.95, .72), (1.28, -.95, 1.9), (1.28, D + .02, 2.0)], [.10, .10, .10], "steel", 4.4, sides=8)
    elif kind == "coconut":                                                # pile of king coconuts, blender, fruit
        for i, (x, y, z) in enumerate([(.30, -1.24, 0), (.54, -1.20, 0), (.78, -1.25, 0), (1.02, -1.21, 0), (.42, -1.22, .17), (.66, -1.22, .17), (.90, -1.23, .17), (.54, -1.22, .34), (.78, -1.22, .34)]): coconut(k, (x, y, top + .11 + z), .115)
        for i in range(5): k.blob((.02 - .13 * (i % 3), -1.28 + .13 * (i // 3), top + .07 + .0), (.065,) * 3, ["canvas_red", "canvas_yellow", "canvas_green"][i % 3], 5, subdiv=1, amp=.05, seed=i)
        k.box((1.20, D - .32, .87), (.18, .18, .20), "white", 5, bevel=.02); lathe(k, [(.075, .97), (.095, 1.22)], "canvas_orange", 5, 8, 0, (True, True), c=(1.20, D - .32))
    else:                                                                  # glass freezer with tubs of ice cream, cones
        k.box((.55, -1.10, top + .10), (1.40, .46, .20), "white", 5, bevel=.02)
        for i in range(5): c = ["coral_pink", "cream", "bark", "mint", "canvas_yellow"][i]; k.box((.03 + .26 * i, -1.10, top + .205), (.22, .36, .02), "steel", 4); k.blob((.03 + .26 * i, -1.10, top + .22), (.095, .15, .06), c, 5, subdiv=1, amp=.12, seed=i)
        for s in (-1, 1): k.box((.55 + s * .70, -1.10, top + .30), (.02, .46, .24), "steel", 5)
        k.box((.55, -1.10, top + .42), (1.44, .30, .02), "sky", 6, jitter=0)
        for i in range(4): x = -.42 + .11 * i; k.tube([(x, -1.18, top), (x, -1.18, top + .10)], [.045, .045], "steel", 5, sides=7); ice_cone(k, (x, -1.18, top + .04), ["coral_pink", "mint", "cream", "canvas_yellow"][i])
    k.box((1.40, -1.24, top + .07), (.20, .16, .13), "canvas_red", 5, bevel=.01); k.box((-.36, -1.30, top + .06), (.22, .16, .11), "steel", 5, bevel=.02)        # till, napkins
    return k.finish(name)


def coconut(k, c, r, straw=False):
    c = Vector(c); k.blob(c, (r, r, r * 1.12), "thambili", 4.6, subdiv=1, amp=.03, light=.9); k.tube([c + Vector((0, 0, r * .95)), c + Vector((0, 0, r * 1.18))], [r * .62, r * .34], "leaf_oak", 4, sides=6)
    if straw: k.tube([c + Vector((.02, 0, r)), c + Vector((.05, 0, r * 2.1))], [.009, .009], "canvas_red", 5, sides=5)


def ice_cone(k, c, col):
    c = Vector(c); k.tube([c, c + Vector((0, 0, .13))], [.008, .042], "timber_light", 5, sides=8); k.blob(c + Vector((0, 0, .155)), (.050, .050, .048), col, 5, subdiv=1, amp=.05); k.blob(c + Vector((0, 0, .215)), (.038, .038, .036), "white", 5, subdiv=1, amp=.05)


def food(name, kind):
    """What customers carry. Origin at the grip."""
    k = Kit(50)
    if kind == "coconut": coconut(k, (0, 0, 0), .095, True)
    elif kind == "icecream": ice_cone(k, (0, 0, -.10), "coral_pink")
    else:
        lathe(k, [(.05, -.01), (.115, .015), (.12, .02)], "white", 5, 12, 0, (True, True)); rng = random.Random(4)
        for i in range(16): a, d = rng.uniform(0, TAU), rng.uniform(0, .07); k.box((math.cos(a) * d, math.sin(a) * d, .035 + (.07 - d) * .4), (.045, .03, .02), ["canvas_yellow", "timber_light", "canvas_orange", "canvas_green", "cream"][i % 5], 5, rot=(rng.uniform(-20, 20), rng.uniform(-20, 20), rng.uniform(0, 180)))
        k.tube([(.07, -.05, .05), (.16, -.09, .09)], [.007, .009], "steel", 5, sides=4)
    return k.finish(name)


def shop_sign(name, words, col):
    """A-board that says the shop is open."""
    k = Kit(51)
    for s in (-1, 1): k.box((0, s * .17, .44), (.60, .035, .92), "timber", 4.8, rot=(s * 11, 0, 0), bevel=.01)
    M = Matrix.Translation((0, -.192, .46)) @ Matrix.Rotation(math.radians(-11), 4, "X"); old, k.M = k.M, k.M @ M
    k.box((0, 0, 0), (.50, .012, .74), "iron", 2.4, jitter=0); k.text("OPEN", (0, -.009, .20), .13, "canvas_yellow", 5)
    for i, w in enumerate(words): k.text(w, (0, -.009, .02 - .13 * i), .075, "white", 5, width=.42)
    k.M = old; return k.finish(name)


def beach_sign(name, title, lines, col="canvas_blue"):
    """Signpost with a painted board, 1.7 high."""
    k = Kit(sum(map(ord, title)))
    for s in (-1, 1): k.box((s * .62, 0, .85), (.10, .10, 1.75), "timber", 4.6, bevel=.014)
    k.box((0, 0, 1.30), (1.52, .07, .78), "white", 5, bevel=.02, jitter=0)
    for yaw in (0, 180):                                                    # both sides can be read
        M = Matrix.Rotation(math.radians(yaw), 4, "Z"); old, k.M = k.M, k.M @ M
        k.box((0, -.038, 1.55), (1.46, .02, .22), col, 4.6, bevel=.006, jitter=0); k.text(title, (0, -.052, 1.55), .13, "white", 5.4, width=1.34)
        for i, w in enumerate(lines): k.text(w, (0, -.040, 1.33 - .15 * i), .085, "navy", 4, width=1.30)
        k.M = old
    k.box((0, 0, 1.73), (1.66, .16, .05), col, 5, bevel=.01); return k.finish(name)


def beach_bin(name, col, label, icon):
    """Sorting bin with the footprint of the old cylinder: 1.1 across and 1.3 high. Origin in the middle of the cylinder.
    The word is painted on the front and the back."""
    k = Kit(60); n = 14; R = .515; H = .65
    for i in range(n):                                                      # barrel staves
        a0, a1 = TAU * i / n + .02, TAU * (i + 1) / n - .02; g = []
        for r, z in ((.90, -.62), (.985, -.30), (1.0, .05), (.965, .36)): g.append([(math.cos(a) * R * r, math.sin(a) * R * r, z) for a in (a0, a1)] + [(math.cos(a) * R * r * .90, math.sin(a) * R * r * .90, z) for a in (a1, a0)])
        k.loft(g, col, 4.3 + .35 * (i % 2), 0, (True, True))
    lathe(k, [(R * .86, -.60), (R * .86, .36)], col, 2.6, n, 0)
    for z in (-.50, .28): lathe(k, [(R * 1.0, z - .035), (R * 1.035, z - .03), (R * 1.035, z + .03), (R * 1.0, z + .035)], "iron", 4.6, n, 0)
    lathe(k, [(R * .98, .36), (R * 1.07, .38), (R * 1.07, .45), (R * .98, .53), (R * .55, .64), (R * .52, .65)], col, 5, n, .1, (False, True)); lathe(k, [(R * .99, .33), (R * .99, .37)], "white", 5, n, 0)
    lathe(k, [(R * .97, -.65), (R * .93, -.58)], "iron", 3.6, n, 0, (True, False))
    for yaw in (0, 180):
        M = Matrix.Rotation(math.radians(yaw), 4, "Z"); old, k.M = k.M, k.M @ M
        k.box((0, -R * 1.03, .455), (.44, .10, .105), "black", 3, rot=(-14, 0, 0), bevel=.012)
        k.box((0, -R * 1.015, .13), (.72, .06, .21), "cream", 5.4, bevel=.012, jitter=0); k.text(label, (0, -R * 1.015 - .033, .13), .115, col if col != "bin_yellow" else "timber_dark", 2.6, width=.64)
        y = -R * 1.02
        k.add([(0, y - .012, -.17)] + [(math.cos(TAU * i / 14) * .155, y - .006, -.17 + math.sin(TAU * i / 14) * .155) for i in range(14)], [[0, 1 + i, 1 + (i + 1) % 14] for i in range(14)], "white", 5, 0)
        def shape(P, c, s, dy=.020): k.add([(x * .62, y - dy, -.17 + (z - .455) * .62) for x, z in P], [list(range(len(P)))], c, s, 0)
        if icon == "bottle": shape([(-.062, .29), (.062, .29), (.072, .34), (.072, .47), (.035, .545), (.035, .60), (-.035, .60), (-.035, .545), (-.072, .47), (-.072, .34)], "bin_blue", 3.6)
        elif icon == "paper": shape([(-.10, .31), (.10, .31), (.10, .54), (.04, .60), (-.10, .60)], "bin_yellow", 4); [shape([(-.07, .37 + .06 * i), (.07, .37 + .06 * i), (.07, .39 + .06 * i), (-.07, .39 + .06 * i)], "white", 5, .024) for i in range(3)]
        else: shape([(0, .305), (.085, .345), (.118, .43), (.10, .515), (.035, .545), (0, .525), (-.035, .545), (-.10, .515), (-.118, .43), (-.085, .345)], "red", 4.4); shape([(0, .535), (.055, .585), (.10, .60), (.06, .545)], "leaf_oak", 4.6, .024)
        k.M = old
    return k.finish(name)


# ------------------------------------------------------------------ boats

def hull(k, L, W, H, out, inside, stripe=None, keel=-.38, sheer=.28, sections=9, transom=.78, thick=.05, floor=.05, rim="timber_light"):
    """Open hull along Y, bow at -Y. z 0 is the waterline. Returns the rim height function."""
    def half(t): return W / 2 * (transom + (1 - transom) * math.sin(min(1, t / .45) * math.pi / 2) if t < .45 else math.cos(((t - .45) / .55) ** 1.9 * math.pi / 2) ** .82)      # t 0 stern .. 1 bow
    def top(t): return H + sheer * t ** 2.4
    def low(t): return keel * (1 - max(0, (t - .72) / .28) ** 2 * 1.0) + (H * .55 * max(0, (t - .80) / .20) ** 2)
    S = [0, .15, .30, .45, .58, .70, .80, .88, .94, .98, 1]; Y = lambda t: L / 2 - L * t
    outer, inner = [], []
    for t in S:
        w, z1, z0 = max(.015, half(t)), top(t), low(t); y = Y(t)
        P = [(0, z0), (.50, z0 + (z1 - z0) * .10), (.86, z0 + (z1 - z0) * .42), (.97, z0 + (z1 - z0) * .74), (1.0, z1)]
        outer.append([(-w * a, y, z) for a, z in P[::-1]] + [(w * a, y, z) for a, z in P[1:]])
        wi = max(.01, w - thick); fl = max(floor, z0 + .08); fl = min(fl, z1 - .05); Q = [(0, fl), (.72, fl), (.92, fl + (z1 - fl) * .5), (1.0, z1)]
        inner.append([(-wi * a, y + (.0 if t < 1 else .05), z) for a, z in Q[::-1]] + [(wi * a, y + (.0 if t < 1 else .05), z) for a, z in Q[1:]])
    m = 9
    k.loft(outer, lambda f, i: (stripe if stripe and i % 8 in (0, 7) else out, 4.8 - (.9 if i % 8 in (3, 4) else 0)), 4.6, .15, (False, False), closed=False)
    k.loft([r[::-1] for r in inner], inside, 4.6, .3, (False, False), closed=False)
    k.add(outer[0], [list(range(m))], out, 4.6, .1); k.add([(x, y - thick, z) for x, y, z in inner[0]], [list(range(len(inner[0])))[::-1]], inside, 4.4)                    # transom
    for s in (0, -1):
        rows = []
        for a, b in zip(outer, inner):
            p, q = Vector(a[s]), Vector(b[s]); d = Vector((1 if p.x > 0 else -1, 0, 0)) * .035; rows.append([p + d + Vector((0, 0, -.02)), p + d + Vector((0, 0, .045)), q + Vector((0, 0, .045)), q + Vector((0, 0, -.02))])
        k.loft(rows if s == 0 else [r[::-1] for r in rows], rim, 5, .15)
    k.box((0, L / 2 - thick / 2, top(0) + .01), (half(0) * 2 + .06, thick + .07, .06), rim, 5, bevel=.01)
    return half, top, Y


def motor(k, y, z, col="canvas_red"):
    k.box((0, y + .12, z + .22), (.34, .42, .30), col, 4.8, bevel=.07, taper=(.86, .84)); k.box((0, y + .12, z + .05), (.30, .36, .07), "white", 5, bevel=.02); k.box((0, y + .12, z - .35), (.11, .20, .78), "iron", 4.4, bevel=.02); k.box((0, y + .20, z - .72), (.05, .34, .16), "iron", 4, bevel=.015)
    k.tube([(0, y - .08, z + .16), (0, y - .55, z + .24)], [.026, .022], "iron", 4.4, sides=6); k.tube([(0, y - .55, z + .24), (0, y - .70, z + .26)], [.030, .030], "rubber", 4, sides=6)
    for i in range(3): a = TAU * i / 3; k.box((math.cos(a) * .10, y + .40, z - .74 + math.sin(a) * .10), (.20, .02, .07), "steel", 5, rot=(20, -math.degrees(a), 0))


def player_boat(name):
    """The boat the player drives. Same outline as the old hull (5.9 x 2.1), clear floor where the player stands."""
    k = Kit(70); hf, top, Y = hull(k, 5.9, 2.12, .62, "white", "timber_light", "canvas_red", sheer=.30)
    for y in (-1.45, 1.42): k.box((0, y, .47), (1.86, .46, .06), "timber", 5, bevel=.015); k.box((0, y, .30), (1.4, .36, .30), "timber_dark", 4.4, bevel=.01)
    k.add([(-.62, -2.02, .73), (.62, -2.02, .73), (.10, -2.80, .88), (-.10, -2.80, .88)], [[0, 3, 2, 1]], "timber", 5.2)                                   # bow deck
    k.box((0, 2.15, .30), (.50, .34, .34), "canvas_red", 4.8, bevel=.04); k.tube([(.0, 2.15, .48), (0, 2.15, .55)], [.05, .05], "black", 4, sides=7)
    k.tube([(math.cos(TAU * i / 12) * .20 + .45, -2.0 + math.sin(TAU * i / 12) * .16, .775 + .012 * (i % 3)) for i in range(20)], [.022] * 20, "timber_grey", 5, sides=5); k.box((0, -2.55, .93), (.10, .16, .10), "steel", 5, bevel=.02)
    for s in (-1, 1):
        for y in (-1.0, .3, 1.5): k.tube([(s * 1.10, y, .52), (s * 1.12, y, .16)], [.075, .075], "white", 4.4, sides=8); k.tube([(s * 1.08, y, .66), (s * 1.10, y, .52)], [.012, .012], "timber_grey", 5, sides=4)
        k.box((s * .97, .0, .60), (.02, .012, .02), "steel", 4)
    motor(k, 2.98, .62); return k.finish(name)


def fishing_boat(name, a="canvas_blue", b="canvas_yellow", mark="SAGARA"):
    """Painted fishing boat with nets, floats, crates and a mast lamp. 7 m."""
    k = Kit(71); hf, top, Y = hull(k, 7.0, 2.3, .74, a, "timber_light", b, sheer=.62, transom=.74, keel=-.45)
    for y in (-1.6, .1, 1.7): k.box((0, y, .52), (2.0, .34, .06), "timber", 5, bevel=.012)
    k.box((0, 2.55, .72), (1.30, 1.1, .95), "white", 5, bevel=.03); k.box((0, 2.55, 1.24), (1.55, 1.35, .08), b, 5, bevel=.02); k.box((0, 1.985, .96), (1.0, .03, .34), "window", 4.6, jitter=0)
    for s in (-1, 1): k.box((s * .655, 2.55, .96), (.03, .70, .34), "window", 4.6, jitter=0); k.text(mark, (s * (hf(.80) + .02), Y(.80), .62), .22, "white", 5.4, yaw=90 * s + (-14 if s > 0 else 14), width=1.1)
    k.tube([(0, 2.55, 1.28), (0, 2.55, 3.0)], [.045, .03], "timber", 5, sides=6); k.tube([(-.5, 2.55, 2.3), (.5, 2.55, 2.3)], [.02, .02], "timber", 5, sides=5); k.blob((0, 2.55, 3.05), (.08,) * 3, "window_lit", 6, subdiv=1, amp=0)
    k.blob((0, -.75, .40), (.72, .58, .30), "teal", 4, subdiv=2, amp=.2, seed=5, flat=.3)                                            # nets
    for i in range(9): a_ = TAU * i / 9; k.blob((math.cos(a_) * .55, -.75 + math.sin(a_) * .45, .56), (.075,) * 3, "canvas_orange" if i % 2 else "white", 5, subdiv=1, amp=0)
    for i, y in enumerate((.75, 1.15)): k.box((-.45 + .9 * i, y, .26), (.62, .40, .30), "canvas_red" if i else "canvas_green", 4.6, bevel=.02)
    for s in (-1, 1): k.tube([(s * 1.02, -.3, .90), (s * 1.0, 2.9, .96)], [.035, .022], "timber", 5, sides=6)
    for i in range(2): k.blob((1.15 * (1 if i else -1), .9, .42), (.16, .16, .20), "canvas_orange", 5, subdiv=1, amp=0)
    motor(k, 3.55, .74, "iron"); return k.finish(name)


def oruwa(name):
    """Outrigger canoe with a sewn hull, balance log and a square sail, 6.4 m."""
    k = Kit(72); hf, top, Y = hull(k, 6.4, .74, .60, "timber", "timber_dark", None, sheer=.40, transom=.30, keel=-.30, thick=.035, rim="timber_light")
    k.tube([(-2.3, 2.2, -.02), (-2.3, 0, .02), (-2.3, -2.2, .06), (-2.3, -2.6, .16)], [.13, .15, .13, .05], "timber", 4.4, sides=8)
    for y in (-1.0, 1.2): k.tube([(.45, y, .70), (-.9, y, .86), (-1.9, y, .60), (-2.3, y, .12)], [.045, .042, .038, .034], "timber_light", 5, sides=6)
    k.box((0, .15, .66), (.62, .30, .05), "timber_light", 5, bevel=.01); k.tube([(0, -.4, .2), (0, -.5, 4.7)], [.055, .035], "timber_light", 5, sides=7); k.tube([(.1, -.4, .8), (1.15, -.2, 4.5)], [.04, .025], "timber_light", 5, sides=6)
    pts = []; nx, nz = 3, 6
    for j in range(nz + 1):
        v = j / nz; l, r = Vector((0, -.46, .95 + 3.55 * v)), Vector((.12 + 1.02 * v + .9 * (1 - v) * .55, -.38 + .18 * v, .98 + 3.45 * v))
        for i in range(nx + 1): u = i / nx; p = l.lerp(r, u); p.y -= .42 * math.sin(math.pi * u) * math.sin(math.pi * min(1, v + .12)); pts.append(p)
    m = nx + 1; two_sided(k, pts, [[j * m + i, (j + 1) * m + i, (j + 1) * m + i + 1, j * m + i + 1] for j in range(nz) for i in range(nx)], lambda f, i: ("canvas_orange" if (i // nx) in (1, 4) else "cream", 5), 5, .1, 0)
    return k.finish(name)


def sailboat(name, a="white", b="canvas_teal"):
    """Small sailing dinghy, 5 m, with main sail and jib."""
    k = Kit(73); hf, top, Y = hull(k, 5.0, 1.75, .50, a, "white", b, sheer=.22, transom=.70)
    k.box((0, -1.25, .58), (.9, 1.1, .05), a, 5, bevel=.01, taper=(.4, 1) if False else (1, 1)); k.box((0, .9, .42), (1.5, .30, .05), "timber", 5, bevel=.01)
    k.tube([(0, -.65, .1), (0, -.60, 6.0)], [.050, .028], "steel", 5, sides=7); k.tube([(0, -.62, 1.10), (0, 1.75, 1.18)], [.035, .030], "steel", 5, sides=6)
    def sail(P, col1, col2, bulge):
        n = 7; pts = []
        for j in range(n + 1):
            v = j / n; l = P[0].lerp(P[2], v); r = P[1].lerp(P[2], v)
            for i in range(4): u = i / 3; p = l.lerp(r, u); p.x += bulge * math.sin(math.pi * u) * math.sin(math.pi * min(1, v + .15)); pts.append(p)
        two_sided(k, pts, [[j * 4 + i, j * 4 + i + 1, (j + 1) * 4 + i + 1, (j + 1) * 4 + i] for j in range(n) for i in range(3)], lambda f, i: (col2 if (i // 3) in (2, 3) else col1, 5), 5, .1, 0)
    sail([Vector((0, -.56, 1.24)), Vector((0, 1.66, 1.30)), Vector((0, -.56, 5.85))], "white", b, .28); sail([Vector((0, -2.30, .80)), Vector((0, -.80, 1.05)), Vector((0, -.66, 4.7))], b, "white", .20)
    k.box((0, 2.52, .15), (.05, .10, 1.0), "timber", 5, bevel=.01); return k.finish(name)


def rowboat(name, a="canvas_green", b="white"):
    """Beached rowing boat, 3.6 m, oars inside."""
    k = Kit(74); hf, top, Y = hull(k, 3.6, 1.35, .46, a, "timber_light", b, sheer=.20, keel=-.20, transom=.75)
    for y in (-.75, .25, 1.15): k.box((0, y, .36), (1.16, .24, .045), "timber", 5, bevel=.01)
    for s in (-1, 1): k.tube([(s * .30, 1.35, .42), (s * .22, -1.0, .47)], [.022, .022], "timber_light", 5.4, sides=6); k.box((s * .205, -1.18, .475), (.15, .42, .025), "timber_light", 5.4, bevel=.008)
    return k.finish(name)


def buoy(name, a="canvas_red"):
    k = Kit(75); lathe(k, [(.10, -.35), (.42, -.15), (.46, .10), (.34, .30), (.12, .85), (.10, 1.15)], a, 4.8, 10, .1, (True, True)); lathe(k, [(.355, .28), (.24, .52)], "white", 5, 10, 0); k.blob((0, 0, 1.22), (.11,) * 3, "window_lit", 6, subdiv=1, amp=0); return k.finish(name)


def kite(name, a, b, style):
    """Kite whose face looks down its string: origin where the string is tied, sail in the XZ plane, tail hanging to -Z."""
    k = Kit(80); th = .02
    def tri(P, c, s=5):
        two_sided(k, P, [list(range(len(P)))], c, s, 0, -.6)
    if style == "diamond":
        T, B, L, R, C = (0, 0, .62), (0, 0, -.72), (-.52, .05, .12), (.52, .05, .12), (0, -.07, .12); tri([C, T, L], a); tri([C, R, T], b); tri([C, L, B], b); tri([C, B, R], a)
        k.tube([T, C, B], [.011] * 3, "timber_light", 5, sides=4); k.tube([L, C, R], [.011] * 3, "timber_light", 5, sides=4); low = B
    elif style == "bird":
        C, N, S = (0, -.05, 0), (0, -.02, .42), (0, 0, -.40)
        for q in (-1, 1): tri([C, N, (q * .55, .03, .30)][::q], a); tri([C, (q * .55, .03, .30), (q * 1.05, .10, .02)][::q], b); tri([C, (q * 1.05, .10, .02), (q * .48, .04, -.06)][::q], a); tri([C, (q * .48, .04, -.06), S][::q], b)
        k.tube([N, C, S], [.011] * 3, "timber_light", 5, sides=4); low = S
    else:
        C = (0, -.06, 0); n = 6
        for i in range(n): p, q = [(math.cos(TAU * j / n + TAU / 12) * .60, .02, math.sin(TAU * j / n + TAU / 12) * .60) for j in (i, i + 1)]; tri([C, p, q][::-1], [a, b, "white"][i % 3])
        low = (0, .02, -.52)
    k.tube([(low[0] + .10 * math.sin(i * 1.1), low[1] + .05 * math.cos(i * .9), low[2] - .20 * i) for i in range(11)], [.007] * 11, "white", 5, sides=3)
    for i in range(1, 6): p = Vector((low[0] + .10 * math.sin(2 * i * 1.1), low[1] + .05 * math.cos(2 * i * .9), low[2] - .40 * i)); c = a if i % 2 else b; [tri([p, p + Vector((q * .12, 0, .05)), p + Vector((q * .12, 0, -.05))][::q], c) for q in (-1, 1)]
    return k.finish(name)


def gull_part(name, part):
    """Gull in flight as three pieces for the existing flight script: body (0.75 long), left wing, right wing with the hinge at the origin."""
    k = Kit(85)
    if part == "body":
        k.tube([(0, .42, .02), (0, .30, .02), (0, .10, .01), (0, -.12, .01), (0, -.24, .04), (0, -.33, .06), (0, -.38, .06)], [(.10, .012), (.075, .045), (.105, .095), (.10, .095), (.065, .070), (.062, .062), (.03, .03)], lambda f, i: ("white", 5.2), sides=8, jitter=.1)
        k.tube([(0, -.37, .055), (0, -.46, .040)], [.020, .006], "canvas_yellow", 5, sides=5)
        for s in (-1, 1): k.blob((s * .052, -.335, .075), (.010,) * 3, "black", 4, subdiv=1, amp=0); k.tube([(s * .04, .10, -.07), (s * .045, .30, -.05)], [.008, .008], "canvas_orange", 5, sides=4)
    else:
        s = 1 if part == "left" else -1                                     # Unity left is Blender +X
        T = [(.04, -.13, .02), (.30, -.20, .05), (.58, -.10, .05), (.95, .14, .02), (.62, .10, .035), (.30, .13, .03), (.04, .14, .01)]
        P = [(s * x, y, z) for x, y, z in T] + [(s * x, y, z - .022) for x, y, z in T]; n = 7
        top = [[0, 1, 5, 6], [1, 2, 4, 5], [2, 3, 4]]
        f = top + [[a + n for a in q[::-1]] for q in top] + [[i, i + n, (i + 1) % n + n, (i + 1) % n] for i in range(n)]
        if s < 0: f = [q[::-1] for q in f]
        k.add(P, [q[::-1] for q in f], lambda fc, i: ("iron" if i in (2, 5) else "stone" if i < 3 else "white", 4.6), 5, .1)
    return k.finish(name)


def score_sign(name, wide, high, col, foot=0.0, base=False):
    """Board on two posts for lettering that the game writes while it runs. Origin in the middle of the board, the same on both
    sides, plain field wide x high. The posts reach foot below the origin."""
    k = Kit(77)
    for s in (-1, 1):
        k.box((s * (wide / 2 + .13), 0, (high / 2 + .20 - foot) / 2), (.13, .13, foot + high / 2 + .20), "timber", 4.6, bevel=.018)
        k.box((s * (wide / 2 + .13), 0, high / 2 + .23), (.18, .18, .06), col, 5, bevel=.016)
    k.box((0, 0, 0), (wide + .14, .09, high + .14), "white", 5, bevel=.02, jitter=0)
    for s in (-1, 1): k.box((0, s * .045, 0), (wide, .02, high), col, 3.4, bevel=.006, jitter=0)
    k.box((0, 0, -high / 2 - .12), (wide + .16, .07, .08), "timber", 4.2, bevel=.012)
    if base: lathe(k, [(.70, -foot), (.70, -foot + .10), (.64, -foot + .14), (0, -foot + .14)], "canvas_green", 3.8, 14, .05, (False, False))
    return k.finish(name)
