"""Lawns, paving, kerbs, fountain and pond for the park.

Everything here is laid out in Unity metres: x to the east, z to the north, h up. U() converts to Blender.
Area 1 is measured from the park centre, Area 2 from its gate.
"""
import bpy, bmesh, math, os, random
import numpy as np
from mathutils import Vector
import ecokit
from ecokit import Kit

TAU = 2 * math.pi


def U(x, z, h=0.0):
    return Vector((-x, -z, h))


def material(name, colour):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"); b.inputs["Base Color"].default_value = (*colour, 1); b.inputs["Roughness"].default_value = .6
    return m


def raw(name, pts, faces, mat, uvs=None, cols=None, smooth=False):
    """Mesh with its own material, optional per-vertex uv and colour (r foam, g depth, b flow phase)."""
    old = bpy.data.objects.get(name)
    if old: bpy.data.objects.remove(old, do_unlink=True)
    me = bpy.data.meshes.new(name); me.from_pydata([tuple(p) for p in pts], [], faces)
    if uvs:
        l = me.uv_layers.new(name="UVMap")
        for lp in me.loops: l.data[lp.index].uv = uvs[lp.vertex_index]
    if cols:
        c = me.color_attributes.new("Col", "FLOAT_COLOR", "POINT")
        for i, v in enumerate(cols): c.data[i].color = (*v, 1)
    for p in me.polygons: p.use_smooth = smooth
    me.materials.append(mat)
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
    return ob


# ------------------------------------------------------------------ shapes

class Rect:
    def __init__(self, cx, cz, w, d, top=.045):
        self.x0, self.x1, self.z0, self.z1, self.top = cx - w / 2, cx + w / 2, cz - d / 2, cz + d / 2, top

    def has(self, x, z): return self.x0 <= x <= self.x1 and self.z0 <= z <= self.z1

    def minus(self, o):
        """What is left of this rectangle after cutting o out."""
        if o.x0 >= self.x1 or o.x1 <= self.x0 or o.z0 >= self.z1 or o.z1 <= self.z0: return [self]
        out = []
        def add(x0, x1, z0, z1):
            if x1 - x0 > .02 and z1 - z0 > .02:
                r = Rect(0, 0, 0, 0, self.top); r.x0, r.x1, r.z0, r.z1 = x0, x1, z0, z1; out.append(r)
        a0, a1 = max(self.x0, o.x0), min(self.x1, o.x1)
        add(self.x0, a0, self.z0, self.z1); add(a1, self.x1, self.z0, self.z1); add(a0, a1, self.z0, max(self.z0, o.z0)); add(a0, a1, min(self.z1, o.z1), self.z1)
        return out


class Band:
    """Ring between two radii around the centre."""
    def __init__(self, r0, r1, top): self.r0, self.r1, self.top = r0, r1, top

    def has(self, x, z): return self.r0 <= math.hypot(x, z) <= self.r1


def tone(rng):
    t = rng.random()
    return ("stone_warm", 4.2) if t < .13 else ("path", 4 + rng.choice((-.7, -.2, 0, .2, .7)))


def flat(k, pts, col, shade, jitter=0):
    """One level face that always looks up."""
    area = sum(a.x * b.y - b.x * a.y for a, b in zip(pts, pts[1:] + pts[:1]))
    i = list(range(len(pts)))
    k.add(pts, [i if area > 0 else i[::-1]], col, shade, jitter)


def paver(k, pts, h, rng, gap=.022):
    c = sum((Vector(p) for p in pts), Vector((0, 0))) / len(pts)
    q = [U(*(Vector(p) + (c - Vector(p)).normalized() * gap), h + rng.uniform(-.004, .004)) for p in pts]
    col, s = tone(rng)
    flat(k, q, col, s, .25)


BASES = []      # mortar slabs, added after the stones so the graphics card can skip what the stones cover


def lay_bases(k):
    for pts in BASES: flat(k, pts, "stone_warm", 2.6)
    BASES.clear()


def pave_rect(k, r, rng, size=(1.05, .72), skip=None):
    """Running bond, long side across the way."""
    w, d = r.x1 - r.x0, r.z1 - r.z0
    along_x = w >= d                          # direction people walk
    L, W = (w, d) if along_x else (d, w)
    rows = max(1, round(L / size[1])); cols = max(1, round(W / size[0]))
    f = (lambda a, b: (r.x0 + a, r.z0 + b)) if along_x else (lambda a, b: (r.x0 + b, r.z0 + a))
    base = [U(r.x0, r.z0, r.top - .014), U(r.x1, r.z0, r.top - .014), U(r.x1, r.z1, r.top - .014), U(r.x0, r.z1, r.top - .014)]
    BASES.append(base)
    for i in range(rows):
        a0, a1 = L * i / rows, L * (i + 1) / rows; off = .5 if i % 2 else 0
        cuts = [0] + [W * (j + 1 - off) / cols for j in range(cols + 1) if 0 < W * (j + 1 - off) / cols < W - .01] + [W]
        for b0, b1 in zip(cuts, cuts[1:]):
            c = f((a0 + a1) / 2, (b0 + b1) / 2)
            if skip and skip(*c): continue
            p = [f(a0, b0), f(a1, b0), f(a1, b1), f(a0, b1)]
            paver(k, p if along_x else p[::-1], r.top, rng)


def pave_band(k, b, rng, depth=.75, length=1.1):
    n = max(1, round((b.r1 - b.r0) / depth)); m = 72
    rim = lambda r: [U(math.sin(TAU * i / m) * r, math.cos(TAU * i / m) * r, b.top - .014) for i in range(m)]
    a, c = rim(max(b.r0, .001)), rim(b.r1)
    BASES.extend([a[i], a[(i + 1) % m], c[(i + 1) % m], c[i]] for i in range(m))
    for i in range(n):
        r0, r1 = b.r0 + (b.r1 - b.r0) * i / n, b.r0 + (b.r1 - b.r0) * (i + 1) / n
        cnt = max(8, round(TAU * (r0 + r1) / 2 / length)); off = rng.random()
        for j in range(cnt):
            t0, t1 = TAU * (j + off) / cnt, TAU * (j + 1 + off) / cnt
            P = lambda t, r: (math.sin(t) * r, math.cos(t) * r)
            paver(k, [P(t0, r0), P(t1, r0), P(t1, r1), P(t0, r1)], b.top, rng)


def kerb(k, p, q, rng, h=.085, w=.17, col="stone"):
    """One kerb stone from p to q (both on the edge line, stone sits outside to the left of p->q)."""
    p, q = Vector(p), Vector(q); d = (q - p); L = d.length; d /= L; n = Vector((-d.y, d.x)); g = .012
    a, b = p + d * g, q - d * g
    lo = [a, b, b + n * w, a + n * w]; c = .022
    hi = [a + d * c + n * c, b - d * c + n * c, b - d * c + n * (w - c), a + d * c + n * (w - c)]
    h = h + rng.uniform(-.010, .010)
    pts = [U(*v, -.02) for v in lo] + [U(*v, h - .02) for v in lo] + [U(*v, h) for v in hi]
    f = [[8, 9, 10, 11]]
    for i in range(4):
        j = (i + 1) % 4; f += [[i, j, 4 + j, 4 + i], [4 + i, 4 + j, 8 + j, 8 + i]]
    k.add(pts, f, col, 4 + rng.choice((-.7, -.2, .3, .7)), .2)


def kerb_line(k, p, q, rng, blocked, step=.62):
    """Kerb stones along p->q with openings where another path joins. The outside is to the left."""
    p, q = Vector(p), Vector(q); L = (q - p).length; n = max(1, round(L / step)); d = (q - p) / L; out = Vector((-d.y, d.x))
    for i in range(n):
        a, b = p + d * L * i / n, p + d * L * (i + 1) / n; m = (a + b) / 2 + out * .10
        if not blocked(m.x, m.y): kerb(k, a, b, rng)


def kerb_ring(k, r, rng, blocked, outside=True, step=.62):
    n = round(TAU * r / step)
    P = lambda t: (math.sin(t) * r, math.cos(t) * r)
    for i in range(n):
        t0, t1 = TAU * i / n, TAU * (i + 1) / n; tm = (t0 + t1) / 2; rr = r + (.1 if outside else -.1)
        if blocked(math.sin(tm) * rr, math.cos(tm) * rr): continue
        kerb(k, *((P(t0), P(t1)) if outside else (P(t1), P(t0))), rng)


def setts(k, r, rng, where, h):
    """Flush row of small dark stones that covers the joint where a straight way meets a ring."""
    n = round(TAU * r / .26)
    for i in range(n):
        t0, t1 = TAU * i / n, TAU * (i + 1) / n; tm = (t0 + t1) / 2
        if not where(math.sin(tm) * r, math.cos(tm) * r): continue
        P = lambda t, q: (math.sin(t) * q, math.cos(t) * q)
        q = [P(t0, r - .10), P(t1, r - .10), P(t1, r + .10), P(t0, r + .10)]
        c = sum((Vector(p) for p in q), Vector((0, 0))) / 4
        flat(k, [U(*(Vector(p) + (c - Vector(p)).normalized() * .010), h) for p in q], "stone_dark" if i % 3 else "stone", 4.4, .5)


# ------------------------------------------------------------------ layouts

RING, PLAZA = Band(11.5, 14.5, .036), Band(3.2, 6.0, .036)
A1_RECTS = {"south": Rect(0, -15.35, 4, 19.3, .046), "north": Rect(0, 15.35, 4, 19.3, .046), "east": Rect(10.25, 0, 8.2, 3, .046), "west": Rect(-10.25, 0, 8.2, 3, .046),
            "picnic": Rect(-16, 6, 6.5, 10, .046), "sorting": Rect(1.6, 11, 6.5, 5, .048)}
BRIDGE_1 = Rect(20.68, -.92, 12.65, 3.8)
A2_RECTS = [Rect(28.75, 0, 57.5, 6.2), Rect(28.5, 9.4, 4.2, 18.8), Rect(42.4, 18.8, 31.8, 4.2), Rect(56.3, 9.4, 4.2, 18.8), Rect(17.3, -8.8, 4.2, 17.6), Rect(23.7, -17.6, 16.8, 4.2),
            Rect(48.4, -7, 4.2, 14), Rect(53, -14, 13.4, 4.2), Rect(57.5, -3.5, 4.2, 7), Rect(59.75, -7, 4.5, 4.2)]
A2_PAD = Rect(63, -7, 12, 8, .082)
POND_A2 = Rect(42, 13.5, 15.6, 7.0)
BED_A2 = Rect(22, 12.5, 9.9, 7.2)


def on_path_1(x, z): return RING.has(x, z) or PLAZA.has(x, z) or math.hypot(x, z) < 6 or any(r.has(x, z) for r in A1_RECTS.values()) or BRIDGE_1.has(x, z)
def on_path_2(x, z): return any(r.has(x, z) for r in A2_RECTS) or A2_PAD.has(x, z)


def paths_area1(name):
    k = Kit(61); rng = random.Random(61)
    pave_band(k, RING, rng); pave_band(k, PLAZA, rng, .70, .95)
    order = ["sorting", "picnic", "south", "north", "east", "west"]
    for i, n in enumerate(order):
        r = A1_RECTS[n]; prior = [A1_RECTS[m] for m in order[:i]]
        parts = [r]
        for o in prior: parts = [q for p in parts for q in p.minus(o)]
        hide = lambda x, z: (RING.has(x, z) or PLAZA.has(x, z)) and n not in ("sorting",)
        for p in parts: pave_rect(k, p, rng, skip=hide)
    others = lambda me: (lambda x, z: (me is not RING and RING.has(x, z)) or (me is not PLAZA and math.hypot(x, z) < 6) or any(r is not me and r.has(x, z) for r in A1_RECTS.values()) or BRIDGE_1.has(x, z))
    kerb_ring(k, 14.5, rng, others(RING)); kerb_ring(k, 11.5, rng, others(RING), False); kerb_ring(k, 6.0, rng, others(PLAZA))
    joint = lambda x, z: any(r.has(x, z) for r in A1_RECTS.values())
    for r in (14.5, 11.5, 6.0): setts(k, r, rng, joint, .052)
    for r in A1_RECTS.values():
        b = others(r)
        kerb_line(k, (r.x1, r.z0), (r.x0, r.z0), rng, b); kerb_line(k, (r.x0, r.z1), (r.x1, r.z1), rng, b)
        kerb_line(k, (r.x0, r.z0), (r.x0, r.z1), rng, b); kerb_line(k, (r.x1, r.z1), (r.x1, r.z0), rng, b)
    lay_bases(k)
    return k.finish(name)


def paths_area2(name):
    k = Kit(62); rng = random.Random(62)
    done = [A2_PAD]
    pave_rect(k, A2_PAD, rng, (1.2, 1.0))
    for r in A2_RECTS:
        parts = [r]
        for o in done: parts = [q for p in parts for q in p.minus(o)]
        for p in parts: pave_rect(k, p, rng)
        done.append(r)
    for r in A2_RECTS + [A2_PAD]:
        b = lambda x, z, r=r: any(o is not r and o.has(x, z) for o in A2_RECTS + [A2_PAD]) or x < .3
        kerb_line(k, (r.x1, r.z0), (r.x0, r.z0), rng, b); kerb_line(k, (r.x0, r.z1), (r.x1, r.z1), rng, b)
        kerb_line(k, (r.x0, r.z0), (r.x0, r.z1), rng, b); kerb_line(k, (r.x1, r.z1), (r.x1, r.z0), rng, b)
    lay_bases(k)
    return k.finish(name)


def lawn_texture():
    """Tileable meadow: soft crisp-edged patches in five close greens, so the lawn looks faceted without looking busy."""
    n, cells = 1024, 90
    rng = np.random.default_rng(12)
    p = rng.random((cells, 2)); q = rng.random((16, 2))
    y, x = np.mgrid[0:n, 0:n] / n
    def nearest(pts, warp=0):
        best = np.full((n, n), 9.0); idx = np.zeros((n, n), int)
        for i, (a, b) in enumerate(pts):
            dx = np.abs(x - a); dy = np.abs(y - b); d = np.minimum(dx, 1 - dx) ** 2 + np.minimum(dy, 1 - dy) ** 2
            m = d < best; best[m] = d[m]; idx[m] = i
        return idx
    small, big = nearest(p), nearest(q)
    v = 1 + rng.choice([-.05, -.025, 0, .02, .045], cells)[small] + rng.choice([-.045, 0, .04], 16)[big]
    base = np.array([0x62, 0x8A, 0x3A]) / 255; warm = np.array([.03, .012, -.02])
    c = base * v[..., None] + warm * rng.choice([-1, 0, 0, 1], 16)[big][..., None]
    a = np.ones((n, n, 4), np.float32); a[..., :3] = np.clip(c, 0, 1)
    img = bpy.data.images.get("T_Env_Lawn") or bpy.data.images.new("T_Env_Lawn", n, n)
    img.pixels.foreach_set(a.ravel()); img.filepath_raw = os.path.join(ecokit.UNITY, "Shared", "Textures", "T_Env_Lawn.png"); img.file_format = "PNG"; img.save()
    return img


def lawn(name, x0, x1, z0, z1, drop=.26, bank=1.3, cell=5.0):
    """Flat lawn with a sloping grass bank around it. The walkable part stays exactly level."""
    nx, nz = round((x1 - x0) / cell), round((z1 - z0) / cell)
    pts, f, uv = [], [], []
    def v(x, z, h): pts.append(U(x, z, h)); uv.append((x / 11.0, z / 11.0)); return len(pts) - 1
    g = [[v(x0 + (x1 - x0) * i / nx, z0 + (z1 - z0) * j / nz, 0) for j in range(nz + 1)] for i in range(nx + 1)]
    for i in range(nx):
        for j in range(nz): f.append([g[i][j], g[i][j + 1], g[i + 1][j + 1], g[i + 1][j]])
    rng = random.Random(4)
    def skirt(line, dx, dz):
        low = [v(-pts[a].x + dx * bank * rng.uniform(.85, 1.2) + (0 if dx else 0), -pts[a].y + dz * bank * rng.uniform(.85, 1.2), -drop) for a in line]
        for a, b, c, d in zip(line, line[1:], low[1:], low): f.append([a, b, c, d])
        return low
    s = skirt([g[i][0] for i in range(nx + 1)], 0, -1); n = skirt([g[i][nz] for i in range(nx, -1, -1)], 0, 1)
    e = skirt([g[nx][j] for j in range(nz + 1)], 1, 0); w = skirt([g[0][j] for j in range(nz, -1, -1)], -1, 0)
    f += [[g[nx][0], e[0], s[-1]], [g[nx][nz], n[0], e[-1]], [g[0][nz], w[0], n[-1]], [g[0][0], s[0], w[-1]]]
    ob = raw(name, pts, f, material("M_Env_Lawn", (.27, .45, .08)), uv)
    bm = bmesh.new(); bm.from_mesh(ob.data); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if sum(q.normal.z for q in bm.faces) < 0: bmesh.ops.reverse_faces(bm, faces=bm.faces)
    bm.to_mesh(ob.data); bm.free()
    return ob


# the two raised lawns, measured from the middle of the meadow (32, 0)
LAWNS = [(-58.2, -8.3, -23.5, 26.4), (-6.2, 73.7, -29.4, 30.5)]


def meadow(name, size=620, cell=10):
    n = size // cell; pts, f, uv = [], [], []
    for i in range(n + 1):
        for j in range(n + 1):
            x, z = -size / 2 + size * i / n, -size / 2 + size * j / n
            pts.append(U(x, z, 0)); uv.append((x / 11, z / 11))
    for i in range(n):
        for j in range(n):
            a = i * (n + 1) + j; x, z = -size / 2 + size * i / n, -size / 2 + size * j / n
            if not any(x0 <= x and x + cell <= x1 and z0 <= z and z + cell <= z1 for x0, x1, z0, z1 in LAWNS): f.append([a, a + 1, a + n + 2, a + n + 1])     # nothing under the lawns
    ob = raw(name, pts, f, material("M_Env_Lawn", (.27, .45, .08)), uv)
    bm = bmesh.new(); bm.from_mesh(ob.data); bm.normal_update()
    if sum(q.normal.z for q in bm.faces) < 0: bmesh.ops.reverse_faces(bm, faces=bm.faces)
    bm.to_mesh(ob.data); bm.free()
    return ob


def scatter(name, x0, x1, z0, z1, count, blocked, seed):
    """Loose grass tufts, clover and tiny daisies on the lawn, merged into one mesh."""
    k = Kit(seed); rng = random.Random(seed); n = 0
    while n < count:
        x, z = rng.uniform(x0, x1), rng.uniform(z0, z1)
        if any(blocked(x + dx, z + dz) for dx, dz in ((0, 0), (.35, 0), (-.35, 0), (0, .35), (0, -.35))): continue
        n += 1; t = rng.random(); c = U(x, z)
        if t < .74:
            for i in range(rng.randint(4, 6)):
                a = rng.uniform(0, TAU); d = rng.uniform(0, .07); h = rng.uniform(.11, .24); o = Vector((math.cos(a), math.sin(a), 0)); s = Vector((-o.y, o.x, 0)) * rng.uniform(.012, .02)
                b = c + o * d; tip = b + o * rng.uniform(.03, .09) + Vector((0, 0, h))
                k.add([b - s, b + s, tip], [[0, 1, 2], [2, 1, 0]], rng.choice(["grass", "grass", "leaf_oak", "leaf_lime"]), 4, .8)
        elif t < .90:
            for i in range(5):
                p = c + Vector((rng.uniform(-.16, .16), rng.uniform(-.16, .16), rng.uniform(.03, .06))); a0 = rng.uniform(0, TAU)
                for j in range(3):
                    a = a0 + TAU * j / 3; o = Vector((math.cos(a), math.sin(a), 0)); s = Vector((-o.y, o.x, 0))
                    k.add([p, p + o * .035 - s * .022, p + o * .055, p + o * .035 + s * .022], [[0, 1, 2, 3]], "leaf_deep" if i % 2 else "leaf_oak", 4.2, .5)
        else:
            for i in range(3):
                p = c + Vector((rng.uniform(-.18, .18), rng.uniform(-.18, .18), rng.uniform(.07, .12)))
                k.add([p + Vector((math.cos(TAU * j / 6) * (.032), math.sin(TAU * j / 6) * .032, 0)) for j in range(6)], [[0, 1, 2, 3, 4, 5]], rng.choice(["white", "white", "yellow", "pink"]), 5, .3)
                k.add([p + Vector((math.cos(TAU * j / 4) * .012, math.sin(TAU * j / 4) * .012, .006)) for j in range(4)], [[0, 1, 2, 3]], "yellow", 4, 0)
                k.add([Vector((p.x - .004, p.y, 0)), Vector((p.x + .004, p.y, 0)), p], [[0, 1, 2], [2, 1, 0]], "leaf_oak", 3.6)
    return k.finish(name)


# ------------------------------------------------------------------ water features

def turned(k, prof, col, shade, sides=16, jitter=.25, step=None):
    """Lathe a profile of (radius, height)."""
    k.loft([[(math.cos(TAU * i / sides) * r, math.sin(TAU * i / sides) * r, z) for i in range(sides)] for r, z in prof], col, shade, jitter, (False, False))


def fountain(name):
    """Three-tier park fountain: stone basin 7.48 across, two bowls, finial at 2.9."""
    k = Kit(70); n = 24; rng = random.Random(7)
    turned(k, [(3.74, 0), (3.74, .12), (3.60, .16)], "stone_dark", 4.4, n)
    for i in range(n):                                                    # wall stones, two courses, then the rim
        for c, (z0, z1, r) in enumerate([(.16, .40, 3.58), (.40, .62, 3.55)]):
            o = .5 * c; t0, t1 = TAU * (i + o) / n, TAU * (i + 1 + o) / n; g = .004
            P = lambda t, r, z: (math.cos(t) * r, math.sin(t) * r, z)
            sh = 4 + rng.choice((-.6, 0, .5)); col = rng.choice(["stone_warm", "stone", "stone_warm"])
            q = [P(t0 + g, r, z0 + .008), P(t1 - g, r, z0 + .008), P(t1 - g, r, z1 - .008), P(t0 + g, r, z1 - .008)]
            q2 = [P(t0 + g * 2.5, r + .035, z0 + .03), P(t1 - g * 2.5, r + .035, z0 + .03), P(t1 - g * 2.5, r + .035, z1 - .03), P(t0 + g * 2.5, r + .035, z1 - .03)]
            k.add(q + q2, [[4, 5, 6, 7]] + [[a, (a + 1) % 4, 4 + (a + 1) % 4, 4 + a] for a in range(4)], col, sh, .15)
        t0, t1 = TAU * i / n + .004, TAU * (i + 1) / n - .004
        ring = lambda t: [P(t, r, z) for r, z in ((3.22, .60), (3.24, .735), (3.28, .76), (3.68, .76), (3.72, .735), (3.72, .60))]
        k.loft([ring(t0), ring(t1)], "stone", 4.7 + .5 * (i % 2), .15)
    turned(k, [(3.54, .14), (3.56, .62)], "stone_dark", 3.4, n)          # mortar behind the wall stones
    turned(k, [(3.30, .60), (3.30, .05), (.9, .05)], "teal", 3.0, n)       # basin inside
    turned(k, [(.95, .05), (.95, .34), (.82, .42), (.55, .50), (.42, .70), (.36, 1.05), (.44, 1.22), (.62, 1.30)], "stone_warm", 4.2, 12)
    turned(k, [(.60, 1.28), (1.05, 1.36), (1.40, 1.50), (1.50, 1.60), (1.50, 1.68), (1.40, 1.69), (1.34, 1.62), (.30, 1.52)], "stone", 4.6, 16)
    turned(k, [(.30, 1.50), (.26, 1.75), (.20, 1.98), (.27, 2.10)], "stone_warm", 4.4, 10)
    turned(k, [(.26, 2.08), (.56, 2.14), (.80, 2.25), (.86, 2.33), (.86, 2.39), (.78, 2.40), (.74, 2.35), (.15, 2.28)], "stone", 4.8, 14)
    turned(k, [(.16, 2.26), (.12, 2.45), (.17, 2.52), (.19, 2.60), (.12, 2.70), (.05, 2.74), (.01, 2.78)], "brass", 4.4, 10)
    for i in range(8):                                                    # carved leaves under the big bowl
        a = TAU * i / 8 + TAU / 16; o = Vector((math.cos(a), math.sin(a), 0)); s = Vector((-o.y, o.x, 0))
        k.add([o * .66 + Vector((0, 0, 1.24)), o * 1.02 + s * .15 + Vector((0, 0, 1.31)), o * 1.42 + Vector((0, 0, 1.55)), o * 1.02 - s * .15 + Vector((0, 0, 1.31))], [[0, 3, 2, 1]], "stone_warm", 5, .2)
    return k.finish(name, fix_normals=False)


def pool(pts, faces, uvs, cols, c, r, h, rings=8, sides=40, foam_at=(), rim=.25, depth=1.0):
    """Round water surface with foam written into the vertex colours."""
    b = len(pts)
    pts.append((c[0], c[1], h)); uvs.append((c[0], c[1])); cols.append((0, depth, 0))
    for i in range(1, rings + 1):
        rr = r * i / rings
        for j in range(sides):
            a = TAU * j / sides; foam = max([0] + [max(0, 1 - abs(rr - f) / w) for f, w in foam_at] + [max(0, 1 - (r - rr) / rim) * .75])
            pts.append((c[0] + math.cos(a) * rr, c[1] + math.sin(a) * rr, h)); uvs.append((c[0] + math.cos(a) * rr, c[1] + math.sin(a) * rr)); cols.append((foam, depth * (1 - (rr / r) ** 3 * .7), 0))
    for j in range(sides): faces.append([b, b + 1 + j, b + 1 + (j + 1) % sides])
    for i in range(rings - 1):
        for j in range(sides): q = b + 1 + i * sides; faces.append([q + j, q + sides + j, q + sides + (j + 1) % sides, q + (j + 1) % sides])


def falls(r0, z0, z1, throw, count, width, seed, segs=7):
    """Curved sheets of falling water. uv.y runs down the flow, colour b offsets each sheet, r is foam at the foot."""
    rng = random.Random(seed); pts, f, uv, col = [], [], [], []
    for i in range(count):
        a = TAU * i / count; ph = rng.random(); w = width * rng.uniform(.8, 1.15)
        b = len(pts)
        for s in range(segs + 1):
            t = s / segs; r = r0 + throw * t; z = z0 - (z0 - z1) * t * t + .03 * math.sin(math.pi * min(1, t * 2.2)) * (t < .45)
            for e in (-1, 0, 1):
                hw = w * (1 - .22 * t) * .5
                o = Vector((math.cos(a), math.sin(a), 0)); q = Vector((-o.y, o.x, 0))
                p = o * (r + (.035 if e == 0 else 0)) + q * hw * e; pts.append((p.x, p.y, z)); uv.append(((e + 1) / 2, t * (z0 - z1 + throw))); col.append((max(0, t - .7) / .3, abs(e), ph))
        for s in range(segs):
            for e in (0, 1): q = b + s * 3 + e; f.append([q, q + 1, q + 4, q + 3])
    return pts, f, uv, col


def fountain_water(name):
    pts, f, uv, col = [], [], [], []
    pool(pts, f, uv, col, (0, 0), 3.26, .52, 11, 48, ((2.12, .34), (.95, .16)), .22)
    pool(pts, f, uv, col, (0, 0), 1.37, 1.645, 5, 24, ((1.10, .22),), .12, .5)
    pool(pts, f, uv, col, (0, 0), .77, 2.375, 3, 18, ((.16, .20),), .10, .35)
    a = raw(name, pts, f, material("M_Env_Water", (.12, .5, .75)), uv, col)
    P, F, UV, C = [], [], [], []
    for args in ((1.46, 1.70, .53, .66, 14, .50, 1), (.83, 2.41, 1.66, .28, 9, .40, 2), (.02, 2.95, 2.39, .16, 7, .10, 3)):
        p, q, u, c = falls(*args); b = len(P); P += p; UV += u; C += c; F += [[i + b for i in x] for x in q]
    b = raw(name + "_Falls", P, F, material("M_Env_WaterFall", (.8, .95, 1)), UV, C)
    return a, b


def pond(name):
    """Formal pond for Area 2 on the old outline: stone coping, planted corners and a low bowl fountain. Centre on the ground."""
    k = Kit(72); rng = random.Random(9)
    W, D = 15.2, 6.4
    def stone(x, z, w, d, h, sh):
        c, e = .05, .03
        lo = [(x - w / 2 + e * rng.random(), z - d / 2 + e * rng.random()), (x + w / 2 - e * rng.random(), z - d / 2 + e * rng.random()), (x + w / 2 - e * rng.random(), z + d / 2 - e * rng.random()), (x - w / 2 + e * rng.random(), z + d / 2 - e * rng.random())]
        cx, cz = x, z; hi = [(a + (cx - a) / max(w, .01) * c * 2, b + (cz - b) / max(d, .01) * c * 2) for a, b in lo]
        p = [U(a, b, -.04) for a, b in lo] + [U(a, b, h - .05) for a, b in lo] + [U(a, b, h) for a, b in hi]
        fc = [[8, 9, 10, 11]]
        for i in range(4): j = (i + 1) % 4; fc += [[i, j, 4 + j, 4 + i], [4 + i, 4 + j, 8 + j, 8 + i]]
        k.add(p, fc, rng.choice(["stone", "stone_warm", "stone"]), sh, .2)
    for s in (-1, 1):
        n = 17
        for i in range(n): stone(-W / 2 + W * (i + .5) / n, s * 3.2, W / n - .02, .60 + rng.uniform(-.05, .06), .36 + rng.uniform(-.02, .02), 4 + rng.choice((-.6, 0, .5)))
        n = 6
        for i in range(n): stone(s * 7.5, -2.9 + 5.8 * (i + .5) / n, .60 + rng.uniform(-.05, .06), 5.8 / n - .02, .36 + rng.uniform(-.02, .02), 4 + rng.choice((-.6, 0, .5)))
    flat(k, [U(-7.3, -3, .0), U(7.3, -3, .0), U(7.3, 3, .0), U(-7.3, 3, .0)], "teal", 2.4)
    turned(k, [(1.0, 0), (.95, .16), (.62, .26), (.34, .42), (.28, .70), (.36, .84)], "stone_warm", 4.2, 12)
    turned(k, [(.34, .82), (.72, .88), (1.04, 1.0), (1.12, 1.08), (1.12, 1.15), (1.02, 1.16), (.98, 1.10), (.12, 1.02)], "stone", 4.6, 14)
    turned(k, [(.14, 1.0), (.10, 1.16), (.16, 1.24), (.12, 1.34), (.03, 1.40)], "brass", 4.4, 10)
    return k.finish(name, fix_normals=False)


def pond_water(name):
    pts, f, uv, col = [], [], [], []
    W, D, nx, nz = 14.6, 5.9, 44, 18
    for i in range(nx + 1):
        for j in range(nz + 1):
            x, z = -W / 2 + W * i / nx, -D / 2 + D * j / nz
            e = min(W / 2 - abs(x), D / 2 - abs(z)); r = math.hypot(x, z)
            foam = max(max(0, 1 - e / .30) * .7, max(0, 1 - abs(r - 1.55) / .32), max(0, 1 - abs(r - 1.0) / .16) * .6)
            pts.append(U(x, z, .205)); uv.append((x, z)); col.append((foam, min(1, e / 2.2), 0))
    for i in range(nx):
        for j in range(nz): a = i * (nz + 1) + j; f.append([a, a + 1, a + nz + 2, a + nz + 1])
    a = raw(name, pts, f, material("M_Env_Water", (.12, .5, .75)), uv, col)
    bm = bmesh.new(); bm.from_mesh(a.data); bm.normal_update()
    if sum(q.normal.z for q in bm.faces) < 0: bmesh.ops.reverse_faces(bm, faces=bm.faces)
    bm.to_mesh(a.data); bm.free()
    p2, f2, u2, c2 = [], [], [], []
    pool(p2, f2, u2, c2, (0, 0), 1.0, 1.125, 4, 20, ((.20, .2),), .10, .4)
    top = raw(name + "_Bowl", p2, f2, material("M_Env_Water", (.12, .5, .75)), u2, c2)
    P, F, UV, C = [], [], [], []
    for args in ((1.09, 1.17, .21, .46, 11, .42, 5), (.02, 1.75, 1.14, .20, 8, .10, 6)):
        p, q, u, c = falls(*args); b = len(P); P += p; UV += u; C += c; F += [[i + b for i in x] for x in q]
    fl = raw(name + "_Falls", P, F, material("M_Env_WaterFall", (.8, .95, 1)), UV, C)
    return a, top, fl


REL = r"Level1_Park\Models"


def run():
    ecokit.new_file("L1_Ground.blend"); ecokit.write_palette(); lawn_texture(); out = {}
    def put(name, *obs):
        ecokit.export(list(obs), REL + "\\" + name + ".fbx"); out[name] = sum(ecokit.stats(o)["tris"] for o in obs)
    put("L1_Paths_Area1", paths_area1("L1_Paths_Area1")); put("L1_Paths_Area2", paths_area2("L1_Paths_Area2"))
    put("L1_Lawn_Area1", lawn("L1_Lawn_Area1", -25, 25, -25, 25)); put("L1_Lawn_Area2", lawn("L1_Lawn_Area2", 0, 80, -30, 30, .17)); put("L1_Meadow", meadow("L1_Meadow"))
    b1 = lambda x, z: on_path_1(x, z)
    b2 = lambda x, z: on_path_2(x, z) or POND_A2.has(x, z) or BED_A2.has(x, z)
    for i, (x0, x1, z0, z1) in enumerate([(-24, 0, -24, 0), (0, 24, -24, 0), (-24, 0, 0, 24), (0, 24, 0, 24)]): put("L1_LawnDetail_1%s" % "ABCD"[i], scatter("L1_LawnDetail_1%s" % "ABCD"[i], x0, x1, z0, z1, 75, b1, 80 + i))
    n = 0
    for i in range(3):
        for j in range(2): put("L1_LawnDetail_2%s" % "ABCDEF"[n], scatter("L1_LawnDetail_2%s" % "ABCDEF"[n], 1.5 + 25.8 * i, 1.5 + 25.8 * (i + 1), -28 + 28.4 * j, .4 + 28.4 * j, 95, b2, 90 + n)); n += 1
    put("L1_Fountain", fountain("L1_Fountain")); put("L1_Fountain_Water", *fountain_water("L1_Fountain_Water"))
    put("L1_Pond", pond("L1_Pond")); put("L1_Pond_Water", *pond_water("L1_Pond_Water"))
    ecokit.save()
    return out
