"""Park, beach and city people, all the same type of human as the player.

The player's model is only read. It is taken apart by UV island (cap, hair, head, jacket, shirt, shorts, boots, hands),
then rebuilt with other hair, clothes, ages and builds. Bones keep the player's names, so every player animation fits.
"""
import bpy, bmesh, os, math, random, io, contextlib
import numpy as np
from mathutils import Vector, Matrix
import ecokit
from sdf import Clay

SRC = os.path.join(ecokit.ROOT, "Assets", "Models", "Characters", "Player")
N = 1024                                           # texture size
# UV islands of the player mesh
EYES, SHORTS_BACK, SHORTS, LEGS, BOOTS = (0, 1, 2, 3), 4, 5, (6, 7), (8, 9, 10, 11, 12, 13, 23, 24)
JACKET, SLEEVES, HEAD, EARS, NECK, CAP, BRIM, HANDS = 14, (15, 16), 17, (18, 22), 19, 20, 21, (25, 26)
ZONE_HEAD = (.008, .135, .380, .445)               # atlas space the cap used: hair, glasses, beard
ZONE_LEGS = (.108, .800, .235, .975)               # atlas space the shorts used: trousers, skirt
SKIN_REF = np.array([1.0, .710, .680])
_cache = {}
UV_NAME = ["UVMap"]
COUNTS = {}


def hexrgb(h):
    return np.array([int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)])


# ------------------------------------------------------------------ source

def load_source():
    """Import the player once, in metres, facing -Y, and mark every face with its island."""
    if "src" in bpy.data.objects:
        UV_NAME[0] = bpy.data.objects["src"].data.uv_layers.active.name
        return bpy.data.objects["src"], bpy.data.objects["src_rig"]
    before = set(bpy.data.objects)
    with contextlib.redirect_stdout(io.StringIO()):
        bpy.ops.import_scene.fbx(filepath=os.path.join(SRC, "Ch09_nonPBR.fbx"), use_anim=False)
    new = [o for o in bpy.data.objects if o not in before]
    arm = next(o for o in new if o.type == "ARMATURE"); ob = next(o for o in new if o.type == "MESH")
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True); ob.select_set(True); bpy.context.view_layer.objects.active = arm
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    ob.name, arm.name = "src", "src_rig"
    for i in list(bpy.data.images):                  # embedded copies of the player textures; the originals are read from the project
        if i.packed_file: bpy.data.images.remove(i)
    me = ob.data
    UV_NAME[0] = me.uv_layers.active.name
    bm = bmesh.new(); bm.from_mesh(me)
    lay = bm.faces.layers.int.new("island"); uvl = bm.loops.layers.uv.active
    for f in bm.faces: f[lay] = -1
    n = 0
    for f in bm.faces:
        if f[lay] >= 0: continue
        st = [f]; f[lay] = n
        while st:
            for l in st.pop().loops:
                o = l.link_loop_radial_next
                if o is l or o.face[lay] >= 0: continue
                if (l[uvl].uv - o.link_loop_next[uvl].uv).length < 1e-5 and (l.link_loop_next[uvl].uv - o[uvl].uv).length < 1e-5:
                    o.face[lay] = n; st.append(o.face)
        n += 1
    assert n == 27, "player mesh changed: %d islands" % n
    bm.to_mesh(me); bm.free()
    for o in (ob, arm):
        o.hide_render = True; o.hide_viewport = False
    return ob, arm


def raster(tris_uv, attrs, size, out, tag, tagval):
    """Fill triangles: out[y, x] = interpolated attrs, tag[y, x] = tagval."""
    for uv, at, tv in zip(tris_uv, attrs, tagval):
        p = uv * size - .5
        x0, y0 = np.floor(p.min(0)).astype(int); x1, y1 = np.ceil(p.max(0)).astype(int)
        x0, y0, x1, y1 = max(x0, 0), max(y0, 0), min(x1, size - 1), min(y1, size - 1)
        if x1 < x0 or y1 < y0: continue
        X, Y = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1))
        a, b, c = p
        den = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
        if abs(den) < 1e-12: continue
        w0 = ((b[1] - c[1]) * (X - c[0]) + (c[0] - b[0]) * (Y - c[1])) / den
        w1 = ((c[1] - a[1]) * (X - c[0]) + (a[0] - c[0]) * (Y - c[1])) / den
        w2 = 1 - w0 - w1
        m = (w0 > -.02) & (w1 > -.02) & (w2 > -.02)
        if not m.any(): continue
        W = np.stack([w0[m], w1[m], w2[m]], -1)
        out[Y[m], X[m]] = W @ at
        tag[Y[m], X[m]] = tv


def dilate(img, tag, steps=8):
    """Grow painted pixels outwards so texture filtering never picks up the background."""
    for _ in range(steps):
        empty = tag < 0
        if not empty.any(): break
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            t2, i2 = np.roll(tag, (dy, dx), (0, 1)), np.roll(img, (dy, dx), (0, 1))
            m = empty & (t2 >= 0) & (tag < 0)
            img[m] = i2[m]; tag[m] = t2[m]
    return img, tag


def tri_data(me, attr):
    """Triangle UVs, corner positions and a per-face integer attribute."""
    me.calc_loop_triangles()
    L = np.array([t.loops[:] for t in me.loop_triangles]); V = np.array([t.vertices[:] for t in me.loop_triangles]); P = np.array([t.polygon_index for t in me.loop_triangles])
    uv = np.empty(len(me.loops) * 2); me.uv_layers.active.data.foreach_get("uv", uv); uv = uv.reshape(-1, 2)
    co = np.empty(len(me.vertices) * 3); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
    at = np.empty(len(me.polygons), int); me.attributes[attr].data.foreach_get("value", at)
    return uv[L], co[V], at[P]


def load_png(name):
    img = bpy.data.images.load(os.path.join(SRC, "Textures", name), check_existing=True)
    w, h = img.size
    a = np.empty(w * h * 4, np.float32); img.pixels.foreach_get(a)
    f = w // N
    return a.reshape(h, w, 4)[..., :3].reshape(N, f, N, f, 3).mean((1, 3))


def source_maps():
    if not _cache:
        ob, _ = load_source()
        uv, co, isl = tri_data(ob.data, "island")
        pos, tag = np.zeros((N, N, 3)), np.full((N, N), -1)
        raster(uv, co, N, pos, tag, isl)
        dilate(pos, tag, 6)
        _cache.update(pos=pos, isl=tag, diff=load_png("Ch09_1001_Diffuse.png"), norm=load_png("Ch09_1001_Normal.png"))
    return _cache


# ------------------------------------------------------------------ painting

def fbm(p, f):
    """Cheap smooth noise from a few sines."""
    x, y, z = p[..., 0] * f, p[..., 1] * f, p[..., 2] * f
    return (np.sin(x * 1.7 + 1.3 * np.sin(y * 1.1 + z)) + np.sin(y * 2.3 + 1.7 * np.sin(z * .9 + x)) + np.sin(z * 1.9 + 1.1 * np.sin(x * 1.3 + y))) / 3


def paint_body(look):
    """Recolour the player's texture by garment while keeping its painted folds and shading."""
    s = source_maps()
    d, isl, pos = s["diff"], s["isl"], s["pos"]
    lum = d @ np.array([.3, .59, .11])
    out = np.zeros((N, N, 3))
    z = pos[..., 2]
    sat = d.max(-1) - d.min(-1)
    def tint(mask, colour, ref, lo=.35, hi=1.45, gain=1.0):
        k = np.clip((lum / ref) ** gain, lo, hi)[..., None]
        out[mask] = (colour * k)[mask] if colour.ndim == 1 else (colour * k)[mask]
    skin = np.isin(isl, (HEAD, NECK) + EARS + HANDS + LEGS)
    ratio = d / SKIN_REF
    # the cap's painted shadow on the forehead: keep a hint of it under hair, none on a bald head
    lift = np.clip((z - 1.27) / .06, 0, 1) * (isl == HEAD) * ~((lum < .30) & (z < 1.36) & (np.abs(pos[..., 0]) < .15)) * (1.0 if look.get("style") == "balding" else .55 if not look.get("cap") else 0)
    ratio = ratio * (1 - lift[..., None]) + lift[..., None]
    body = np.clip(hexrgb(look["skin"]) * ratio, 0, 1)
    out[skin] = body[skin]
    hair = (isl == HEAD) & (d[..., 0] > d[..., 1] * 2.2) & (d[..., 0] < .62) & (d[..., 1] < .22)
    if look.get("style") == "balding": hair &= z < 1.28
    tint(hair, hexrgb(look["hair"]), .19)
    # brows take the hair colour, a little darker
    brow = (isl == HEAD) & (lum < .30) & (z > 1.24) & (z < (1.305 if look.get("style") == "balding" else 1.36)) & (np.abs(pos[..., 0]) < .15) & ~hair
    out[brow] = hexrgb(look["hair"]) * .55
    eyes = np.isin(isl, EYES); out[eyes] = d[eyes]
    top = np.isin(isl, (JACKET,) + SLEEVES)
    c = np.broadcast_to(hexrgb(look["jacket"]), d.shape).copy()
    if look.get("sleeves"): c[np.isin(isl, SLEEVES)] = hexrgb(look["sleeves"])
    if look.get("jacket_paint"): c = look["jacket_paint"](c, pos, isl)
    tint(top, c, .36, .16, 1.35)
    lower = np.isin(isl, (SHORTS, SHORTS_BACK))
    shirt = (isl == SHORTS) & (sat < .10) & (z > .585) & (lum > .35)
    metal = lower & (d[..., 0] > d[..., 2] * 1.6) & (lum > .3)
    tint(lower, hexrgb(look["trousers"]), .40, .22, 1.7)
    out[metal] = d[metal]
    sc = np.broadcast_to(hexrgb(look["shirt"]), d.shape).copy()
    if look.get("shirt_stripe"):
        m = (np.floor(z / .032) % 2) == 0
        sc[m] = hexrgb(look["shirt_stripe"])
    tint(shirt, sc, .93, .55, 1.05)
    boots = np.isin(isl, BOOTS); tint(boots, hexrgb(look["boots"]), .125, .30, 2.4, .8)
    cap = np.isin(isl, (CAP, BRIM))
    panel = (isl == CAP) & (lum > .42) & (d[..., 1] > .35)
    tint(cap, hexrgb(look.get("cap") or "888888"), .26, .4, 1.5)
    out[panel] = hexrgb(look.get("cap_panel", "F1EEE2")) * np.clip(lum / .95, .7, 1)[panel][..., None]
    return np.clip(out, 0, 1), isl >= 0


# ------------------------------------------------------------------ extra parts

class Extras:
    """New soft-shaded parts. Each has a paint function and its bone weights."""

    def __init__(self):
        self.obs = []

    def add(self, name, verts, faces, paint, weight, zone=ZONE_HEAD, ratio=None, smooth=True):
        me = bpy.data.meshes.new(name); me.from_pydata([tuple(map(float, v)) for v in verts], [], [list(map(int, f)) for f in faces])
        ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
        if ratio:
            m = ob.modifiers.new("d", "DECIMATE"); m.ratio = ratio
            apply_mods(ob)
        bm = bmesh.new(); bm.from_mesh(ob.data); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bmesh.ops.triangulate(bm, faces=bm.faces); bm.to_mesh(ob.data); bm.free()
        for p in ob.data.polygons: p.use_smooth = smooth
        groups = {}
        for v in ob.data.vertices:
            w = weight(v.co) if callable(weight) else {weight: 1.0}
            for g, x in w.items():
                if x > .001:
                    if g not in groups: groups[g] = ob.vertex_groups.new(name=g)
                    groups[g].add([v.index], x, "REPLACE")
        self.obs.append((ob, paint, zone))
        return ob

    def clay(self, name, clay, paint, ratio=.3, **kw):
        v, f = clay.mesh()
        return self.add(name, v, f, paint, kw.pop("weight", HEADB), ratio=ratio, **kw)

    def tube(self, name, path, radii, paint, weight=None, sides=8, closed=False, **kw):
        k = ecokit.Kit(1)
        if closed:
            path = path + path[:1]; radii = radii + radii[:1]
        k.tube(path, radii, "white", sides=sides, caps=(not closed, not closed))
        k.bm.verts.index_update()
        v = [w.co[:] for w in k.bm.verts]; f = [[q.index for q in g.verts] for g in k.bm.faces]; k.bm.free()
        return self.add(name, v, f, paint, weight or HEADB, **kw)


P = "mixamorig6:"
HEADB = P + "Head"


def apply_mods(ob):
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
    old = ob.data; ob.modifiers.clear(); ob.data = me
    bpy.data.meshes.remove(old)


# head landmarks, in metres: eyes at (+-.087, -.285, 1.222), nose tip y -.36 z 1.17, chin z 1.035, ears x .21 z 1.15
SKULL_C, SKULL_R = np.array([0, -.052, 1.335]), np.array([.262, .247, .262])


def on_skull(az, el, out=0.0):
    """Point on the skull. az 0 = front, positive = character's left. el 0 = ear height, 90 = crown."""
    a, e = math.radians(az), math.radians(el)
    d = np.array([math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e)])
    return SKULL_C + d * (SKULL_R + out)


def comb(az0, el0, az1, el1, outs=(0, .012, .010), n=6):
    """Path along the skull from one direction to another; outs = height above the skull at start, middle and end."""
    def d(az, el):
        a, e = math.radians(az), math.radians(el)
        return np.array([math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e)])
    p, q = d(az0, el0), d(az1, el1)
    w = math.acos(max(-1, min(1, float(p @ q)))) + 1e-6
    pts = []
    for i in range(n):
        t = i / (n - 1)
        v = (math.sin((1 - t) * w) * p + math.sin(t * w) * q) / math.sin(w)
        o = outs[0] + (outs[1] - outs[0]) * t * 2 if t < .5 else outs[1] + (outs[2] - outs[1]) * (t * 2 - 1)
        pts.append(SKULL_C + v * (SKULL_R + o))
    return pts


def taper(r0, r1, r2, n=6):
    return [r0 + (r1 - r0) * t * 2 if t < .5 else r1 + (r2 - r1) * (t * 2 - 1) for t in [i / (n - 1) for i in range(n)]]


def hair_paint(colour, seed=0):
    c = hexrgb(colour)
    def f(pos, nrm):
        q = pos - SKULL_C
        az = np.arctan2(q[..., 0], -q[..., 1]); el = q[..., 2]
        strand = np.sin(az * 34 + 5 * np.sin(el * 14 + seed)) * .5 + np.sin(az * 61 + seed + 7 * el) * .5
        shine = np.exp(-((nrm[..., 2] - .55) / .16) ** 2) * .20
        k = .86 + .07 * strand + shine + .16 * np.clip(el / .26, -1, 1)
        return np.clip(c * np.clip(k, .5, 1.5)[..., None], 0, 1)
    return f


def flat_paint(colour, amount=.05, freq=30):
    c = hexrgb(colour)
    return lambda pos, nrm: np.clip(c * (1 + amount * fbm(pos, freq) + .10 * (nrm[..., 2] - .2))[..., None], 0, 1)


def scalp(front=22, side=.105, back=1.16, grow=.0):
    """Hair volume over the skull with the face cut out. front = hairline height in degrees, side = how far back
    the face opening reaches, back = height of the hair at the nape."""
    c = Clay((-.40, -.42, .80), (.40, .42, 1.86))
    c.add(c.ellipsoid(SKULL_C, SKULL_R + grow), .001)
    c.add(c.ellipsoid((0, .03, 1.25), (.232 + grow, .152 + grow, .20)), .03)                 # back of the head
    top = on_skull(0, front)[2]
    c.cut(c.ellipsoid((0, -.42, top - .27), (.262, .42 - side, .27)), .015)                   # face opening
    c.cut(c.p[..., 2] - back, .012)                             # trim at the nape
    return c


def style_short(c, seed=0):
    """Short side-parted hair with a swept fringe."""
    for a0, e0, a1, e1, w in [(34, 50, -20, 25, .042), (30, 58, -46, 20, .042), (36, 44, 14, 24, .036), (24, 66, -70, 14, .042), (38, 40, 58, 14, .032), (60, 60, 92, 10, .038), (10, 78, -100, 14, .042)]:
        c.add(c.lock(comb(a0, e0, a1, e1, (-.016, .004, -.012)), taper(.024, w, .008)), .007)
    for a in (-150, -120, 120, 150, 180):
        c.add(c.lock(comb(a * .9, 72, a, -4, (-.012, -.008, -.018)), taper(.030, .042, .016)), .008)
    for s in (-1, 1):
        c.add(c.lock([on_skull(s * 78, 16, -.010), on_skull(s * 76, -10, -.016), on_skull(s * 74, -30, -.026)], [.032, .026, .010]), .012)
    c.add(c.lock([on_skull(150, 70, -.015), on_skull(170, 80, .016), on_skull(80, 84, .034)], [.034, .024, .005]), .010)


def style_long(c, seed=0):
    """Shoulder-length hair with a centre parting and soft side strands."""
    for s in (-1, 1):
        for a1, e1, w in [(26, 24, .046), (48, 17, .050), (70, 8, .052)]:
            c.add(c.lock(comb(s * 3, 62, s * a1, e1, (-.014, .018, .004)), taper(.026, w, .016)), .008)
        for a, y, x, z1, r in [(82, -.055, .236, 1.000, .040), (108, .035, .226, .955, .050), (138, .108, .158, .925, .055)]:
            c.add(c.lock([on_skull(s * a, 30, .0), on_skull(s * a, 8, .008), (s * (x + .016), y, 1.15), (s * x, y + .012, 1.06), (s * (x - .035), y - .012, z1)], [.040, .056, r, r, .012]), .010)
    c.add(c.lock([on_skull(180, 40, .0), on_skull(180, 10, .006), (0, .170, 1.12), (0, .155, 1.02), (0, .118, .925)], [.05, .070, .062, .058, .014]), .010)


def pulled_back(c, az=178, el=50):
    """Strands combed from the hairline to one point at the back."""
    for a, e in [(-148, -8), (-118, -6), (-94, 0), (-70, 10), (-46, 18), (-23, 23), (0, 24), (23, 23), (46, 18), (70, 10), (94, 0), (118, -6), (148, -8), (180, -8)]:
        c.add(c.lock(comb(a, e, az, el, (-.018, .006, .004)), taper(.024, .042, .026)), .006)


def style_bun(c, seed=0):
    """Hair pulled back into a high bun."""
    pulled_back(c, 178, 62)
    b = np.array([0, .115, 1.640])
    c.add(c.ellipsoid(b, (.094, .088, .082)), .010)
    for i in range(4):
        a = i * 1.57
        c.add(c.lock([b + np.array([math.cos(a + t) * .078 * math.cos(h), math.sin(a + t) * .074 * math.cos(h), math.sin(h) * .070]) for t, h in ((0, -.7), (.6, -.1), (1.2, .5), (1.8, 1.1))], [.020, .032, .030, .012]), .004)
    for s in (-1, 1):
        c.add(c.lock([on_skull(s * 70, 14, -.004), on_skull(s * 72, -10, -.010), on_skull(s * 67, -32, -.018)], [.020, .016, .006]), .008)


def style_curly(c, seed=3):
    """Round cloud of curls."""
    rng = random.Random(seed)
    for i in range(86):
        z = 1 - 1.30 * (i + .5) / 86
        el = math.degrees(math.asin(z)); az = (i * 137.5 + 180) % 360 - 180
        if abs(az) < 66 and el < 27 - max(0, abs(az) - 40) * .5: continue
        r = rng.uniform(.044, .058)
        c.add(c.ellipsoid(on_skull(az, el, .010 + rng.uniform(0, .018)), (r, r, r)), .007)


def style_ponytail(c, seed=0):
    pulled_back(c, 180, 36)
    c.add(c.lock([(0, .195, 1.510), (0, .270, 1.500), (.01, .322, 1.38), (.0, .305, 1.22), (-.015, .262, 1.10)], [.036, .058, .066, .050, .008]), .008)
    c.add(c.lock([(.02, .230, 1.520), (.040, .300, 1.46), (.050, .332, 1.31), (.03, .300, 1.16)], [.022, .038, .036, .006]), .004)
    c.add(c.lock([(-.02, .230, 1.520), (-.045, .295, 1.45), (-.050, .325, 1.29), (-.035, .285, 1.14)], [.022, .036, .034, .006]), .004)


def style_balding(c, seed=0):
    """Older man: bare crown, hair around the sides and back."""
    c.cut(c.ellipsoid((0, -.13, 1.60), (.262, .300, .215)), .012)
    c.cut(c.ellipsoid((0, -.33, 1.44), (.262, .235, .22)), .012)
    for s in (-1, 1):
        for a, e in [(82, 4), (104, 8), (128, 9), (152, 8), (174, 6)]:
            c.add(c.lock([on_skull(s * a, e, -.012), on_skull(s * (a + 5), e - 14, .004), on_skull(s * (a + 9), e - 32, -.014)], [.026, .038, .012]), .008)


STYLES = dict(short=(style_short, dict(front=27, back=1.12, grow=-.010)), long=(style_long, dict(front=30, back=1.08)), bun=(style_bun, dict(front=27, back=1.13, grow=-.006)),
              curly=(style_curly, dict(front=30, back=1.15, grow=-.008)), ponytail=(style_ponytail, dict(front=27, back=1.12, grow=-.006)), balding=(style_balding, dict(front=30, back=1.13, grow=-.008)))


def add_hair(x, look):
    fn, kw = STYLES[look["style"]]
    c = scalp(**kw)
    fn(c)
    x.clay("hair", c, hair_paint(look["hair"]), ratio=look.get("hair_ratio", .085))
    if look["style"] == "ponytail":
        x.tube("band", [(.050 * math.cos(a), .232 + .006 * math.sin(a), 1.508 + .050 * math.sin(a)) for a in [i * math.pi / 5 for i in range(10)]], [.013] * 10, flat_paint(look.get("accent", "E0A52E")), sides=5, closed=True)


def add_crown(x, ob, look):
    """Bare crown for the balding style: a dome that grows out of the open edge of the forehead."""
    bm = bmesh.new(); bm.from_mesh(ob.data); L = bm.faces.layers.int["island"]
    rim = [e for e in bm.edges if e.is_boundary and e.link_faces[0][L] == HEAD and min(v.co.z for v in e.verts) > 1.18]
    nxt = {}
    for e in rim:
        for a, b in (e.verts, reversed(e.verts)): nxt.setdefault(a.index, []).append(b.index)
    co = {v.index: v.co.copy() for v in bm.verts}
    start = min(nxt, key=lambda i: co[i].y); loop, prev, cur = [start], None, nxt[start][0]
    while cur != start and len(loop) < 4000:
        loop.append(cur)
        cand = [i for i in nxt[cur] if i != loop[-2]]
        if not cand: break
        cur = cand[0]
    bm.free()
    ring = [co[i] for i in loop]; n = len(ring); steps = 9; top = Vector((0, -.045, 1.585))
    v = []
    for k in range(steps):
        t = k / steps * math.pi / 2
        for p in ring:
            v.append((top.x + (p.x - top.x) * math.cos(t), top.y + (p.y - top.y) * math.cos(t), p.z + (top.z - p.z) * math.sin(t)))
    v.append(top[:])
    f = [[a * n + i, a * n + (i + 1) % n, (a + 1) * n + (i + 1) % n, (a + 1) * n + i] for a in range(steps - 1) for i in range(n)]
    f += [[(steps - 1) * n + i, (steps - 1) * n + (i + 1) % n, steps * n] for i in range(n)]
    skin = hexrgb(look["skin"])
    x.add("crown", v, f, lambda p, nr: np.clip(np.broadcast_to(skin, p.shape) * (1 + .03 * nr[..., 2:3]), 0, 1), HEADB)


def add_beard(x, look):
    c = Clay((-.32, -.46, .93), (.32, .06, 1.24))
    for s in (-1, 1):
        c.add(c.lock([(s * .212, -.075, 1.205), (s * .218, -.120, 1.13), (s * .168, -.215, 1.070), (s * .07, -.275, 1.045), (0, -.285, 1.040)], [.010, .024, .034, .040, .042]), .02)
        c.add(c.lock([(s * .010, -.352, 1.128), (s * .060, -.348, 1.122), (s * .118, -.312, 1.110)], [.020, .024, .009]), .008)
    c.add(c.lock([(-.05, -.280, 1.045), (0, -.292, 1.008), (.05, -.280, 1.045)], [.032, .030, .032]), .02)
    x.clay("beard", c, hair_paint(look["hair"], 2), ratio=.11)


def add_moustache(x, look):
    c = Clay((-.18, -.44, 1.04), (.18, -.24, 1.20))
    for s in (-1, 1):
        c.add(c.lock([(s * .008, -.350, 1.130), (s * .050, -.354, 1.128), (s * .100, -.330, 1.106), (s * .130, -.305, 1.112)], [.022, .028, .020, .007]), .010)
    x.clay("moustache", c, hair_paint(look["hair"], 1), ratio=.25)


def add_glasses(x, colour="2B3238"):
    p = flat_paint(colour, 0)
    for s in (-1, 1):
        ring = []
        for i in range(14):
            a = 2 * math.pi * i / 14
            ring.append((s * (.090 + math.cos(a) * .052), -.322 + (.014 * (1 + s * 0) * abs(math.cos(a)) if math.cos(a) > 0 else 0) + .0, 1.222 + math.sin(a) * .054))
        x.tube("lens%d" % s, ring, [.0065] * 14, p, sides=5, closed=True)
        x.tube("arm%d" % s, [(s * .142, -.306, 1.232), (s * .205, -.225, 1.226), (s * .234, -.060, 1.196)], [.0055, .0055, .005], p, sides=5)
    x.tube("bridge", [(-.040, -.324, 1.232), (0, -.336, 1.240), (.040, -.324, 1.232)], [.0055, .0055, .0055], p, sides=5)


def add_beanie(x, colour, trim):
    c = Clay((-.36, -.40, 1.28), (.36, .32, 1.86))
    c.add(c.ellipsoid(SKULL_C + np.array([0, .004, .012]), SKULL_R + np.array([.008, .010, .020])), .001)
    c.cut(c.p[..., 2] - 1.400 + .10 * (c.p[..., 1] + .05), .01)
    x.clay("beanie", c, lambda p, n: np.clip(hexrgb(colour) * (1 + .09 * np.sin(np.arctan2(p[..., 0], p[..., 1] + .05) * 40))[..., None], 0, 1), ratio=.14)
    path = []
    for i in range(20):
        a = 2 * math.pi * i / 20
        path.append((math.sin(a) * .262, -.050 - math.cos(a) * .252, 1.418 + .022 * math.cos(a)))
    x.tube("fold", path, [(.030, .046)] * 20, lambda p, n: np.clip(hexrgb(trim) * (1 + .10 * np.sin(np.arctan2(p[..., 0], p[..., 1] + .05) * 40))[..., None], 0, 1), sides=8, closed=True)
    c = Clay((-.10, -.14, 1.54), (.10, .06, 1.78))
    rng = random.Random(1)
    c.add(c.ellipsoid((0, -.045, 1.655), (.056, .056, .054)), .001)
    for i in range(26):
        z = 1 - 2 * (i + .5) / 26; r = math.sqrt(1 - z * z); a = i * 2.4
        c.add(c.ellipsoid((math.cos(a) * r * .052, -.045 + math.sin(a) * r * .052, 1.655 + z * .050), (.016,) * 3), .006)
    x.clay("pompom", c, flat_paint(trim), ratio=.35)


def leg_weights(co):
    """Trousers and skirts: hips at the waist, then thigh, then shin."""
    side = "Left" if co.x > 0 else "Right"
    z = co.z
    def mix(v, a, b):
        t = max(0., min(1., (v - a) / (b - a))); return t * t * (3 - 2 * t)
    hip = mix(z, .50, .60)
    knee = 1 - mix(z, .335, .405)
    w = {P + "Hips": hip, P + side + "UpLeg": (1 - hip) * (1 - knee), P + side + "Leg": (1 - hip) * knee}
    if z > .44 and abs(co.x) < .05:                      # soften the middle
        k = .5 - abs(co.x) / .10
        o = "Right" if side == "Left" else "Left"
        t = w[P + side + "UpLeg"]; w[P + side + "UpLeg"] = t * (1 - k); w[P + o + "UpLeg"] = t * k
    return w


def add_trousers(x, look):
    """Long trousers with a soft fold at the knee and a turned-up hem over the boots."""
    c = Clay((-.26, -.20, .12), (.26, .22, .70), .010)
    c.add(c.ellipsoid((0, .012, .590), (.150, .108, .100)), .001)
    c.cut(.628 - c.p[..., 2], .006)
    for s in (-1, 1):
        c.add(c.lock([(s * .078, .010, .560), (s * .083, .004, .40), (s * .084, .012, .235)], [.081, .066, .064]), .022)
        c.add(c.lock([(s * .040, -.042, .392), (s * .085, -.058, .380), (s * .128, -.036, .392)], [.012, .017, .012]), .016)
        c.add(c.lock([(s * .050, .062, .362), (s * .085, .074, .350), (s * .122, .056, .362)], [.012, .016, .012]), .016)
    c.cut(c.p[..., 2] - .222, .004)
    base = hexrgb(look["trousers"])
    def paint(p, n):
        seam = np.exp(-((np.abs(np.abs(p[..., 0]) - .150) / .006) ** 2)) * .10 * (p[..., 2] > .26)
        k = 1 + .07 * fbm(p, 26) - seam + .10 * n[..., 2] - .22 * np.exp(-((p[..., 0]) / .022) ** 2) * (p[..., 2] < .55)
        return np.clip(base * k[..., None], 0, 1)
    x.clay("trousers", c, paint, ratio=.085, weight=leg_weights, zone=ZONE_LEGS)
    for s in (-1, 1):
        path = [(s * .084 + math.cos(a) * .066, .012 + math.sin(a) * .066, .238) for a in [2 * math.pi * i / 14 for i in range(14)]]
        x.tube("hem%d" % s, path, [(.011, .024)] * 14, flat_paint(look.get("hem", look["trousers"])), weight=P + ("Left" if s > 0 else "Right") + "Leg", sides=6, closed=True, zone=ZONE_LEGS)


def add_skirt(x, look):
    """Pleated skirt from the waist to just above the knee."""
    rows = []; n = 36
    for z, r in [(.632, .128), (.600, .142), (.545, .168), (.480, .196), (.418, .222), (.405, .220)]:
        ring = []
        for i in range(n):
            a = 2 * math.pi * i / n
            f = 1 + (.045 if i % 2 else -.045) * min(1, (.632 - z) / .10)
            ring.append((math.cos(a) * r * f, .010 + math.sin(a) * r * .86 * f, z))
        rows.append(ring)
    inner = [(p[0] * .95, .010 + (p[1] - .010) * .95, p[2]) for p in rows[-1]]
    rows += [inner, [(p[0] * .80, .010 + (p[1] - .010) * .80, .56) for p in inner]]
    v = [p for r in rows for p in r]
    f = [[a * n + i, a * n + (i + 1) % n, (a + 1) * n + (i + 1) % n, (a + 1) * n + i] for a in range(len(rows) - 1) for i in range(n)]
    base, band = hexrgb(look["trousers"]), hexrgb(look.get("hem", look["trousers"]))
    def paint(p, nr):
        k = 1 + .05 * fbm(p, 30) + .12 * nr[..., 2]
        t = np.clip(np.minimum(.449 - p[..., 2], p[..., 2] - .423) / .006 + .5, 0, 1)[..., None]
        c = band * t + base * (1 - t)
        return np.clip(c * k[..., None], 0, 1)
    def w(co):
        t = max(0., min(1., (.60 - co.z) / .20)) * .55
        l = max(0., min(1., .5 + co.x / .16))
        return {P + "Hips": 1 - t, P + "LeftUpLeg": t * l, P + "RightUpLeg": t * (1 - l)}
    x.add("skirt", v, f, paint, w, zone=ZONE_LEGS)


def add_backpack(x, look):
    c = Clay((-.17, .04, .58), (.17, .34, .98))
    c.add(c.ellipsoid((0, .165, .775), (.128, .085, .165)), .001)
    c.add(c.ellipsoid((0, .235, .715), (.088, .045, .070)), .012)
    c.add(c.lock([(-.09, .150, .905), (0, .165, .925), (.09, .150, .905)], [.045, .050, .045]), .02)
    base, pocket = hexrgb(look["pack"]), hexrgb(look.get("pack_trim", look["pack"]))
    x.clay("pack", c, lambda p, n: np.clip(np.where(((p[..., 1] > .235) | (p[..., 2] > .885))[..., None], pocket, base) * (1 + .05 * fbm(p, 24) + .10 * n[..., 2])[..., None], 0, 1), ratio=.16, weight=P + "Spine2")
    for s in (-1, 1):
        x.tube("strap%d" % s, [(s * .075, .118, .925), (s * .082, .030, .962), (s * .085, -.070, .925), (s * .100, -.088, .820), (s * .118, -.020, .700), (s * .100, .100, .665)], [(.020, .010)] * 6, flat_paint(look.get("pack_trim", look["pack"])), weight=P + "Spine2", sides=6)


# ------------------------------------------------------------------ assembly

def flat_normal():
    return np.array([.5, .5, 1.0])


def build(name, look, folder):
    """Make one person: mesh, rig, diffuse and normal texture. Returns (mesh, rig)."""
    src, rig = load_source()
    for n in (name, name + "_LOD1", name + "_Rig"):
        if n in bpy.data.objects: bpy.data.objects.remove(bpy.data.objects[n], do_unlink=True)
    arm = rig.copy(); arm.data = rig.data.copy(); arm.name = name + "_Rig"
    ob = src.copy(); ob.data = src.data.copy(); ob.name = name
    for o in (arm, ob):
        bpy.context.scene.collection.objects.link(o); o.hide_render = False
    ob.parent = arm
    hat, long = bool(look.get("cap")), look.get("bottom", "shorts") != "shorts"
    drop = set() if hat else {CAP, BRIM}
    if look.get("bottom") == "trousers": drop |= {SHORTS_BACK, *LEGS}
    if look.get("bottom") == "skirt": drop |= {SHORTS_BACK}
    # remove replaced pieces; the shirt shares an island with the front of the shorts, so split that one by height and depth
    bm = bmesh.new(); bm.from_mesh(ob.data); lay = bm.faces.layers.int["island"]
    s = source_maps(); uvl = bm.loops.layers.uv.active
    def is_shirt(f):
        u = sum((l[uvl].uv for l in f.loops), Vector((0, 0))) / len(f.loops)
        c = s["diff"][min(N - 1, int(u.y * N)), min(N - 1, int(u.x * N))]
        return f.calc_center_median().z > .585 and c.max() - c.min() < .10
    dead = [f for f in bm.faces if f[lay] in drop or (long and f[lay] == SHORTS and not is_shirt(f))]
    if not hat:                                       # painted hair under the cap goes too
        dead += [f for f in bm.faces if f[lay] == HEAD and f.calc_center_median().z > 1.445]
    bmesh.ops.delete(bm, geom=list(set(dead)), context="FACES")
    # lighter mesh: hands and eyes are far denser than they need to be
    bm.to_mesh(ob.data); bm.free()
    ob.vertex_groups.new(name="_keep")
    ob.modifiers.clear()
    reduce_parts(ob, look.get("body_ratio", .38))
    if "_keep" in ob.vertex_groups: ob.vertex_groups.remove(ob.vertex_groups["_keep"])
    for p in ob.data.polygons: p.use_smooth = True

    x = Extras()
    if not hat:
        if look.get("beanie"): add_beanie(x, look["beanie"], look.get("beanie_trim", "F1EEE2"))
        else: add_hair(x, look)
        if look.get("style") == "balding": add_crown(x, ob, look)
        if look.get("beard"): add_beard(x, look)
        if look.get("moustache"): add_moustache(x, look)
        if look.get("glasses"): add_glasses(x, look["glasses"])
        if look.get("pack"): add_backpack(x, look)
    if look.get("bottom") == "trousers": add_trousers(x, look)
    if look.get("bottom") == "skirt": add_skirt(x, look)

    # textures
    img, used = paint_body(look)
    nrm = s["norm"].copy()
    tag = np.where(used, 0, -1)
    for zone in (ZONE_HEAD, ZONE_LEGS):
        part = [(o, p) for o, p, z in x.obs if z == zone]
        if not part: continue
        x0, y0, x1, y1 = [int(v * N) for v in zone]
        img[y0 - 4:y1 + 4, max(0, x0 - 4):x1 + 4] = 0; nrm[y0 - 4:y1 + 4, max(0, x0 - 4):x1 + 4] = flat_normal(); tag[y0 - 4:y1 + 4, max(0, x0 - 4):x1 + 4] = -1
        unwrap([o for o, _ in part], zone)
        for o, paint in part:
            me = o.data; me.calc_loop_triangles()
            uv = np.array([[me.uv_layers.active.data[l].uv[:] for l in t.loops] for t in me.loop_triangles])
            at = np.array([[list(me.vertices[v].co) + list(me.vertices[v].normal) for v in t.vertices] for t in me.loop_triangles])
            buf, tg = np.zeros((N, N, 6)), np.full((N, N), -1)
            raster(uv, at, N, buf, tg, [0] * len(uv))
            m = tg >= 0
            nn = buf[..., 3:] / (np.linalg.norm(buf[..., 3:], axis=-1, keepdims=True) + 1e-9)
            img[m] = paint(buf[..., :3], nn)[m]; tag[m] = 0
    dilate(img, tag, 10)
    tex = os.path.join(folder, "Textures"); os.makedirs(tex, exist_ok=True)
    save_png(name + "_Diffuse", img, os.path.join(tex, "T_%s_Diffuse.png" % name))
    save_png(name + "_Normal", nrm, os.path.join(tex, "T_%s_Normal.png" % name))

    COUNTS[name] = {o.name: len(o.data.polygons) for o, _, _ in x.obs}; COUNTS[name]["body"] = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    # join, shape, material
    bpy.ops.object.select_all(action="DESELECT")
    for o, _, _ in x.obs: o.select_set(True)
    ob.select_set(True); bpy.context.view_layer.objects.active = ob
    if x.obs: bpy.ops.object.join()
    bm = bmesh.new(); bm.from_mesh(ob.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5); bm.to_mesh(ob.data); bm.free()
    shape(ob, arm, look)
    ob.data.materials.clear(); ob.data.materials.append(preview_material(name, look))
    ob.modifiers.new("Armature", "ARMATURE").object = arm
    limit_weights(ob)
    far = ob.copy(); far.data = ob.data.copy(); far.name = name + "_LOD1"            # light version for distance
    bpy.context.scene.collection.objects.link(far); far.modifiers.clear()
    m = far.modifiers.new("d", "DECIMATE"); m.ratio = look.get("far_ratio", .26)
    apply_mods(far); far.modifiers.new("Armature", "ARMATURE").object = arm; limit_weights(far); far.hide_render = True
    return ob, arm


def reduce_parts(ob, ratio):
    """Decimate the welded body and the loose hands and eyes separately, so nothing cracks."""
    bpy.ops.object.select_all(action="DESELECT"); ob.select_set(True); bpy.context.view_layer.objects.active = ob
    bm = bmesh.new(); bm.from_mesh(ob.data); lay = bm.faces.layers.int["island"]
    kinds = {"hands": set(HANDS), "eyes": set(EYES)}
    masters = []
    for k in ("body", "hands", "eyes"):
        b = bm.copy(); L = b.faces.layers.int["island"]
        keep = (lambda f: f[L] in kinds[k]) if k in kinds else (lambda f: f[L] not in kinds["hands"] | kinds["eyes"])
        bmesh.ops.delete(b, geom=[f for f in b.faces if not keep(f)], context="FACES")
        me = bpy.data.meshes.new(k); b.to_mesh(me); b.free()
        o = bpy.data.objects.new(k, me); bpy.context.scene.collection.objects.link(o)
        for vg in ob.vertex_groups: o.vertex_groups.new(name=vg.name)
        m = o.modifiers.new("d", "DECIMATE")
        if k == "body": protect_edges(o, m)
        m.ratio = {"body": ratio, "hands": .085, "eyes": .16}[k]
        apply_mods(o); masters.append(o)
    bm.free()
    old = ob.data
    ob.data = masters[0].data; bpy.data.objects.remove(masters[0])
    bpy.ops.object.select_all(action="DESELECT")
    for o in masters[1:]: o.select_set(True)
    ob.select_set(True); bpy.context.view_layer.objects.active = ob
    bpy.ops.object.join()
    bpy.data.meshes.remove(old)


def protect_edges(o, mod):
    """Keep hems, collars and garment borders at full detail; reduce only inside each piece."""
    bm = bmesh.new(); bm.from_mesh(o.data); L = bm.faces.layers.int["island"]
    edge = {v.index for v in bm.verts if len({f[L] for f in v.link_faces}) > 1 or v.is_boundary
            or (v.co.z < .625 and any(f[L] == JACKET for f in v.link_faces))}               # the jacket hem is a fold, not a border
    n = len(bm.verts); bm.free()
    g = o.vertex_groups["_keep"]
    g.add([i for i in range(n) if i not in edge], 1.0, "REPLACE"); g.add(list(edge), 0.0, "REPLACE")
    mod.vertex_group = "_keep"; mod.vertex_group_factor = 10.0


def unwrap(obs, zone):
    """Unwrap new parts together and fit them into a free part of the atlas."""
    bpy.ops.object.select_all(action="DESELECT")
    for o in obs:
        if not o.data.uv_layers: o.data.uv_layers.new(name=UV_NAME[0])      # same name as the body, or joining drops it
        o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(72), island_margin=.012, area_weight=0.0, correct_aspect=False, scale_to_bounds=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    x0, y0, x1, y1 = zone
    allv = np.array([d.uv[:] for o in obs for d in o.data.uv_layers.active.data]); lo, hi = allv.min(0), allv.max(0)
    for o in obs:
        for d in o.data.uv_layers.active.data:
            d.uv = (x0 + (d.uv[0] - lo[0]) / (hi[0] - lo[0]) * (x1 - x0), y0 + (d.uv[1] - lo[1]) / (hi[1] - lo[1]) * (y1 - y0))


def shape(ob, arm, look):
    """Age and build: overall height, wider middle, head size."""
    size, girth, head = look.get("size", 1.0), look.get("girth", 0.0), look.get("head", 1.0)
    hz = 1.02
    for v in ob.data.vertices:
        c = v.co
        if girth and .30 < c.z < 1.0 and abs(c.x) < .26:
            t = math.exp(-((c.z - .66) / .16) ** 2) * girth
            c.x *= 1 + t * .75; c.y = c.y * (1 + t) - t * .012
        if head != 1 and c.z > hz - .03:
            t = min(1, max(0, (c.z - hz + .03) / .05)); k = 1 + (head - 1) * t
            c.x *= k; c.y = -.03 + (c.y + .03) * k; c.z = hz + (c.z - hz) * k
        v.co = c * size
    arm.data.transform(Matrix.Scale(size, 4))
    arm.data.update_tag(); arm.update_tag(); bpy.context.view_layer.update()     # or the export writes the old bone positions


def limit_weights(ob):
    bpy.ops.object.select_all(action="DESELECT"); ob.select_set(True); bpy.context.view_layer.objects.active = ob
    bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
    bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)


def save_png(key, arr, path):
    img = bpy.data.images.get(key)
    if img: bpy.data.images.remove(img)
    img = bpy.data.images.new(key, N, N)
    if key.endswith("Normal"): img.colorspace_settings.name = "Non-Color"
    a = np.ones((N, N, 4), np.float32); a[..., :3] = arr
    img.pixels.foreach_set(a.ravel()); img.filepath_raw = path; img.file_format = "PNG"; img.save()


def export(name, folder):
    """FBX with mesh and skeleton. Clips come from the player's own animations, which fit this skeleton."""
    ob, arm = bpy.data.objects[name], bpy.data.objects[name + "_Rig"]
    loc = arm.location.copy(); arm.location = (0, 0, 0)
    try:
        far = bpy.data.objects[name + "_LOD1"]; far.hide_render = False; ob.name = name + "_LOD0"
        return ecokit.export([arm, ob, far], os.path.join(folder, name + ".fbx"), armature=True)
    finally:
        ob.name = name; far.hide_render = True; arm.location = loc


def preview_material(name, look):
    m = bpy.data.materials.get("M_" + name)
    if m: bpy.data.materials.remove(m)
    m = bpy.data.materials.new("M_" + name); m.use_nodes = True; nt = m.node_tree
    b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"); b.inputs["Roughness"].default_value = .62
    t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images[name + "_Diffuse"]; nt.links.new(t.outputs["Color"], b.inputs["Base Color"])
    t2 = nt.nodes.new("ShaderNodeTexImage"); t2.image = bpy.data.images[name + "_Normal"]; nm = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(t2.outputs["Color"], nm.inputs["Color"]); nt.links.new(nm.outputs["Normal"], b.inputs["Normal"])
    return m


# ------------------------------------------------------------------ cast

LOOKS = {
    # woman with a ponytail, coral jacket, striped top and skirt
    "Person_Maya": dict(skin="F3B9A2", hair="7A3E26", style="ponytail", accent="F7CF3A", jacket="E8694F", shirt="F4F0E4", shirt_stripe="3E7FA8", trousers="35567F", hem="F1EEE2", bottom="skirt", boots="8A4B2E"),
    # bearded man, navy jacket, long khaki trousers
    "Person_Omar": dict(skin="C98B68", hair="2E2320", style="short", beard=True, jacket="2C4468", shirt="E7D9B4", trousers="A88D5E", bottom="trousers", boots="4A3326", girth=.16, size=1.06),
    # older man, balding, moustache, glasses, cardigan
    "Person_Edwin": dict(skin="EDB49C", hair="C9C5BD", style="balding", moustache=True, glasses="2B3238", jacket="7A4660", shirt="F1EEE2", trousers="5C6470", bottom="trousers", boots="3E2A22", girth=.22, size=1.0),
    # woman with a bun, teal jacket, long jeans
    "Person_Asha": dict(skin="8E5A40", hair="211A1A", style="bun", jacket="1F9088", shirt="F7CF3A", trousers="3D5F92", hem="86A9D2", bottom="trousers", boots="C9713C", size=1.02),
    # curly-haired boy, yellow jacket, shorts
    "Child_Leo": dict(skin="A86F4E", hair="2A1D18", style="curly", jacket="EDB02C", shirt="F4F0E4", shirt_stripe="D8463A", trousers="3F7D5A", bottom="shorts", boots="B5443A", size=.74, head=1.10),
    # girl with long hair and glasses, mint jacket, skirt
    "Child_Ivy": dict(skin="F6C2AC", hair="D9A648", style="long", glasses="C2483C", jacket="7CC7A0", shirt="F4F0E4", trousers="D6638C", hem="F7D7E2", bottom="skirt", boots="6A4A9A", size=.72, head=1.10),
    # teenager in a blue cap, the player's own cap shape
    "Person_Theo": dict(skin="EBB093", hair="5A3A22", cap="2E63A8", cap_panel="F7CF3A", jacket="C9483C", shirt="E9E4D6", trousers="4A5058", bottom="trousers", boots="D9D4C6", size=.97),
    # young woman, long black hair, purple jacket and skirt
    "Person_Nina": dict(skin="F0C3A2", hair="231E22", style="long", jacket="7E57B5", shirt="F6E7C8", trousers="2F3A56", hem="E8694F", bottom="skirt", boots="3B3440", size=1.0),
    # man with short hair and glasses, olive jacket
    "Person_Raj": dict(skin="9A6446", hair="1F1A18", style="short", glasses="3A3A3E", jacket="6B7A3A", shirt="F4F0E4", shirt_stripe="C9713C", trousers="4B4038", bottom="trousers", boots="6E4A34", size=1.04),
    # older woman, grey bun, glasses, rose cardigan and long skirt
    "Person_Greta": dict(skin="F2C6B2", hair="D3D0CA", style="bun", glasses="8A5230", jacket="C56B82", shirt="EFE6D2", trousers="5F6E8C", hem="C9D3E6", bottom="skirt", boots="4A3A34", girth=.14, size=.95),
    # boy in a red cap turned out in shorts
    "Child_Sam": dict(skin="F4BFA5", hair="B5743A", cap="D8463A", cap_panel="F1EEE2", jacket="3E8FC4", shirt="F7CF3A", trousers="8A6B45", bottom="shorts", boots="3F7D5A", size=.73, head=1.10),
    # girl with a curly crown, orange jacket
    "Child_Zuri": dict(skin="70452F", hair="2B1C18", style="curly", jacket="EF7F3A", shirt="F4F0E4", trousers="4C78B5", hem="F7CF3A", bottom="skirt", boots="E0A52E", size=.70, head=1.10),
    # young woman, black hair in a high tail, saffron jacket
    "Person_Priya": dict(skin="B57A56", hair="1E1717", style="ponytail", accent="D6638C", jacket="E39A2E", shirt="F1EEE2", trousers="8C3F5A", bottom="trousers", boots="5A3426", size=.99),
    # blonde woman with long hair, sky jacket, jeans
    "Person_Lena": dict(skin="F7CDB6", hair="E0BC6A", style="long", jacket="5FA6D6", shirt="F6F2E8", shirt_stripe="D8463A", trousers="38557F", hem="7FA3CE", bottom="trousers", boots="B9803F", size=1.03),
    # man in a knitted hat, mustard jacket
    "Person_Kofi": dict(skin="6E4630", hair="1C1614", style="short", beanie="2F7F6E", beanie_trim="F1E3C2", jacket="C98A2B", shirt="F1EEE2", trousers="3B4657", bottom="trousers", boots="4B3022", size=1.07),
    # bald man with a red beard, green jacket
    "Person_Hugo": dict(skin="EFB79E", hair="A9532C", style="balding", beard=True, jacket="4E7F4A", shirt="EAD9B0", trousers="6B5B4A", bottom="trousers", boots="3E2C24", girth=.26, size=1.05),
    "Child_Mia": dict(skin="E9B08F", hair="4A2A1C", style="ponytail", accent="5FB4E8", jacket="D6577F", shirt="F7E9C8", trousers="5B4A8C", hem="F1EEE2", bottom="skirt", boots="E9E4D6", size=.71, head=1.10),
    "Child_Ben": dict(skin="F3C2A8", hair="C98A3E", style="short", jacket="4E9A58", shirt="F4F0E4", shirt_stripe="2E63A8", trousers="B08A54", bottom="shorts", boots="C9713C", size=.75, head=1.10),
}
