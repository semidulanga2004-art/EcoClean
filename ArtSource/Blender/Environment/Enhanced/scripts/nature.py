"""Trees, bushes, hedges, flowers, rocks, clouds, pond plants and garden crops."""
import math, random
from mathutils import Vector, Matrix
from ecokit import Kit

TAU = 2 * math.pi


# ------------------------------------------------------------------ trees

def crown(k, clumps, tufts, leaf, seed, zmin, zmax, subdiv=2):
    """Layered leaf mass: big clumps, small tufts sitting on them. Faces buried in a neighbour are removed."""
    solids = clumps + tufts
    def inside(p, skip):
        """Hidden in another clump? Clumps are flatter below their middle, so the underside keeps its faces."""
        for j, (c, r, _) in enumerate(solids):
            if j == skip: continue
            rz = r[2] * (.7 if j >= len(clumps) else .58) if p[2] < c[2] else r[2]
            if ((p[0] - c[0]) / (r[0] * .88)) ** 2 + ((p[1] - c[1]) / (r[1] * .88)) ** 2 + ((p[2] - c[2]) / (rz * .88)) ** 2 < 1: return True
        return False
    for j, (c, r, f) in enumerate(solids):
        small = j >= len(clumps)
        h = (c[2] - zmin) / (zmax - zmin)            # 0 low, 1 top of the crown
        k.blob(c, r, leaf[f], shade=(3.0 if small else 2.7) + 1.5 * h - (.9 if f == 1 else 0), subdiv=1 if small and subdiv == 1 else 2, amp=.05 if small else .075, freq=1.1, seed=seed * 10 + j,
               flat=.7 if small else .58, jitter=.35, light=1.25, keep=lambda p, j=j: not inside(p, j))


def limb(k, a, z0, reach, rise, r, bark, base=.12):
    out = Vector((math.cos(a), math.sin(a), 0))
    k.tube([out * base + Vector((0, 0, z0)), out * (base + reach * .5) + Vector((0, 0, z0 + rise * .36)), out * (base + reach) + Vector((0, 0, z0 + rise))],
           [r, r * .82, r * .55], bark, 4.1, sides=6, jitter=.5, caps=(False, False))


def oak(name, seed=1, leaf=("leaf_oak", "leaf_lime"), bark="bark_red", spread=1.0, stub=True):
    """Broad park oak: flared roots, sturdy trunk, open limbs and a domed, layered crown. About 4.3 wide, 5.3 high."""
    k = Kit(seed)
    rng = random.Random(seed)
    clumps = [((0, 0, 3.5), (1.62, 1.6, 1.12), 0), ((-.10, .06, 4.26), (1.36, 1.32, .90), 0)]
    n, a0 = 6, rng.uniform(0, 1)
    for i in range(n):                               # skirt
        a = a0 + TAU * i / n + rng.uniform(-.14, .14)
        d, r = 1.22 * spread, rng.uniform(.88, 1.0)
        clumps.append(((math.cos(a) * d, math.sin(a) * d, 2.92 + rng.uniform(-.1, .2)), (r, r, r * .8), 0))
    for i in range(3):                               # shoulders
        a = a0 + .5 + TAU * i / 3 + rng.uniform(-.2, .2)
        clumps.append(((math.cos(a) * 1.06, math.sin(a) * 1.06, 3.80 + rng.uniform(-.1, .14)), (.84, .84, .64), 1 if i == 0 else 0))
    tufts = []
    for i in range(9):
        a = a0 + 2.4 * i
        h = rng.uniform(0, 1)
        d = (2.0 - .95 * h) * spread
        tufts.append(((math.cos(a) * d, math.sin(a) * d, 2.95 + 1.75 * h), (rng.uniform(.30, .42),) * 2 + (rng.uniform(.26, .34),), 1 if i % 2 else 0))
    crown(k, clumps, tufts, leaf, seed, 2.7, 4.7)
    path = [(0, 0, -.06), (0, 0, .10), (.02, 0, .42), (.05, .02, 1.0), (.02, .04, 1.7), (0, 0, 2.6)]
    rad = [.58, .47, .37, .31, .29, .27]
    ridge = [.34, .28, .12, .04, 0, 0]
    k.tube(path, rad, bark, 3.8, sides=10, jitter=.55, caps=(False, False), mod=lambda i, a: 1 + ridge[i] * math.cos(5 * a))
    for i in range(4):
        limb(k, .7 + i * math.pi / 2 + rng.uniform(-.2, .2), 1.62 + .12 * i, .8, 1.0, .165, bark)
    if stub:                                          # sawn branch on the front
        k.tube([(-.2, -.17, 1.10), (-.43, -.36, 1.30)], [.10, .08], bark, 4.3, sides=6, caps=(False, False))
        k.tube([(-.428, -.358, 1.298), (-.444, -.371, 1.312)], [.08, .058], "timber_light", 5, sides=6, jitter=0, caps=(False, True))
    return k.finish(name)


def maple(name, seed=1, leaf=("leaf_lime", "leaf_oak"), bark="bark"):
    """Slender forked tree with separate leaf clouds on visible limbs. About 3.6 wide, 4.6 high."""
    k = Kit(seed)
    rng = random.Random(seed)
    a0 = rng.uniform(0, TAU)
    lean = Vector((math.cos(a0) * .10, math.sin(a0) * .10, 0))
    k.tube([(0, 0, -.05), (0, 0, .10), lean * .4 + Vector((0, 0, .5)), lean + Vector((0, 0, 1.25)), lean * 1.2 + Vector((0, 0, 1.9)), lean * 1.1 + Vector((0, 0, 3.1))],
           [.40, .31, .22, .185, .16, .09], bark, 3.9, sides=8, jitter=.55, caps=(False, False), mod=lambda i, a: 1 + (.26, .20, .06, 0, 0, 0)[i] * math.cos(4 * a))
    clumps = [((lean.x * 1.1, lean.y * 1.1, 3.72), (1.12, 1.08, .84), 0)]
    for i in range(4):
        a = a0 + .4 + TAU * i / 4 + rng.uniform(-.25, .25)
        z = 2.35 + .27 * i + rng.uniform(-.08, .08)
        d = 1.16 - .10 * i
        r = rng.uniform(.70, .84) - .05 * i
        clumps.append(((lean.x + math.cos(a) * d, lean.y + math.sin(a) * d, z), (r, r, r * .74), 1 if i == 1 else 0))
        limb(k, a, z - 1.05, d * .92, 1.0, .10, bark, .06)
    tufts = []
    for i in range(8):
        c, r, _ = clumps[i % len(clumps)]
        a = rng.uniform(0, TAU); h = rng.uniform(.1, .8)
        tufts.append(((c[0] + math.cos(a) * r[0] * .88, c[1] + math.sin(a) * r[1] * .88, c[2] + h * r[2] * .7), (rng.uniform(.22, .30),) * 2 + (rng.uniform(.18, .25),), i % 2))
    crown(k, clumps, tufts, leaf, seed + 50, 2.1, 4.3)
    return k.finish(name)


def linden(name, seed=1, leaf=("leaf_deep", "leaf_oak"), bark="bark_red", blossom=None):
    """Tidy round-headed tree in stacked tiers. About 3.2 wide, 3.55 high. blossom sprinkles small flowers over it."""
    k = Kit(seed)
    rng = random.Random(seed)
    a0 = rng.uniform(0, TAU)
    clumps = [((0, 0, 2.15), (1.30, 1.28, .86), 0), ((.04, -.03, 2.78), (1.02, 1.0, .74), 0)]
    for i in range(5):
        a = a0 + TAU * i / 5 + rng.uniform(-.12, .12)
        r = rng.uniform(.62, .72)
        clumps.append(((math.cos(a) * .92, math.sin(a) * .92, 1.86 + rng.uniform(-.06, .14)), (r, r, r * .82), i % 3 == 1))
    clumps = [(c, r, int(f)) for c, r, f in clumps]
    tufts = [((math.cos(a0 + 2.4 * i) * (1.42 - .8 * h), math.sin(a0 + 2.4 * i) * (1.42 - .8 * h), 1.9 + 1.35 * h), (rng.uniform(.2, .28),) * 2 + (rng.uniform(.17, .23),), i % 2) for i, h in enumerate([.1, .7, .35, .9, .2, .55, .8])]
    crown(k, clumps, tufts, leaf, seed + 90, 1.6, 3.2)
    k.tube([(0, 0, -.05), (0, 0, .08), (.01, 0, .34), (.02, .01, .95), (0, 0, 1.7)], [.38, .29, .20, .17, .17], bark, 3.9, sides=8, jitter=.55, caps=(False, False),
           mod=lambda i, a: 1 + (.30, .24, .08, 0, 0)[i] * math.cos(4 * a))
    for i in range(3): limb(k, a0 + 1 + TAU * i / 3, .98, .5, .62, .10, bark, .07)
    if blossom:
        for i in range(34):
            c, r, _ = clumps[rng.randrange(len(clumps))]
            u, v = rng.uniform(0, TAU), rng.uniform(-.1, .95)
            q = math.sqrt(max(0, 1 - v * v)); n = Vector((math.cos(u) * q, math.sin(u) * q, v))
            p = Vector(c) + Vector((n.x * r[0], n.y * r[1], n.z * r[2])) * 1.01
            if any(sum(((p[i2] - c2[i2]) / r2[i2]) ** 2 for i2 in range(3)) < .92 for c2, r2, _ in clumps if c2 is not c): continue
            petal(k, p, n, rng.uniform(.055, .085), blossom, rng)
    return k.finish(name)


def petal(k, p, n, r, col, rng, heart="yellow", count=5):
    """Tiny flat blossom facing n."""
    t = n.orthogonal().normalized(); b = n.cross(t); a0 = rng.uniform(0, TAU)
    pts = [p + n * r * .35]
    for i in range(count * 2):
        a = a0 + TAU * i / (count * 2); d = r if i % 2 == 0 else r * .52
        pts.append(p + (t * math.cos(a) + b * math.sin(a)) * d + n * (r * .12 if i % 2 == 0 else 0))
    k.add(pts, [[0, 1 + i, 1 + (i + 1) % (count * 2)] for i in range(count * 2)], col, 5.2, .5)


# ------------------------------------------------------------------ low plants

def bush(name, seed=1, leaf=("leaf_oak", "leaf_lime"), berries=None, size=(1.75, 1.10, 1.25), n=5):
    """Rounded shrub built from overlapping leaf clumps with a few twigs at the foot."""
    k = Kit(seed)
    rng = random.Random(seed)
    w, d, h = size
    clumps = [((0, 0, h * .50), (w * .33, d * .40, h * .48), 0)]
    for i in range(n):
        a = TAU * i / n + rng.uniform(-.3, .3)
        q = rng.uniform(.82, 1.05)
        clumps.append(((math.cos(a) * w * .27, math.sin(a) * d * .24, h * (.30 + .10 * rng.random())), (w * .23 * q, d * .28 * q, h * .32 * q), 1 if i == 1 else 0))
    tufts = [((math.cos(2.4 * i) * w * .36, math.sin(2.4 * i) * d * .36, h * (.35 + .5 * rng.random() * (i % 2))), (w * .10, w * .10, w * .085), i % 2) for i in range(4)]
    crown(k, clumps, tufts, leaf, seed + 200, h * .15, h * .9)
    for i in range(3):
        a = TAU * i / 3 + .5
        k.tube([(math.cos(a) * .05, math.sin(a) * .05, -.03), (math.cos(a) * w * .13, math.sin(a) * d * .13, h * .26)], [.032, .02], "bark", 3.6, sides=5, caps=(False, False))
    if berries:
        for i in range(46):
            c, r, _ = clumps[rng.randrange(0, len(clumps))]
            u, v = rng.uniform(0, TAU), rng.uniform(0, .9); q = math.sqrt(1 - v * v); nn = Vector((math.cos(u) * q, math.sin(u) * q, v))
            p = Vector(c) + Vector((nn.x * r[0], nn.y * r[1], nn.z * r[2])) * 1.02
            if any(sum(((p[j] - c2[j]) / r2[j]) ** 2 for j in range(3)) < .95 for c2, r2, _ in clumps if c2 is not c): continue
            petal(k, p, nn, rng.uniform(.038, .052), berries, rng, count=4)
    return k.finish(name)


def hedge(name, seed=1, length=2.0, height=1.8, depth=1.1, leaf="leaf_deep"):
    """Clipped hedge section. Bumpy leaf faces, straight ends that meet the next section."""
    k = Kit(seed)
    rng = random.Random(seed)
    nx, rows = 4, [(-.47, .0), (-.50, .30), (-.485, .68), (-.44, .95), (-.20, 1.0), (.20, 1.0), (.44, .95), (.485, .68), (.50, .30), (.47, .0)]
    g = []
    for i in range(nx + 1):
        x = -length / 2 + length * i / nx
        end = i in (0, nx)
        g.append([Vector((x + (0 if end else rng.uniform(-.10, .10)), y * depth + (0 if end else rng.uniform(-.055, .055)), z * height + (0 if end or z == 0 else rng.uniform(-.06, .06)))) for y, z in rows])
    pts = [p for r in g for p in r]; m = len(rows)
    def tone(face, i):
        return (leaf, 2.5 + 1.7 * face.calc_center_median().z / height + .9 * face.normal.z)
    f = []
    for i in range(nx):
        for j in range(m - 1):
            a, b, c, d = i * m + j, (i + 1) * m + j, (i + 1) * m + j + 1, i * m + j + 1
            f += [[a, b, c], [a, c, d]] if (i + j) % 2 else [[a, b, d], [b, c, d]]
    k.add(pts, [q[::-1] for q in f], tone, 4, .45)
    for i in range(7):                                  # leaf tufts break the straight outline
        s = rng.choice((-1, 1))
        k.blob((rng.uniform(-.42, .42) * length, s * depth * .47, height * rng.uniform(.25, .85)), (rng.uniform(.16, .24), .08, rng.uniform(.13, .2)), "leaf_oak" if i % 3 == 0 else leaf, 3.4, subdiv=1, amp=.1, seed=seed * 7 + i, light=1.1)
    for i in range(3):
        k.blob((rng.uniform(-.4, .4) * length, rng.uniform(-.2, .2), height * .985), (rng.uniform(.2, .3), rng.uniform(.16, .24), .07), leaf, 4.2, subdiv=1, amp=.1, seed=seed * 9 + i, light=1)
    return k.finish(name)


def leafblade(k, base, a, length, width, bend, col, shade, z0=0.0, segs=3):
    """Bent blade, one face each side."""
    out = Vector((math.cos(a), math.sin(a), 0)); side = Vector((-out.y, out.x, 0))
    pts = []
    for i in range(segs + 1):
        t = i / segs
        p = Vector(base) + out * bend * t * t + Vector((0, 0, z0 + length * (t - .30 * bend / max(length, .01) * t * t)))
        w = width * (1 - t) ** .8 * .5
        pts += [p - side * w, p + side * w]
    f = []
    for i in range(segs):
        q = [2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2]
        f += [q, q[::-1]]
    k.add(pts, f, col, shade, .5)


def flower(name, kind, seed=1):
    """Clump of 3 to 5 flowers, about 0.45 m high."""
    k = Kit(seed)
    rng = random.Random(seed)
    n = {"lavender": 6, "tulip": 4, "daisy": 4, "poppy": 4, "bluebell": 4}[kind]
    for i in range(n):
        a = TAU * i / n + rng.uniform(-.3, .3)
        d = rng.uniform(.05, .15)
        b = Vector((math.cos(a) * d, math.sin(a) * d, 0))
        h = rng.uniform(.27, .42) * (1.05 if kind == "lavender" else 1)
        top = b * rng.uniform(1.3, 1.8) + Vector((0, 0, h))
        k.tube([b * .7, b * 1.05 + Vector((0, 0, h * .55)), top], [.011, .010, .008], "leaf_deep", 3.6, sides=4, caps=(False, False))
        up = Vector((b.x * .8, b.y * .8, .55)).normalized()
        if kind == "daisy":
            col = rng.choice(["white", "white", "cream"]); t = up.orthogonal().normalized(); q = up.cross(t)
            m = 8
            for j in range(m):
                aa = TAU * j / m; dr = t * math.cos(aa) + q * math.sin(aa); sd = up.cross(dr)
                pts = [top + dr * .018, top + dr * .055 + sd * .021 + up * .008, top + dr * .088 + up * .002, top + dr * .055 - sd * .021 + up * .008]
                k.add(pts, [[0, 1, 2, 3], [3, 2, 1, 0]], col, 5, .5)
            k.blob(top + up * .012, (.026, .026, .018), "orange", 5, subdiv=1, amp=0, light=.5)
        elif kind == "tulip":
            col = ["red", "yellow", "pink", "orange"][i % 4]
            rings = [[top + Vector((math.cos(TAU * j / 6) * r, math.sin(TAU * j / 6) * r, z)) for j in range(6)] for r, z in ((.012, -.005), (.040, .020), (.044, .055))]
            tips = [top + Vector((math.cos(TAU * j / 6) * (.030 if j % 2 else .036), math.sin(TAU * j / 6) * (.030 if j % 2 else .036), .098 if j % 2 == 0 else .062)) for j in range(6)]
            k.loft(rings + [tips], col, 4.6, .4, (True, True))
        elif kind == "poppy":
            col = ["red", "red", "orange", "pink"][i % 4]
            rings = [[top + Vector((math.cos(TAU * j / 7) * r, math.sin(TAU * j / 7) * r, z + (.010 if j % 2 else 0) * (r > .05))) for j in range(7)] for r, z in ((.012, -.006), (.048, .012), (.074, .040))]
            k.loft(rings, col, 4.4, .5, (True, False)); k.loft([r[::-1] for r in rings], col, 3.6, .3, (False, False))
            k.blob(top + Vector((0, 0, .022)), (.018, .018, .016), "black", 4, subdiv=1, amp=0, light=.4)
        elif kind == "lavender":
            for j in range(4):
                k.blob(top + Vector((0, 0, -.080 + .040 * j)), (.023 - .003 * j, .023 - .003 * j, .024), "purple", 4.2 + .3 * j, subdiv=1, amp=.12, seed=i * 5 + j, light=.8)
        else:
            for j in range(4):
                aa = a + j * 1.6; c = top + Vector((math.cos(aa) * .030, math.sin(aa) * .030, -.030 * j))
                rings = [[c + Vector((math.cos(TAU * m / 5) * r, math.sin(TAU * m / 5) * r, z)) for m in range(5)] for r, z in ((.024, -.042), (.018, -.022), (.007, .0))]
                k.loft(rings, "sky" if (i + j) % 3 else "purple", 4.6, .4, (False, True))
    for i in range(6):
        a = TAU * i / 6 + rng.uniform(-.3, .3)
        leafblade(k, (math.cos(a) * .03, math.sin(a) * .03, 0), a, rng.uniform(.13, .22), .040, rng.uniform(.06, .12), "leaf_oak", 3.7, segs=2)
    return k.finish(name)


def grass(name, seed=1, blades=9, h=.26, col="grass"):
    k = Kit(seed); rng = random.Random(seed)
    for i in range(blades):
        a = TAU * i / blades + rng.uniform(-.35, .35); d = rng.uniform(.01, .07)
        leafblade(k, (math.cos(a) * d, math.sin(a) * d, -.01), a, h * rng.uniform(.6, 1.1), .032, rng.uniform(.03, .11), col if i % 3 else "leaf_oak", 4.2, segs=2)
    return k.finish(name)


def rock(name, seed=1, size=(1, .85, .75), col="stone", moss=True):
    """Weathered boulder with a flat foot and moss on top."""
    k = Kit(seed)
    for f in k.blob((0, 0, size[2] * .36), (size[0] / 2, size[1] / 2, size[2] * .62), col, 3.6, subdiv=2, amp=.22, freq=1.3, seed=seed, flat=.55, ratio=.62, jitter=.45, light=1.0):
        c = f.calc_center_median()
        if moss and f.normal.z > .72 and c.z > size[2] * .6: k.paint(f, "leaf_oak", 3.6, .5)
    return k.finish(name)


def cloud(name, seed=1):
    """Puffy cloud, 1 unit wide. White above, soft blue-grey below."""
    k = Kit(seed); rng = random.Random(seed)
    parts = [((0, 0, .10), (.24, .19, .15)), ((-.21, .01, .05), (.18, .15, .11)), ((.22, -.02, .055), (.17, .14, .11)), ((-.09, -.08, .16), (.14, .12, .10)), ((.10, .06, .17), (.13, .12, .095)), ((-.36, .0, .02), (.11, .10, .065)), ((.37, .02, .02), (.12, .10, .065))]
    def inside(p, s): return any(j != s and p[2] > c[2] and sum(((p[i] - c[i]) / (r[i] * .86)) ** 2 for i in range(3)) < 1 for j, (c, r) in enumerate(parts))
    for j, (c, r) in enumerate(parts):
        c = tuple(v + rng.uniform(-.02, .02) for v in c)
        for f in k.blob(c, r, "white", 5.6, subdiv=2, amp=.05, freq=1.4, seed=seed * 20 + j, flat=.45, jitter=.3, light=0, keep=lambda p, j=j: not inside(p, j)):
            n = f.normal.z
            k.paint(f, "white" if n > -.15 else "foam", 6 if n > .3 else 5 if n > -.15 else 4.0, .3)
    return k.finish(name)


def lily(name, seed=1, flower_col="pink"):
    """Group of floating pads with one open water lily."""
    k = Kit(seed); rng = random.Random(seed)
    for i, (x, y, r) in enumerate([(0, 0, .42), (.62, .22, .30), (-.40, .44, .26), (.28, -.52, .24)]):
        a0 = rng.uniform(0, TAU); n = 12
        pts = [(x, y, .012)] + [(x + math.cos(a0 + .25 + (TAU - .5) * j / n) * r, y + math.sin(a0 + .25 + (TAU - .5) * j / n) * r, .012 + .022 * (j % 2)) for j in range(n + 1)]
        k.add(pts, [[0, j + 1, j + 2] for j in range(n)], "leaf_deep" if i % 2 else "leaf_oak", 4, .6)
    c = Vector((.06, .04, .03))
    for ring, (m, r, z, s) in enumerate([(8, .17, .035, 4.4), (6, .115, .075, 5.2), (4, .06, .10, 6)]):
        for j in range(m):
            a = TAU * j / m + ring * .4; d = Vector((math.cos(a), math.sin(a), 0)); q = Vector((-d.y, d.x, 0))
            k.add([c, c + d * r * .6 + q * r * .28 + Vector((0, 0, z * .5)), c + d * r + Vector((0, 0, z)), c + d * r * .6 - q * r * .28 + Vector((0, 0, z * .5))], [[0, 1, 2, 3], [3, 2, 1, 0]], flower_col, s, .4)
    k.blob(c + Vector((0, 0, .05)), (.03, .03, .03), "yellow", 5, subdiv=1, amp=0)
    return k.finish(name)


def reeds(name, seed=1):
    k = Kit(seed); rng = random.Random(seed)
    for i in range(16):
        a = rng.uniform(0, TAU); d = rng.uniform(0, .26)
        leafblade(k, (math.cos(a) * d, math.sin(a) * d, -.05), a, rng.uniform(.7, 1.15), .045, rng.uniform(.08, .30), "leaf_oak" if i % 3 else "leaf_lime", 3.6)
    for i in range(4):
        a = rng.uniform(0, TAU); d = rng.uniform(.03, .2); h = rng.uniform(.95, 1.25); x, y = math.cos(a) * d, math.sin(a) * d
        k.tube([(x, y, 0), (x * 1.2, y * 1.2, h)], [.012, .009], "leaf_deep", 4, sides=4, caps=(False, False))
        k.tube([(x * 1.2, y * 1.2, h - .02), (x * 1.21, y * 1.21, h + .02), (x * 1.24, y * 1.24, h + .15), (x * 1.25, y * 1.25, h + .18)], [.012, .032, .032, .008], "bark", 3.2, sides=6)
        k.tube([(x * 1.25, y * 1.25, h + .17), (x * 1.27, y * 1.27, h + .26)], [.007, .003], "timber_light", 5, sides=4)
    return k.finish(name)


# ------------------------------------------------------------------ garden

def crops(name, w=8.9, d=6.2, seed=5):
    """Vegetable rows for the raised garden: cabbages, carrots, tomatoes on canes, pumpkins, lettuce, sunflowers."""
    k = Kit(seed); rng = random.Random(seed)
    rows = 6
    for r in range(rows):                                # furrows
        y = -d / 2 + d * (r + .5) / rows; q = d / rows
        ring = lambda x: [(x, y - q * .5, 0), (x, y - q * .28, .10), (x, y, .135), (x, y + q * .28, .10), (x, y + q * .5, 0)]
        xs = [-w / 2 + w * i / 12 for i in range(13)]
        k.loft([[(a, b + (rng.uniform(-.02, .02) if 0 < j < 4 else 0), c + (rng.uniform(-.02, .02) if 0 < j < 4 else 0)) for j, (a, b, c) in enumerate(ring(x))][::-1] for x in xs], "soil", 4, .7, (False, False), closed=False)
        kind = ["cabbage", "carrot", "tomato", "lettuce", "pumpkin", "sunflower"][r]
        n = {"cabbage": 10, "carrot": 15, "tomato": 8, "lettuce": 12, "pumpkin": 7, "sunflower": 8}[kind]
        for i in range(n):
            c = Vector((-w / 2 + w * (i + .5) / n + rng.uniform(-.06, .06), y + rng.uniform(-.05, .05), .12))
            if kind in ("cabbage", "lettuce"):
                col = "leaf_blue" if kind == "cabbage" else "leaf_lime"
                k.blob(c + Vector((0, 0, .09)), (.12, .12, .11), "leaf_lime" if kind == "cabbage" else "leaf_oak", 4.6, subdiv=1, amp=.1, seed=i, light=.8)
                for j in range(6):
                    a = TAU * j / 6 + rng.uniform(-.2, .2); o = Vector((math.cos(a), math.sin(a), 0)); s = Vector((-o.y, o.x, 0))
                    k.add([c + o * .05, c + o * .17 + s * .10 + Vector((0, 0, .10)), c + o * .25 + Vector((0, 0, .15)), c + o * .17 - s * .10 + Vector((0, 0, .10))], [[0, 1, 2, 3], [3, 2, 1, 0]], col, 4, .6)
            elif kind == "carrot":
                k.tube([c + Vector((0, 0, -.02)), c + Vector((0, 0, .045))], [.034, .024], "orange", 4.4, sides=6)
                for j in range(5): leafblade(k, c + Vector((0, 0, .03)), TAU * j / 5 + rng.random(), rng.uniform(.18, .28), .045, .08, "leaf_oak", 4, segs=2)
            elif kind == "tomato":
                k.tube([c, c + Vector((0, 0, .95))], [.014, .012], "timber_light", 4, sides=4)
                for j in range(4): k.blob(c + Vector((rng.uniform(-.07, .07), rng.uniform(-.07, .07), .22 + .19 * j)), (.15 - .018 * j, .15 - .018 * j, .10), "leaf_deep", 3.6 + .3 * j, subdiv=1, amp=.15, seed=i * 4 + j)
                for j in range(4):
                    a = rng.uniform(0, TAU); k.blob(c + Vector((math.cos(a) * .14, math.sin(a) * .14, .25 + .16 * j)), (.045,) * 3, "red", 4.6, subdiv=1, amp=0, light=.8)
            elif kind == "pumpkin":
                R = rng.uniform(.13, .19)
                k.tube([c + Vector((0, 0, z * R)) for z in (-.1, .25, .8, 1.25, 1.4)], [R * .55, R * .98, R * 1.12, R * .75, R * .2], "orange", 4.3, sides=10, jitter=.3, mod=lambda i2, a: 1 + .07 * math.cos(5 * a))
                k.tube([c + Vector((0, 0, R * 1.32)), c + Vector((.02, 0, R * 1.75))], [.018, .012], "leaf_deep", 3.6, sides=5)
                for j in range(3): leafblade(k, c, rng.uniform(0, TAU), .16, .16, .22, "leaf_deep", 3.8, segs=2)
            else:
                h = rng.uniform(1.0, 1.35)
                k.tube([c, c + Vector((0, 0, h))], [.020, .014], "leaf_deep", 4, sides=5)
                t = c + Vector((0, -.03, h)); m = 10
                for j in range(m):
                    a = TAU * j / m; o = Vector((math.cos(a), -.15, math.sin(a))); s = Vector((-math.sin(a), 0, math.cos(a)))
                    k.add([t + o * .07 + s * .028, t + o * .17, t + o * .07 - s * .028], [[0, 1, 2], [2, 1, 0]], "yellow", 4.4, .5)
                k.blob(t + Vector((0, -.015, 0)), (.075, .03, .075), "bark", 3, subdiv=1, amp=.05)
                for j in range(3): leafblade(k, c + Vector((0, 0, h * (.25 + .2 * j))), rng.uniform(0, TAU), .08, .13, .20, "leaf_oak", 4, segs=2)
    return k.finish(name)


def hills(name, seed=9, r0=150, r1=290):
    """Low rolling hills with dark woods around the park, so the world does not end in a flat plane."""
    k = Kit(seed); rng = random.Random(seed); n = 48; rings = []
    prof = [(r0, 0), (r0 + 22, .35), (r0 + 55, 1.0), (r0 + 95, .75), (r1, 0)]
    hts = [9 + 7 * math.sin(i * .55) + 6 * math.sin(i * 1.31 + 1) + rng.uniform(-2, 2) for i in range(n)]
    for r, f in prof:
        rings.append([(math.cos(TAU * i / n) * (r + rng.uniform(-6, 6) * (0 < f)), math.sin(TAU * i / n) * (r + rng.uniform(-6, 6) * (0 < f)), max(0, hts[i]) * f - .4) for i in range(n)])
    k.loft([r[::-1] for r in rings], "grass", 3.6, .8, (False, False))
    for i in range(90):
        a = rng.uniform(0, TAU); r = rng.uniform(r0 + 8, r0 + 62); j = int(a / TAU * n) % n; f = min(1, (r - r0) / 55)
        s = rng.uniform(4, 8)
        k.blob((math.cos(a) * r, math.sin(a) * r, max(0, hts[j]) * f * .85 + s * .42), (s * .8, s * .8, s * .72), rng.choice(["leaf_deep", "leaf_blue", "leaf_oak"]), 2.8, subdiv=1, amp=.12, seed=i, flat=.7, light=1)
    return k.finish(name)
