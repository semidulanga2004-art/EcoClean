"""Small birds and pigeons with folding wings, and butterflies. Face -Y."""
import bpy, bmesh, math, os
import numpy as np
from mathutils import Vector, Quaternion
import ecokit, people
from people import Extras, hexrgb, flat_paint, fbm, raster, dilate
from sdf import Clay
from dogs import key_pose, turn

TEX = 256
TAU = 2 * math.pi


def bones():
    B = {"Root": ((0, 0, 0), (0, .05, 0), None), "Body": ((0, .02, .105), (0, -.05, .125), "Root"), "Head": ((0, -.075, .150), (0, -.10, .20), "Body"), "Tail": ((0, .095, .105), (0, .19, .095), "Body")}
    for n, s in (("L", 1), ("R", -1)):
        B["Wing" + n] = ((s * .040, -.030, .135), (s * .150, -.020, .140), "Body"); B["Tip" + n] = ((s * .150, -.020, .140), (s * .270, .010, .138), "Wing" + n)
        B["Leg" + n] = ((s * .026, .010, .070), (s * .026, .005, .0), "Body")
    return B


def wing(k_pts, s):
    """Flat wing with a rounded front edge and three feather steps."""
    top = [(.030, -.070, .012), (.085, -.082, .014), (.150, -.075, .012), (.215, -.050, .009), (.270, -.010, .006), (.262, .022, .003), (.215, .030, .003), (.212, .048, .003), (.150, .052, .004), (.146, .066, .004), (.085, .066, .005), (.032, .052, .008)]
    c = (.13, -.010, .016)
    v = [(s * x, y, z + .128) for x, y, z in top] + [(s * c[0], c[1], c[2] + .130)] + [(s * x, y, z + .121) for x, y, z in top] + [(s * c[0], c[1], .124)]
    n = len(top); f = []
    for i in range(n):
        j = (i + 1) % n; f += [[i, j, n], [n + 1 + j, n + 1 + i, 2 * n + 1], [i, n + 1 + i, n + 1 + j, j]]
    return v, (f if s > 0 else [q[::-1] for q in f])


def build(name, look, folder):
    B = bones(); sz = look.get("size", 1.0); plump = look.get("plump", 1.0)
    for n in (name, name + "_LOD1", name + "_Rig"):
        if n in bpy.data.objects: bpy.data.objects.remove(bpy.data.objects[n], do_unlink=True)
    x = Extras(); st = .0065
    c = Clay((-.10, -.18, .02), (.10, .16, .27), st)
    c.add(c.ellipsoid((0, .010, .108), (.056 * plump, .105, .055 * plump)), .001)
    c.add(c.ellipsoid((0, -.045, .118), (.050 * plump, .060, .054 * plump)), .02)
    c.add(c.ellipsoid((0, -.085, .185), (.044, .045, .042)), .025)
    c.add(c.lock([(0, .080, .108), (0, .130, .100)], [.036, .014]), .02)
    back, belly, face = hexrgb(look["back"]), hexrgb(look["belly"]), hexrgb(look.get("face", look["back"]))
    neck = hexrgb(look["neck"]) if look.get("neck") else None
    def paint(p, n):
        s = lambda v, a, b: np.clip((v - a) / (b - a), 0, 1)[..., None]
        low = s(-p[..., 2] - .25 * p[..., 1] + .006 * fbm(p, 60), -.112, -.098) * (p[..., 2] < .165)[..., None]
        col = back * (1 - low) + belly * low
        h = s(p[..., 2], .158, .166) * s(-p[..., 1] + .3 * (p[..., 2] - .16), .030, .042); col = col * (1 - h) + face * h
        if neck is not None:
            q = s(.016 - np.abs(p[..., 2] - .152 + .15 * (p[..., 1] + .06)), 0, .006) * s(-p[..., 1], .025, .040); col = col * (1 - q) + neck * q
        return np.clip(col * (1 + .06 * n[..., 2])[..., None], 0, 1)
    def w(co):
        if co.z > .172 or (co.y < -.075 and co.z > .150): return "Head"
        t = max(0, min(1, (co.z - .145) / .03)) if co.y < -.03 else 0
        return {"Head": t, "Body": 1 - t}
    x.clay("body", c, paint, ratio=look.get("ratio", .17), weight=lambda co: w(co) if isinstance(w(co), dict) else {w(co): 1.0})
    wc, tipc = hexrgb(look.get("wing", look["back"])), hexrgb(look.get("tip", look["back"]))
    for s, n in ((1, "L"), (-1, "R")):
        v, f = wing(None, s)
        def wp(p, nr):
            a = np.clip((np.abs(p[..., 0]) - .175) / .02, 0, 1)[..., None]; bar = (np.abs(p[..., 1] - .030) < .008)[..., None] * (np.abs(p[..., 0]) < .15)[..., None]
            col = wc * (1 - a) + tipc * a
            return np.clip(np.where(bar & bool(look.get("bar")), tipc, col) * (1 + .08 * nr[..., 2:3]), 0, 1)
        x.add("wing" + n, v, f, wp, lambda co, n=n: {"Wing" + n: 1 - max(0, min(1, (abs(co.x) - .125) / .05)), "Tip" + n: max(0, min(1, (abs(co.x) - .125) / .05))} if abs(co.x) > .045 else {"Wing" + n: .7, "Body": .3}, smooth=False)
        x.tube("leg" + n, [(s * .026, .010, .072), (s * .026, .006, .010)], [.0065, .0055], flat_paint(look.get("leg", "D98A4A")), weight="Leg" + n, sides=5)
        for a in (-.5, 0, .5): x.tube("toe%s%d" % (n, a * 10), [(s * .026, .006, .007), (s * .026 + math.sin(a) * .034, .006 - math.cos(a) * .034, .004)], [.0055, .003], flat_paint(look.get("leg", "D98A4A")), weight="Leg" + n, sides=4)
        ey = s * .035
        x.add("eye" + n, *ball((ey, -.108, .194), (.0085, .010, .0115)), flat_paint("141414", 0), "Head"); x.add("glint" + n, *ball((ey + s * .006, -.114, .199), (.003, .0035, .0035), 5), flat_paint("FFFFFF", 0), "Head")
    b = look.get("beak", 1.0)
    x.tube("beak", [(0, -.118, .182), (0, -.135, .180), (0, -.135 - .024 * b, .174)], [.015, .011, .002], flat_paint(look.get("bill", "E89A32")), weight="Head", sides=6)
    fan = [(-.022, .085, .112), (.022, .085, .112), (.040, .200, .098), (.013, .212, .100), (0, .204, .101), (-.013, .212, .100), (-.040, .200, .098)]
    v = fan + [(q[0], q[1], q[2] - .008) for q in fan]; m = len(fan)
    x.add("tail", v, [list(range(m)), list(range(2 * m - 1, m - 1, -1))] + [[i, m + i, m + (i + 1) % m, (i + 1) % m] for i in range(m)], lambda p, nr: np.where((p[..., 1] > .180)[..., None], tipc, wc), lambda co: {"Tail": 1.0} if co.y > .1 else {"Tail": .5, "Body": .5}, smooth=False)

    tex = os.path.join(folder, "Textures"); os.makedirs(tex, exist_ok=True); old = people.N; people.N = TEX
    try:
        people.unwrap([o for o, _, _ in x.obs], (.02, .02, .98, .98))
        img, tg = np.zeros((TEX, TEX, 3)), np.full((TEX, TEX), -1)
        for o, pf, _ in x.obs:
            me = o.data; me.calc_loop_triangles()
            uv = np.array([[me.uv_layers.active.data[l].uv[:] for l in q.loops] for q in me.loop_triangles]); at = np.array([[list(me.vertices[q].co) + list(me.vertices[q].normal) for q in t.vertices] for t in me.loop_triangles])
            buf, t3 = np.zeros((TEX, TEX, 6)), np.full((TEX, TEX), -1); raster(uv, at, TEX, buf, t3, [0] * len(uv)); mk = t3 >= 0
            nn = buf[..., 3:] / (np.linalg.norm(buf[..., 3:], axis=-1, keepdims=True) + 1e-9); img[mk] = pf(buf[..., :3], nn)[mk]; tg[mk] = 0
        dilate(img, tg, 6); people.save_png(name + "_Diffuse", img, os.path.join(tex, "T_%s_Diffuse.png" % name))
    finally: people.N = old
    ad = bpy.data.armatures.new(name + "_Rig"); arm = bpy.data.objects.new(name + "_Rig", ad); bpy.context.scene.collection.objects.link(arm)
    bpy.ops.object.select_all(action="DESELECT"); bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode="EDIT")
    for n, (p, q, par) in B.items():
        e = ad.edit_bones.new(n); e.head, e.tail = Vector(p) * sz, Vector(q) * sz
        if par: e.parent = ad.edit_bones[par]
    bpy.ops.object.mode_set(mode="OBJECT"); bpy.ops.object.select_all(action="DESELECT")
    for o, _, _ in x.obs: o.select_set(True)
    ob = x.obs[0][0]; bpy.context.view_layer.objects.active = ob; bpy.ops.object.join(); ob.name = name
    for v in ob.data.vertices: v.co = v.co * sz
    people.limit_weights(ob); ob.data.materials.clear(); m = bpy.data.materials.new("M_" + name); m.use_nodes = True
    t = m.node_tree.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images[name + "_Diffuse"]; bs = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"); m.node_tree.links.new(t.outputs["Color"], bs.inputs["Base Color"]); bs.inputs["Roughness"].default_value = .8
    ob.data.materials.append(m); ob.parent = arm
    far = ob.copy(); far.data = ob.data.copy(); far.name = name + "_LOD1"; bpy.context.scene.collection.objects.link(far)      # light version for distance
    d = far.modifiers.new("d", "DECIMATE"); d.ratio = .24
    people.apply_mods(far); people.limit_weights(far); far.hide_render = True
    for o in (ob, far): o.modifiers.new("Armature", "ARMATURE").object = arm
    return ob, arm


def ball(c, r, seg=8):
    t = bmesh.new(); bmesh.ops.create_uvsphere(t, u_segments=seg, v_segments=5, radius=1)
    v = [(c[0] + p.co.x * r[0], c[1] + p.co.y * r[1], c[2] + p.co.z * r[2]) for p in t.verts]; f = [[q.index for q in g.verts] for g in t.faces]; t.free()
    return v, f


def fold(T, k=1.0, flap=0.0):
    """k 1 = wings closed along the body, 0 = spread. flap lifts them, in degrees."""
    for n, s in (("L", 1), ("R", -1)):
        T["Wing" + n] = (-76 * k, s * (-flap * (1 - k) + 6 * k), s * 80 * k); T["Tip" + n] = (0, s * -flap * .55 * (1 - k), s * 8 * k)      # closed: rolled upright and laid back along the flank


def animate(arm, size):
    arm.animation_data_create()
    def act(n):
        o = bpy.data.actions.get(n)
        if o: bpy.data.actions.remove(o)
        a = bpy.data.actions.new(n); a.use_fake_user = True; arm.animation_data.action = a; return a
    act("Idle"); n = 90
    for f in range(0, n + 1, 3):
        u = f / n; T = {}; fold(T)
        look = 38 * math.tanh(3 * math.sin(TAU * u)) ; T["Head"] = (4 * math.sin(TAU * u * 3), 12 * math.sin(TAU * u * 2 + 1), look); T["Body"] = (2 * math.sin(TAU * u * 2), 0, 0); T["Tail"] = (6 * max(0, math.sin(TAU * u * 4)), 0, 0)
        key_pose(arm, f, T)
    act("Peck"); n = 30
    for f in range(0, n + 1):
        u = f / n; T = {}; fold(T); d = max(0, math.sin(TAU * u * 2 - .5)) ** .7 if u < .95 else 0
        T["Body"] = (46 * d, 0, 0); T["Head"] = (42 * d + 6 * math.sin(TAU * u * 6) * d, 0, 0); T["Tail"] = (-24 * d, 0, 0)
        for s in "LR": T["Leg" + s] = (-46 * d, 0, 0)
        key_pose(arm, f, T, (0, 0, -.012 * d * size))
    act("Hop"); n = 10
    for f in range(0, n + 1):
        u = f / n; T = {}; h = math.sin(math.pi * u); fold(T, 1 - .12 * h); T["Body"] = (10 * math.cos(math.pi * u), 0, 0); T["Head"] = (-10 * math.cos(math.pi * u), 0, 0)
        for s in "LR": T["Leg" + s] = (-10 * math.cos(math.pi * u) + 26 * h, 0, 0)
        key_pose(arm, f, T, (0, 0, .045 * h * size))
    act("Fly"); n = 8
    for f in range(0, n + 1):
        u = f / n; T = {}; a = math.sin(TAU * u); fold(T, 0, 48 * a + 8)
        for q, s in (("L", 1), ("R", -1)): T["Tip" + q] = (0, s * -30 * math.sin(TAU * u - 1.0), 0)
        T["Body"] = (-6, 0, 0); T["Head"] = (6, 0, 0); T["Tail"] = (4 * a, 0, 0)
        for s in "LR": T["Leg" + s] = (78, 0, 0)
        key_pose(arm, f, T, (0, 0, -.018 * a * size))
    act("Glide"); n = 40
    for f in range(0, n + 1, 4):
        u = f / n; T = {}; fold(T, 0, 10 + 3 * math.sin(TAU * u))
        T["Body"] = (0, 4 * math.sin(TAU * u), 0)
        for s in "LR": T["Leg" + s] = (78, 0, 0)
        key_pose(arm, f, T)
    act("Land"); n = 12
    for f in range(0, n + 1):
        u = f / n; T = {}; fold(T, 0, 40 * math.sin(TAU * u) + 22); T["Body"] = (-32, 0, 0); T["Head"] = (28, 0, 0); T["Tail"] = (34, 0, 0)
        for s in "LR": T["Leg" + s] = (10, 0, 0)
        key_pose(arm, f, T)
    for a in bpy.data.actions: a.use_cyclic = True


def export(name, folder):
    ob, arm = bpy.data.objects[name], bpy.data.objects[name + "_Rig"]
    keep, arm.name = arm.name, "BirdRig"; bpy.context.scene.render.fps = 30
    far = bpy.data.objects[name + "_LOD1"]; far.hide_render = False; ob.name = name + "_LOD0"
    try: return ecokit.export([arm, ob, far], os.path.join(folder, name + ".fbx"), armature=True, animations=True)
    finally: arm.name, ob.name, far.hide_render = keep, name, True


LOOKS = {
    "Bird_Pigeon": dict(back="8E949E", belly="A9AFB8", face="6E7580", neck="3F8E7C", wing="A2A8B2", tip="4C525C", bar=True, bill="3E3A3C", leg="C8604E", plump=1.12, size=1.05),
    "Bird_Dove": dict(back="E9E2D6", belly="F6F2EA", face="F3EEE4", neck="C9B9A4", wing="DDD3C4", tip="B7A998", bill="6A5A52", leg="C8604E", plump=1.08, size=1.0),
    "Bird_Sparrow": dict(back="8A5C38", belly="E6D6BC", face="6E4527", neck="2C2420", wing="7A4E2E", tip="4A3020", bar=True, bill="4A4038", leg="B98A5E", beak=.7, plump=1.05, size=.62),
    "Bird_Robin": dict(back="6F6250", belly="F0E6D6", face="E2642E", neck="E2642E", wing="6A5D4C", tip="4E4538", bill="4A4038", leg="8A5C38", beak=.7, plump=1.15, size=.60),
    "Bird_Blue": dict(back="3E7FC1", belly="F1ECDD", face="3E7FC1", neck="F0B23A", wing="2F67A6", tip="1F3F66", bar=True, bill="3A3A3E", leg="5A5A62", beak=.7, plump=1.0, size=.62),
    "Bird_Gull": dict(back="F4F3EE", belly="FBFAF6", face="F6F5F0", wing="A9B1BA", tip="2C3138", bill="F2A72E", leg="EF8A3C", beak=1.25, plump=1.05, size=1.45),
}


def butterfly(name, col):
    """Body plus two separate wings whose origins are the hinges, so Unity can flap them."""
    k = ecokit.Kit(1); k.tube([(0, .030, 0), (0, 0, .002), (0, -.030, 0)], [.003, .006, .004], "black", 3, sides=5)
    for s in (-1, 1): k.tube([(0, -.030, .002), (s * .012, -.050, .014)], [.0012, .0009], "black", 3, sides=3)
    body = k.finish(name + "_Body"); out = [body]
    for n, s in (("WingL", 1), ("WingR", -1)):
        k = ecokit.Kit(2)
        up = [(0, -.004), (.026, -.040), (.062, -.044), (.070, -.022), (.048, .002), (.0, .004)]; lo = [(0, .002), (.044, .006), (.052, .026), (.034, .042), (.012, .028)]
        for P, sh in ((up, 4.8), (lo, 4.0)):
            pts = [(s * a, b, 0) for a, b in P]; f = list(range(len(P))); k.add(pts, [f, f[::-1]], col, sh, .2)
            c = (sum(p[0] for p in P) / len(P), sum(p[1] for p in P) / len(P)); q = [(s * (c[0] + (a - c[0]) * .45), c[1] + (b - c[1]) * .45, z) for a, b in P for z in (.0012,)]
            k.add(q, [f if s > 0 else f[::-1]], "white" if col != "white" else "sky", 5, 0); q = [(a, b, -.0012) for a, b, _ in q]; k.add(q, [f[::-1] if s > 0 else f], "white" if col != "white" else "sky", 5, 0)
            k.add([(s * a, b, .0006) for a, b in (P[2], P[3], ((P[2][0] + P[3][0]) / 2 * .86, (P[2][1] + P[3][1]) / 2 * .86))], [[0, 1, 2], [2, 1, 0]], "black", 3, 0)
        w = k.finish(name + "_" + n); out.append(w)
    return out
